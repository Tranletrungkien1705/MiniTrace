using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Services;
using VinaCore.Core;
using Xunit;

namespace MiniTrace.Tests;

public sealed class TraceCopilotAndConsentTests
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

    private static async Task<(WebApplication app, HttpClient client, SqliteConnection efConn, string dbPath)> StartServerAsync()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"minitrace_vc_{Guid.NewGuid():N}.db");
        var efConn = new SqliteConnection("DataSource=:memory:");
        await efConn.OpenAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(efConn));
        builder.Services.AddScoped<ITenantContext>(_ => new TenantContext { OrgId = TenantContext.DefaultOrgId });
        builder.Services.AddSingleton<IHttpClientFactory, StubHttpFactory>();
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
        builder.Services.AddMiniTraceVinaPlatform($"Data Source={dbPath}");
        builder.Services.AddControllers().AddApplicationPart(typeof(TraceClosingController).Assembly);

        var app = builder.Build();
        using (var scope = app.Services.CreateScope())
        {
            await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        app.UseVinaCorePlatform();
        app.MapControllers();
        await app.StartAsync();

        var addr = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var handler = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
        return (app, new HttpClient(handler) { BaseAddress = new Uri(addr) }, efConn, dbPath);
    }

    private static async Task CleanupAsync(WebApplication app, HttpClient client, SqliteConnection efConn, string dbPath)
    {
        client.Dispose();
        await app.StopAsync();
        await app.DisposeAsync();
        await efConn.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(dbPath)) File.Delete(dbPath);
    }

    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void CauHinhKhoaPhien() => Environment.SetEnvironmentVariable(TraceActorAuth.SecretName, "khoa-chi-dung-trong-test");

    [Theory]
    [InlineData("Production", null, null, false)]
    [InlineData(null, null, null, false)]
    [InlineData("Production", null, "Data Source=/data/app.db", false)]
    [InlineData("Production", "khoa-rieng", null, true)]
    [InlineData("Production", null, "Host=db;Username=u;Password=x1", true)]
    [InlineData("Production", null, "postgres://u:x1@db/app", true)]
    [InlineData("Development", null, null, true)]
    public void KhoaPhien_NgoaiMayPhatTrien_KhongDungKhoaVietSan(string? moiTruong, string? khoa, string? ketNoi, bool co) =>
        Assert.Equal(co, TraceActorAuth.ResolveKey(ten => ten switch { "ASPNETCORE_ENVIRONMENT" => moiTruong, TraceActorAuth.SecretName => khoa, "DATABASE_URL" => ketNoi, _ => null }) is not null);

    [Fact]
    public void ThieuKhoaPhien_KhongCapCookie()
    {
        // Các biến này có thể có sẵn trên máy chạy test nên tạm bỏ hết.
        string[] ten = [TraceActorAuth.SecretName, "CONNECTION_STRING", "DATABASE_URL", "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT"];
        var cu = ten.Select(Environment.GetEnvironmentVariable).ToArray();
        try
        {
            foreach (var t in ten) Environment.SetEnvironmentVariable(t, null);
            var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            Assert.False(TraceActorAuth.IssueCookie(http.Response, "u1", null, "U1", ["Admin"]));
            Assert.False(http.Response.Headers.ContainsKey("Set-Cookie"));
        }
        finally
        {
            for (var i = 0; i < ten.Length; i++) Environment.SetEnvironmentVariable(ten[i], cu[i]);
        }
    }

    [Fact]
    public async Task ConsentEndpoints_Policy_And_Accept400And200_Work()
    {
        var (app, client, efConn, dbPath) = await StartServerAsync();
        try
        {
            var policyRes = await client.GetAsync("/api/v1/consent/policy");
            Assert.Equal(HttpStatusCode.OK, policyRes.StatusCode);
            Assert.Equal("2026.1", JsonDocument.Parse(await policyRes.Content.ReadAsStringAsync()).RootElement.GetProperty("policyVersion").GetString());

            var badRes = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "kcs01",
                email = "kcs01@viglacera.vn",
                fullName = "Nguyễn Văn An",
                systemCode = "MiniTrace",
                consentProfileAndLogin = false,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);

            var okRes = await client.PostAsJsonAsync("/api/v1/consent/accept", new
            {
                userId = "kcs01",
                email = "kcs01@viglacera.vn",
                fullName = "Nguyễn Văn An",
                systemCode = "MiniTrace",
                consentProfileAndLogin = true,
                consentPreferencesAndAiHistory = true
            });
            Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        }
        finally
        {
            await CleanupAsync(app, client, efConn, dbPath);
        }
    }

    [Fact]
    public async Task TraceCopilot_EnforcesRbac_QueriesRealDb_And_ConfirmsReconcileJob()
    {
        var prevAllowLocal = Environment.GetEnvironmentVariable("ALLOW_LOCAL_LOGIN");
        Environment.SetEnvironmentVariable("ALLOW_LOCAL_LOGIN", "true");
        var (app, guestClient, efConn, dbPath) = await StartServerAsync();
        try
        {
            // 1. Unauthenticated Guest -> empty allowedTools & 401 Unauthorized on chat
            var metaRes = await guestClient.GetAsync("/api/v1/copilot/meta");
            Assert.Equal(HttpStatusCode.OK, metaRes.StatusCode);
            var metaJson = JsonDocument.Parse(await metaRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("TraceCopilot", metaJson.GetProperty("persona").GetProperty("botName").GetString());
            var guestTools = metaJson.GetProperty("allowedTools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
            Assert.Empty(guestTools);

            var guestTraceBlocked = await guestClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Truy xuất nguồn gốc mã tem" });
            Assert.Equal(HttpStatusCode.Unauthorized, guestTraceBlocked.StatusCode);

            var rbacBlock = await guestClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Chạy đối soát cân đối tồn kho kỳ 2026-08-01" });
            Assert.Equal(HttpStatusCode.Unauthorized, rbacBlock.StatusCode);

            // 2. Provision test-only hashed password on isolated test DB, then login as seeded QA/QC kcs02
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var qa = await db.SysUsers.FirstAsync(u => u.Code == "kcs02");
                qa.Password = VinaCore.Core.Security.VinaPasswordHash.HashPassword("Thu-kcs-2026");
                await db.SaveChangesAsync();
            }

            var addr = guestClient.BaseAddress!;
            var qaHandler = new HttpClientHandler { UseCookies = true, CookieContainer = new CookieContainer() };
            using var qaClient = new HttpClient(qaHandler) { BaseAddress = addr };
            var loginRes = await qaClient.PostAsJsonAsync("/api/v1/auth/login", new { userName = "kcs02", password = "Thu-kcs-2026", rememberMe = true });
            Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

            var qaMeta = JsonDocument.Parse(await (await qaClient.GetAsync("/api/v1/copilot/meta")).Content.ReadAsStringAsync()).RootElement;
            var qaTools = qaMeta.GetProperty("allowedTools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
            Assert.Equal(4, qaTools.Count);

            // Read tools
            var supRes = await qaClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Xem danh sách lô nhà cung cấp chờ duyệt bizSupplier" });
            Assert.Equal(HttpStatusCode.OK, supRes.StatusCode);
            Assert.Equal("list_supplier_lots_pending", JsonDocument.Parse(await supRes.Content.ReadAsStringAsync()).RootElement.GetProperty("toolExecuted").GetString());

            var simRes = await qaClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Mô phỏng thu hồi lô hàng lỗi" });
            Assert.Equal(HttpStatusCode.OK, simRes.StatusCode);
            Assert.Equal("simulate_lot_recall", JsonDocument.Parse(await simRes.Content.ReadAsStringAsync()).RootElement.GetProperty("toolExecuted").GetString());

            // Confirm-Before-Write for create_balance_reconcile_job
            var targetPeriod = "2026-11-01";
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.False(await db.InvBalanceApprovalPeriods.AnyAsync(p => p.PeriodCode == targetPeriod));
            }

            var stageRes = await qaClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = $"Chạy đối soát cân đối tồn kho kỳ {targetPeriod}" });
            Assert.Equal(HttpStatusCode.OK, stageRes.StatusCode);
            var actionId = JsonDocument.Parse(await stageRes.Content.ReadAsStringAsync()).RootElement.GetProperty("pendingAction").GetProperty("actionId").GetString();
            Assert.False(string.IsNullOrWhiteSpace(actionId));

            // Still NOT created before confirm
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.False(await db.InvBalanceApprovalPeriods.AnyAsync(p => p.PeriodCode == targetPeriod));
            }

            // Confirm executes real reconciliation
            var confRes = await qaClient.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
            Assert.Equal(HttpStatusCode.OK, confRes.StatusCode);
            var confJson = JsonDocument.Parse(await confRes.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("create_balance_reconcile_job", confJson.GetProperty("toolExecuted").GetString());
            Assert.Equal(targetPeriod, confJson.GetProperty("entityCode").GetString());

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.True(await db.InvBalanceApprovalPeriods.AnyAsync(p => p.PeriodCode == targetPeriod));
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("ALLOW_LOCAL_LOGIN", prevAllowLocal);
            await CleanupAsync(app, guestClient, efConn, dbPath);
        }
    }
}
