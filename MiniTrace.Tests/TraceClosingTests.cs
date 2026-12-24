using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// Kiểm thử tích hợp cho 7 nhóm API đóng gói iNOS.InBrand, 2 phân hệ P0 (bizSupplier.web &amp; ApprInvBal.Console),
/// và chuyển đổi PdfSharpCore 1.3.65 thuần managed không còn QuestPDF.
/// </summary>
public class TraceClosingTests
{
    private sealed class StubHttpFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
                => throw new HttpRequestException("stub");
        }
    }

    private sealed class AlwaysAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[] { new Claim("sub", "tester"), new Claim("name", "tester"), new Claim("role", Request.Headers.TryGetValue("X-Test-Role", out var role) ? role.ToString() : "Admin") };
            var identity = new ClaimsIdentity(claims, "TestScheme", "name", "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "TestScheme")));
        }
    }

    private static async Task<(WebApplication app, HttpClient client, SqliteConnection conn)> StartServerAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(conn));
        builder.Services.AddScoped<ITenantContext>(_ => new TenantContext { OrgId = TenantContext.DefaultOrgId });
        builder.Services.AddSingleton<IHttpClientFactory, StubHttpFactory>();
        builder.Services.AddSingleton<ICache, DomainWorkflowE2ETests.NoOpCache>();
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
        builder.Services.AddAuthentication(o =>
        {
            o.DefaultAuthenticateScheme = "TestScheme";
            o.DefaultChallengeScheme = "TestScheme";
        }).AddScheme<AuthenticationSchemeOptions, AlwaysAuthHandler>("TestScheme", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(TraceClosingController).Assembly);

        var app = builder.Build();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await Seeder.SeedAsync(db);
            await Seeder.SeedAsync(db); // kiểm chứng idempotent
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var addr = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(addr) }, conn);
    }

    [Fact]
    public async Task ToChuc_KhoaLuonDuocChe_VaChiQuanTriDuocChuyen()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            string raw;
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Orgs.Add(new MiniTrace.Models.Org { Id = Guid.NewGuid(), Name = "Tổ chức khác", ApiKey = "khoa-bi-mat-to-chuc-khac" });
                await db.SaveChangesAsync();
                raw = "khoa-bi-mat-to-chuc-khac";
            }
            Assert.DoesNotContain(raw, await client.GetStringAsync("/api/v1/orgs")); // quản trị cũng chỉ thấy khóa đã che

            client.DefaultRequestHeaders.Add("X-Test-Role", "Viewer");
            var items = JsonDocument.Parse(await client.GetStringAsync("/api/v1/orgs")).RootElement.GetProperty("items");
            Assert.True(items.GetArrayLength() <= 1); // người thường chỉ thấy tổ chức của mình
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/v1/orgs/switch", new { apiKey = raw })).StatusCode);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); conn.Dispose(); }
    }

    [Fact]
    public async Task LoNhaCungCap_SoLuongKhongDuong_BiTuChoi()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            using var scope = app.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<ITraceClosingService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var before = await db.SupplierLotSubmissions.CountAsync();
            var sup = await db.MstSuppliers.Select(s => s.SupCode).FirstAsync();
            var req = JsonSerializer.Deserialize<SupplierLotSaveReq>(JsonSerializer.Serialize(new { SupCode = sup, PartCode = "SP-X", LotNo = "L-0", Quantity = 0 }))!;
            Assert.False((await svc.SubmitSupplierLotAsync(req)).Ok);
            Assert.Equal(before, await db.SupplierLotSubmissions.CountAsync());
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); conn.Dispose(); }
    }

    [Fact]
    public async Task SevenMissingApiGroups_EndToEnd_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            // 1. InvInventoryVerifiedID
            var vidCreate = await client.PostAsJsonAsync("/api/v1/verified-ids", new
            {
                IDNo = "VID-TEST-9001",
                PIN = "654321",
                ProductCode = "SV-VG111",
                ProductionLotNo = "LOT-TEST-01",
                InvCode = "HUNGYEN"
            });
            Assert.Equal(HttpStatusCode.OK, vidCreate.StatusCode);

            var scanOk = await client.PostAsJsonAsync("/api/v1/verified-ids/scan-check", new { IDNo = "VID-TEST-9001", PIN = "654321", Latitude = "21.02", Longitude = "105.85" });
            Assert.Equal(HttpStatusCode.OK, scanOk.StatusCode);
            Assert.Equal("VALID", JsonDocument.Parse(await scanOk.Content.ReadAsStringAsync()).RootElement.GetProperty("verdict").GetString());

            var scanBadPin = await client.PostAsJsonAsync("/api/v1/verified-ids/scan-check", new { IDNo = "VID-TEST-9001", PIN = "000000" });
            Assert.Equal("INVALID_PIN", JsonDocument.Parse(await scanBadPin.Content.ReadAsStringAsync()).RootElement.GetProperty("verdict").GetString());

            await client.PostAsJsonAsync("/api/v1/verified-ids/VID-TEST-9001/block", new { Flag = true, Reason = "Khóa kiểm thử" });
            var scanBlk = await client.PostAsJsonAsync("/api/v1/verified-ids/scan-check", new { IDNo = "VID-TEST-9001", PIN = "654321" });
            Assert.Equal("BLOCKED", JsonDocument.Parse(await scanBlk.Content.ReadAsStringAsync()).RootElement.GetProperty("verdict").GetString());

            // 4. MapIDInBox (Add -> Merge -> Restore -> History)
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/map-id-in-box/add", new { BoxNo = "BOX-SRC-01", IdNos = new[] { "VID-TEST-9001" }, InvCode = "HUNGYEN" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/map-id-in-box/merge", new { SourceBoxNo = "BOX-SRC-01", TargetBoxNo = "BOX-DST-02" })).StatusCode);
            var byId = JsonDocument.Parse(await (await client.GetAsync("/api/v1/map-id-in-box/by-id/VID-TEST-9001")).Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("BOX-DST-02", byId.GetProperty("activeBox").GetString());
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/map-id-in-box/restore", new { BoxNo = "BOX-DST-02", IdNo = "VID-TEST-9001" })).StatusCode);
            Assert.True(JsonDocument.Parse(await (await client.GetAsync("/api/v1/map-id-in-box/history")).Content.ReadAsStringAsync()).RootElement.GetProperty("totalCount").GetInt32() >= 3);

            // 2 & 3. ELTSSyncManual & QueSync
            var eltsStatus = await client.GetAsync("/api/v1/elts-sync/status");
            Assert.Equal(HttpStatusCode.OK, eltsStatus.StatusCode);
            var eltsTrig = await client.PostAsJsonAsync("/api/v1/elts-sync/trigger", new { SyncType = "SNAPSHOT", Actor = "tester" });
            Assert.Equal(HttpStatusCode.OK, eltsTrig.StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/que-sync", new { QueueType = "EVENT", RefKey = "VID-TEST-9001" })).StatusCode);
            var procRes = await client.PostAsJsonAsync("/api/v1/que-sync/process", new { });
            Assert.Equal(HttpStatusCode.OK, procRes.StatusCode);
            Assert.True(JsonDocument.Parse(await procRes.Content.ReadAsStringAsync()).RootElement.GetProperty("processedCount").GetInt32() >= 1);

            // 6. MstNNT CRUD + Status + QueSync
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/mst-nnt", new { MST = "0109998887", NNTFullName = "Công ty Kiểm Thử InBrand", GLN = "8935011199999" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/mst-nnt/0109998887", new { NNTFullName = "Công ty Kiểm Thử InBrand Updated" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/mst-nnt/0109998887/register-status", new { status = "APPROVED" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/mst-nnt/0109998887/que-sync", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/mst-nnt/0109998887")).StatusCode);

            // 7. OSInos Packages, Licenses & Orders
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/os-inos/packages")).StatusCode);
            var ordRes = await client.PostAsJsonAsync("/api/v1/os-inos/orders", new { PackageCode = "INBRAND.PRO", MST = "0100109206", Qty = 1 });
            Assert.Equal(HttpStatusCode.OK, ordRes.StatusCode);
            var ordNo = JsonDocument.Parse(await ordRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("orderNo").GetString();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/os-inos/orders/{ordNo}/activate", new { })).StatusCode);

            // 5. ReportServer
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/report-server/verified-ids")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/report-server/balance-serial")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/report-server/nnt")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/report-server/invoices")).StatusCode);
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task P0_BizSupplierWeb_FullWorkflow_And_Exports_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/supplier-portal/summary")).StatusCode);

            var supCr = await client.PostAsJsonAsync("/api/v1/supplier-portal/suppliers", new
            {
                SupCode = "NCC-TEST01",
                SupType = "MATERIAL",
                SupName = "Nhà cung cấp Vật tư Test 01",
                TaxCode = "0108887776",
                CertIso = "ISO 9001:2015"
            });
            Assert.Equal(HttpStatusCode.OK, supCr.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/supplier-portal/suppliers/NCC-TEST01/approve", new { })).StatusCode);

            var lotCr = await client.PostAsJsonAsync("/api/v1/supplier-portal/lots", new
            {
                SupCode = "NCC-TEST01",
                PartCode = "SV-VG111",
                LotNo = "LOT-SUP-2606",
                Quantity = 300,
                CoaFileName = "CoA-Sup-01.pdf",
                CoaRefNo = "COA-999",
                CooFileName = "CoO-Sup-01.pdf",
                CooOriginCountry = "Việt Nam"
            });
            Assert.Equal(HttpStatusCode.OK, lotCr.StatusCode);
            var lotJson = JsonDocument.Parse(await lotCr.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            var lotId = lotJson.GetProperty("id").GetInt32();
            var subNo = lotJson.GetProperty("submissionNo").GetString();

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/supplier-portal/lots/{lotId}/verify", new { Approve = true, Actor = "kcs01" })).StatusCode);

            var asnCr = await client.PostAsJsonAsync("/api/v1/supplier-portal/asns", new
            {
                SupCode = "NCC-TEST01",
                SubmissionNo = subNo,
                InvCode = "HUNGYEN",
                CarrierName = "Vận tải 24h",
                VehiclePlate = "29C-55667",
                ShippedQty = 300
            });
            Assert.Equal(HttpStatusCode.OK, asnCr.StatusCode);
            var asnId = JsonDocument.Parse(await asnCr.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/supplier-portal/asns/{asnId}/status", new { Status = "RECEIVED", ReceivedQty = 300 })).StatusCode);

            var recCr = await client.PostAsJsonAsync("/api/v1/supplier-portal/recall-responses", new
            {
                RecallRefNo = "THU-TEST-01",
                SupCode = "NCC-TEST01",
                LotNo = "LOT-SUP-2606",
                PartCode = "SV-VG111",
                AffectedQty = 10
            });
            Assert.Equal(HttpStatusCode.OK, recCr.StatusCode);
            var recId = JsonDocument.Parse(await recCr.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/supplier-portal/recall-responses/{recId}/respond", new { QuarantinedQty = 10, CorrectiveAction = "Đã cách ly 10/10", Status = "CONTAINED" })).StatusCode);

            var xlsxBytes = await (await client.GetAsync("/api/v1/supplier-portal/export.xlsx")).Content.ReadAsByteArrayAsync();
            Assert.True(xlsxBytes.Length > 200);
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);

            var pdfBytes = await (await client.GetAsync("/api/v1/supplier-portal/export.pdf")).Content.ReadAsByteArrayAsync();
            Assert.True(pdfBytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task P0_ApprInvBalConsole_Reconcile_Approve_LockGuards_And_Exports_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            var periodCode = "2026-07-01";
            var recRes = await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reconcile", new { PeriodCode = periodCode, InvCode = "ALL", Actor = "appr-job" });
            Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);

            var linesJson = JsonDocument.Parse(await (await client.GetAsync($"/api/v1/inv-bal-approval/lines?periodCode={periodCode}")).Content.ReadAsStringAsync()).RootElement;
            Assert.True(linesJson.GetProperty("totalCount").GetInt32() >= 1);
            var firstLineId = linesJson.GetProperty("items")[0].GetProperty("id").GetInt32();

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/inv-bal-approval/lines/{firstLineId}/resolve", new { Resolved = true, AdjustmentNote = "Đã kiểm kê khớp thực tế" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/approve", new { PeriodCode = periodCode, Actor = "chief-acc" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reopen", new { PeriodCode = periodCode, Actor = "chief-acc" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/approve", new { PeriodCode = periodCode, Actor = "chief-acc" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/lock", new { PeriodCode = periodCode, Actor = "cfo" })).StatusCode);

            // Guard: kỳ đã LOCKED không cho phép chạy lại đối soát hoặc mở lại kỳ
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reconcile", new { PeriodCode = periodCode })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reopen", new { PeriodCode = periodCode })).StatusCode);

            var xlsxBytes = await (await client.GetAsync($"/api/v1/inv-bal-approval/export.xlsx?periodCode={periodCode}")).Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);

            var pdfBytes = await (await client.GetAsync($"/api/v1/inv-bal-approval/export.pdf?periodCode={periodCode}")).Content.ReadAsByteArrayAsync();
            Assert.True(pdfBytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public void Migration_ZeroQuestPdf_Render512MbDockerfile_And_ZeroLegacyStrings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MiniTrace.csproj"))) dir = dir.Parent;
        var root = dir!.FullName;

        var csproj = File.ReadAllText(Path.Combine(root, "MiniTrace.csproj"));
        Assert.DoesNotContain("QuestPDF", csproj, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PdfSharpCore", csproj);

        var dockerfile = File.ReadAllText(Path.Combine(root, "Dockerfile"));
        Assert.Contains("fonts-dejavu-core", dockerfile);
        Assert.Contains("DOTNET_GCHeapHardLimit=0x10000000", dockerfile);
        Assert.Contains("DOTNET_GCServer=0", dockerfile);

        var seeder = File.ReadAllText(Path.Combine(root, "Data", "Seeder.cs"));
        Assert.DoesNotContain("ExecuteSqlRawAsync", seeder);
    }

    [Fact]
    public async Task NewGapClosureRoutes_BizSupplier_ApprInvBal_EltsSync_MapIdBox_And_ReportServerSummary_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            // 1. /api/v1/biz-supplier/orders, deliveries, lots
            var lotCr = await client.PostAsJsonAsync("/api/v1/biz-supplier/lots", new
            {
                SupCode = "NCC-DONGTHAP",
                PartCode = "SV-VG111",
                LotNo = "LOT-BIZ-901",
                ProductionDate = "2026-06-20",
                Quantity = 250,
                UnitCode = "CAI"
            });
            Assert.Equal(HttpStatusCode.OK, lotCr.StatusCode);
            var lotJson = JsonDocument.Parse(await lotCr.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            var lotId = lotJson.GetProperty("id").GetInt32();
            var subNo = lotJson.GetProperty("submissionNo").GetString()!;
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/biz-supplier/lots")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/biz-supplier/lots/{lotId}/verify", new { Approve = true, Actor = "kcs" })).StatusCode);

            var ordCr = await client.PostAsJsonAsync("/api/v1/biz-supplier/orders", new
            {
                SupCode = "NCC-DONGTHAP",
                SubmissionNo = subNo,
                InvCode = "HUNGYEN",
                CarrierName = "GHN Express",
                VehiclePlate = "29H-12345",
                ShippedQty = 250
            });
            Assert.Equal(HttpStatusCode.OK, ordCr.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/biz-supplier/orders")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/biz-supplier/deliveries")).StatusCode);

            // 2. /api/v1/appr-inv-bal/pending, {id}/approve, {id}/reject
            await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reconcile", new { PeriodCode = "2026-08-01", InvCode = "ALL", Actor = "appr-job" });
            var pendRes = await client.GetAsync("/api/v1/appr-inv-bal/pending");
            Assert.Equal(HttpStatusCode.OK, pendRes.StatusCode);
            var pendRoot = JsonDocument.Parse(await pendRes.Content.ReadAsStringAsync()).RootElement;
            var periodId = pendRoot.GetProperty("periods")[0].GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/appr-inv-bal/{periodId}/approve", new { Actor = "chief-acc", Note = "Duyệt kỳ" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/appr-inv-bal/{periodId}/reject", new { Actor = "cfo", Reason = "Cần đối soát thêm" })).StatusCode);

            // 3. /api/v1/elts-sync, /api/v1/map-id-box, /api/v1/report-server/summary
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/elts-sync")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/elts-sync", new { SyncType = "VERIFIED_ID", Actor = "qa" })).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/map-id-box", new { BoxNo = "BOX-GAP-01", IdNos = new[] { "SER-GAP-01" }, InvCode = "HUNGYEN", ProductCode = "SV-VG111" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/map-id-box")).StatusCode);

            var sumRes = await client.GetAsync("/api/v1/report-server/summary");
            Assert.Equal(HttpStatusCode.OK, sumRes.StatusCode);
            var sumText = await sumRes.Content.ReadAsStringAsync();
            Assert.Contains("verifiedIds", sumText);
            Assert.Contains("mappedBoxSerials", sumText);
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }
}
