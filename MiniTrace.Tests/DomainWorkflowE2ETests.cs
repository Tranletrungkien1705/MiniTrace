using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Endpoints;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

public sealed class DomainWorkflowE2ETests
{
    internal sealed class NoOpCache : ICache
    {
        public bool Enabled => false;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);
        public Task SetAsync<T>(string key, T value, TimeSpan ttl) => Task.CompletedTask;
        public Task RemoveByPrefixAsync(string prefix) => Task.CompletedTask;
    }

    private sealed class StubHttpFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
                => throw new HttpRequestException("stub");
        }
    }

    private sealed class HeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var uid) || string.IsNullOrWhiteSpace(uid))
                return Task.FromResult(AuthenticateResult.NoResult());

            var rolesRaw = Request.Headers.TryGetValue("X-Test-Roles", out var r) ? r.ToString() : "Admin";
            var claims = new List<Claim>
            {
                new("sub", uid.ToString()),
                new("name", uid.ToString()),
                new("email", $"{uid}@vinatrace.vn")
            };
            foreach (var role in rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new Claim("role", role));

            var identity = new ClaimsIdentity(claims, "TestScheme", "name", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "TestScheme")));
        }
    }

    private static async Task<(WebApplication app, HttpClient authClient, HttpClient guestClient, SqliteConnection efConn, LotGenealogyStore lgStore, string lgDbPath)> StartServerAsync()
    {
        var lgDbPath = Path.Combine(Path.GetTempPath(), $"minitrace_e2e_lg_{Guid.NewGuid():N}.db");
        var efConn = new SqliteConnection("DataSource=:memory:");
        await efConn.OpenAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton<ICache, NoOpCache>();
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(efConn));
        builder.Services.AddScoped<ITenantContext>(_ => new TenantContext { OrgId = TenantContext.DefaultOrgId });
        builder.Services.AddSingleton<IHttpClientFactory, StubHttpFactory>();
        builder.Services.AddSingleton(_ => new LotGenealogyStore($"Data Source={lgDbPath}"));
        builder.Services.AddScoped<ITraceService, TraceService>();
        builder.Services.AddScoped<IInventoryReportAndSerialService, InventoryReportAndSerialService>();
        builder.Services.AddScoped<IMasterCatalogService, MasterCatalogService>();
        builder.Services.AddScoped<ISystemAndGeoService, SystemAndGeoService>();
        builder.Services.AddScoped<IMediaLibraryService, MediaLibraryService>();
        builder.Services.AddScoped<IContactInquiryService, ContactInquiryService>();
        builder.Services.AddScoped<IAccountAuthService, AccountAuthService>();
        builder.Services.AddScoped<IBrandPinService, BrandPinService>();
        builder.Services.AddScoped<ITraceExportService, TraceExportService>();
        builder.Services.AddScoped<ITraceClosingService, TraceClosingService>();
        builder.Services.AddScoped<ILotGenealogyService, LotGenealogyService>();

        builder.Services.AddAuthentication(opts =>
        {
            opts.DefaultAuthenticateScheme = "TestScheme";
            opts.DefaultChallengeScheme = "TestScheme";
        }).AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>("TestScheme", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiV1Controller).Assembly);

        var app = builder.Build();
        using (var scope = app.Services.CreateScope())
        {
            await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }
        var lgStore = app.Services.GetRequiredService<LotGenealogyStore>();
        await lgStore.EnsureInitializedAsync();

        app.UseAuthentication();
        app.UseAuthorization();
        app.Use(UserAdminGuard.Run);
        app.MapLotGenealogyEndpoints();
        app.MapControllers();
        await app.StartAsync();

        var addr = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var authClient = new HttpClient { BaseAddress = new Uri(addr) };
        authClient.DefaultRequestHeaders.Add("X-Test-User", "qa-admin");
        authClient.DefaultRequestHeaders.Add("X-Test-Roles", "Admin");

        var guestClient = new HttpClient { BaseAddress = new Uri(addr) };
        return (app, authClient, guestClient, efConn, lgStore, lgDbPath);
    }

    private static async Task CleanupAsync(WebApplication app, HttpClient authClient, HttpClient guestClient, SqliteConnection efConn, LotGenealogyStore lgStore, string lgDbPath)
    {
        authClient.Dispose();
        guestClient.Dispose();
        await app.StopAsync();
        await app.DisposeAsync();
        await lgStore.DisposeAsync();
        await efConn.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(lgDbPath)) File.Delete(lgDbPath);
    }

    [Fact]
    public async Task VaiThuong_KhongGhiDuocTaiKhoanVaNhomQuyen_CoSoDuLieuGiuNguyen()
    {
        var (app, authClient, guestClient, efConn, lgStore, lgDbPath) = await StartServerAsync();
        try
        {
            async Task<string> SnapshotAsync()
            {
                using var scope = app.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                return JsonSerializer.Serialize(new
                {
                    users = await db.SysUsers.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
                    groups = await db.SysGroups.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
                    members = await db.SysUserInGroups.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
                    access = await db.SysAccesses.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToListAsync(),
                    modules = await db.SysModules.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToListAsync()
                });
            }

            // Lấy từ bảng đường dẫn thật: thêm đường ghi mới mà quên khóa thì bài kiểm tra này hỏng.
            var writes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
                .SelectMany(e => (e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? []).Select(m => (Method: m, Path: "/" + e.RoutePattern.RawText!.TrimStart('/'))))
                .Where(x => x.Method != "GET" && x.Path.Contains("/sys-", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            Assert.True(writes.Count >= 5, "Phải thấy ít nhất 5 đường ghi nhóm quyền.");

            var before = await SnapshotAsync();
            foreach (var roles in new[] { "Kho,KCS", "User", "," })
                foreach (var (method, path) in writes)
                {
                    using var req = new HttpRequestMessage(new HttpMethod(method), path.Replace("{code}", "KCS_SX")) { Content = JsonContent.Create(new { code = "HACK", name = "HACK", userCodes = new[] { "kcs02" }, moduleCodes = Array.Empty<string>() }) };
                    req.Headers.Add("X-Test-User", "thu-kho");
                    req.Headers.Add("X-Test-Roles", roles);
                    var res = await guestClient.SendAsync(req);
                    Assert.True(res.StatusCode == HttpStatusCode.Forbidden, $"{method} {path} vai '{roles}' trả {(int)res.StatusCode}");
                }
            Assert.Equal(before, await SnapshotAsync());

            Assert.True((await authClient.DeleteAsync("/api/v1/sys-groups/DL_VIEW")).IsSuccessStatusCode); // quản trị viên vẫn làm được
            Assert.NotEqual(before, await SnapshotAsync());
        }
        finally { await CleanupAsync(app, authClient, guestClient, efConn, lgStore, lgDbPath); }
    }

    [Fact]
    public async Task AuthGate_EnforcesAuthorizeOnMutatingAndExport_WhileKeepingPublicTraceOpen()
    {
        var (app, _, guestClient, efConn, lgStore, lgDbPath) = await StartServerAsync();
        try
        {
            // Mutating & protected endpoints reject unauthenticated guests with 401
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/products", new { Name = "Unauthorized" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/units/batch", new { ProductId = 1, Count = 1 })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/recalls/cascade-execute", new { Query = "THU-TS-20260003" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/verified-ids", new { IDNo = "VID-UNAUTH" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.GetAsync("/api/v1/export/trace.xlsx")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.GetAsync("/api/v1/export/trace.pdf")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.GetAsync("/api/v1/lot-genealogy/FG-2601-C/tree?direction=forward")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.GetAsync("/api/v1/trace/genealogy/FG-2601-C?direction=both&depth=6")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/recalls/simulate", new { lotCode = "FG-2601-C" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await guestClient.PostAsJsonAsync("/api/v1/recalls/1/quarantine", new { note = "test" })).StatusCode);

            // Public QR trace & search notice endpoints stay accessible anonymously
            Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync("/api/v1/trace/samples")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync("/api/v1/trace?code=89VGC2026001")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync("/api/v1/notify-for-search")).StatusCode);
        }
        finally
        {
            await CleanupAsync(app, new HttpClient(), guestClient, efConn, lgStore, lgDbPath);
        }
    }

    [Fact]
    public async Task DomainWorkflow_ProductionBatch_PackingSerialLink_GenealogyTree_QuarantineRecall_And_Export()
    {
        var (app, authClient, guestClient, efConn, lgStore, lgDbPath) = await StartServerAsync();
        try
        {
            // 1. Production Batch: create product, batch units with stage events, and approve FG inbound receipt
            var prodRes = await authClient.PostAsJsonAsync("/api/v1/products", new
            {
                Code = "893501119888",
                Name = "Van khóa đồng cao cấp E2E",
                Origin = "Hưng Yên",
                Manufacturer = "VinaCore Plant"
            });
            Assert.Equal(HttpStatusCode.OK, prodRes.StatusCode);
            var productId = JsonDocument.Parse(await prodRes.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();
            Assert.True(productId > 0);

            var batchRes = await authClient.PostAsJsonAsync("/api/v1/units/batch", new
            {
                ProductId = productId,
                LotPrefix = "LOT-E2E-",
                StartNo = 1,
                Count = 2,
                Events = new[]
                {
                    new { Type = (int)EventType.QualityChecked, Location = "Phòng KCS HY", Actor = "KCS E2E", Note = "Đạt áp lực 16 bar" },
                    new { Type = (int)EventType.Packed, Location = "Xưởng đóng gói HY", Actor = "Line 02", Note = "Đóng gói chuẩn GS1" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);
            var batchJson = JsonDocument.Parse(await batchRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(batchJson.GetProperty("ok").GetBoolean());
            Assert.Equal(2, batchJson.GetProperty("count").GetInt32());
            var unitCode = batchJson.GetProperty("items")[0].GetProperty("code").GetString()!;

            var inRes = await authClient.PostAsJsonAsync("/api/v1/inv/in-fg", new
            {
                InvCode = "HUNGYEN",
                PartCode = "SV-VG111",
                Qty = 10,
                IF_InvInFGStatus = "PENDING",
                ProductionDate = "2026-12-17",
                Remark = "E2E Production Batch Receipt"
            });
            Assert.Equal(HttpStatusCode.OK, inRes.StatusCode);
            var inDocNo = JsonDocument.Parse(await inRes.Content.ReadAsStringAsync()).RootElement.GetProperty("iF_InvInFGNo").GetString()!;
            Assert.Equal(HttpStatusCode.OK, (await authClient.PostAsync($"/api/v1/inv/in-fg/{inDocNo}/approve", null)).StatusCode);

            // 2. Packing / Serial Link: batch secrets -> serial-part-box-can mapping -> SSCC-18 pallet pack
            var secRes = await authClient.PostAsJsonAsync("/api/v1/inv/secrets/batch", new
            {
                Prefix = "E2ESN",
                SecretPrefix = "SECE2E",
                StartNo = 901,
                Count = 2,
                Remark = "E2E Batch Secrets",
                Actor = "qa-admin"
            });
            Assert.Equal(HttpStatusCode.OK, secRes.StatusCode);

            var mapRes = await authClient.PostAsJsonAsync("/api/v1/serial-balance/map-part-box-can", new
            {
                UserBox = "KCS-E2E",
                Actor = "qa-admin",
                Rows = new[]
                {
                    new { InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = "E2ESN0901", BoxNo = "BOX-E2E-0901", CanNo = "THU-E2E-901", UserBox = "KCS-E2E", InputStatus = "1", Status = "1" },
                    new { InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = "E2ESN0902", BoxNo = "BOX-E2E-0902", CanNo = "THU-E2E-901", UserBox = "KCS-E2E", InputStatus = "1", Status = "1" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, mapRes.StatusCode);
            var mapJson = JsonDocument.Parse(await mapRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(mapJson.GetProperty("ok").GetBoolean());
            Assert.Equal(2, mapJson.GetProperty("count").GetInt32());

            var packRes = await authClient.PostAsJsonAsync("/api/v1/pallets/pack", new
            {
                InvCode = "HUNGYEN",
                CanNos = new[] { "THU-E2E-901" },
                Location = "Cửa xuất C1",
                Actor = "qa-admin",
                Seal = true
            });
            Assert.Equal(HttpStatusCode.OK, packRes.StatusCode);
            var packJson = JsonDocument.Parse(await packRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(2, packJson.GetProperty("count").GetInt32());
            var sscc = packJson.GetProperty("pallet").GetProperty("palletSSCC").GetString()!;
            Assert.Equal(18, sscc.Length);

            var palletTreeRes = await authClient.GetAsync($"/api/v1/pallets/{sscc}");
            Assert.Equal(HttpStatusCode.OK, palletTreeRes.StatusCode);
            Assert.Equal(2, JsonDocument.Parse(await palletTreeRes.Content.ReadAsStringAsync()).RootElement.GetProperty("totalSerials").GetInt32());

            // 3. Forward / Backward Genealogy Tree & Public Trace Query
            var fwdRes = await authClient.GetAsync("/api/v1/lot-genealogy/FG-2601-C/tree?direction=forward");
            Assert.Equal(HttpStatusCode.OK, fwdRes.StatusCode);
            var fwdJson = JsonDocument.Parse(await fwdRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("forward", fwdJson.GetProperty("direction").GetString());
            Assert.True(fwdJson.GetProperty("downstreamNodes").GetArrayLength() >= 2);

            var bwdRes = await authClient.GetAsync("/api/v1/lot-genealogy/FG-2601-C/tree?direction=backward");
            Assert.Equal(HttpStatusCode.OK, bwdRes.StatusCode);
            var bwdJson = JsonDocument.Parse(await bwdRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("backward", bwdJson.GetProperty("direction").GetString());
            Assert.True(bwdJson.GetProperty("upstreamNodes").GetArrayLength() >= 2);

            var mockRecallRes = await authClient.PostAsJsonAsync("/api/v1/lot-genealogy/FG-2601-C/mock-recall", new
            {
                direction = "both",
                reason = "Diễn tập E2E Forward/Backward",
                targetRecoveryPct = 98.0
            });
            Assert.Equal(HttpStatusCode.OK, mockRecallRes.StatusCode);
            Assert.True(JsonDocument.Parse(await mockRecallRes.Content.ReadAsStringAsync()).RootElement.GetProperty("ok").GetBoolean());

            // 3b. New BFS Lot Genealogy Graph + Mock Recall Simulate + 1-Click Quarantine API
            var bfsRes = await authClient.GetAsync("/api/v1/trace/genealogy/FG-2601-C?direction=both&depth=6");
            Assert.Equal(HttpStatusCode.OK, bfsRes.StatusCode);
            var bfsJson = JsonDocument.Parse(await bfsRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("FG-2601-C", bfsJson.GetProperty("focusCode").GetString());
            Assert.True(bfsJson.GetProperty("nodes").GetArrayLength() >= 6);
            Assert.True(bfsJson.GetProperty("edges").GetArrayLength() >= 5);

            var simRes = await authClient.PostAsJsonAsync("/api/v1/recalls/simulate", new
            {
                lotCode = "FG-2602-C",
                reason = "E2E Mock Recall Simulation"
            });
            Assert.Equal(HttpStatusCode.OK, simRes.StatusCode);
            var simJson = JsonDocument.Parse(await simRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(simJson.GetProperty("ok").GetBoolean());
            var campaignId = simJson.GetProperty("campaign").GetProperty("id").GetInt32();
            Assert.Equal("Simulated", simJson.GetProperty("campaign").GetProperty("status").GetString());

            var quarRes = await authClient.PostAsJsonAsync($"/api/v1/recalls/{campaignId}/quarantine", new
            {
                note = "E2E Atomic Quarantine Lock"
            });
            Assert.Equal(HttpStatusCode.OK, quarRes.StatusCode);
            var quarJson = JsonDocument.Parse(await quarRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(quarJson.GetProperty("ok").GetBoolean());
            Assert.Equal("Quarantined", quarJson.GetProperty("campaign").GetProperty("status").GetString());
            Assert.False(string.IsNullOrWhiteSpace(quarJson.GetProperty("recallNotice").GetProperty("noticeNo").GetString()));

            var guestUnitTrace = await guestClient.GetAsync($"/api/v1/trace?code={Uri.EscapeDataString(unitCode)}");
            Assert.Equal(HttpStatusCode.OK, guestUnitTrace.StatusCode);

            var guestSerialTrace = await guestClient.GetAsync("/api/v1/trace?code=E2ESN0901");
            Assert.Equal(HttpStatusCode.OK, guestSerialTrace.StatusCode);
            var serialTraceBefore = JsonDocument.Parse(await guestSerialTrace.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("BOX-E2E-0901", serialTraceBefore.GetProperty("boxNo").GetString());
            Assert.Equal("THU-E2E-901", serialTraceBefore.GetProperty("canNo").GetString());
            Assert.Equal(sscc, serialTraceBefore.GetProperty("palletSscc").GetString());

            // 4. Quarantine / Recall Execute + Export
            var impactRes = await authClient.PostAsJsonAsync("/api/v1/recalls/impact-trace", new { Query = "THU-E2E-901" });
            Assert.Equal(HttpStatusCode.OK, impactRes.StatusCode);
            var impactJson = JsonDocument.Parse(await impactRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal(2, impactJson.GetProperty("matchedSerialsCount").GetInt32());
            Assert.Equal(1, impactJson.GetProperty("uniquePalletsCount").GetInt32());

            var cascadeRes = await authClient.PostAsJsonAsync("/api/v1/recalls/cascade-execute", new
            {
                Query = "THU-E2E-901",
                Recall = true,
                Reason = "E2E Quarantine Batch THU-E2E-901",
                Actor = "qa-admin"
            });
            Assert.Equal(HttpStatusCode.OK, cascadeRes.StatusCode);
            var cascadeJson = JsonDocument.Parse(await cascadeRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(cascadeJson.GetProperty("ok").GetBoolean());
            Assert.Equal(2, cascadeJson.GetProperty("updatedSerials").GetInt32());
            Assert.True(cascadeJson.GetProperty("updatedPallets").GetInt32() >= 1);

            var afterRecallTrace = JsonDocument.Parse(await (await guestClient.GetAsync("/api/v1/trace?code=E2ESN0901")).Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("1", afterRecallTrace.GetProperty("flagRecall").GetString());

            var xlsxBytes = await (await authClient.GetAsync("/api/v1/export/trace.xlsx")).Content.ReadAsByteArrayAsync();
            Assert.True(xlsxBytes.Length > 100 && xlsxBytes[0] == (byte)'P' && xlsxBytes[1] == (byte)'K');

            var pdfBytes = await (await authClient.GetAsync("/api/v1/export/trace.pdf")).Content.ReadAsByteArrayAsync();
            Assert.True(pdfBytes.Length > 100 && pdfBytes[0] == (byte)'%' && pdfBytes[1] == (byte)'P' && pdfBytes[2] == (byte)'D' && pdfBytes[3] == (byte)'F');

            var biXlsxBytes = await (await authClient.GetAsync("/api/v1/reports/traceability-bi/export.xlsx")).Content.ReadAsByteArrayAsync();
            Assert.True(biXlsxBytes.Length > 100 && biXlsxBytes[0] == (byte)'P' && biXlsxBytes[1] == (byte)'K');
        }
        finally
        {
            await CleanupAsync(app, authClient, guestClient, efConn, lgStore, lgDbPath);
        }
    }
}
