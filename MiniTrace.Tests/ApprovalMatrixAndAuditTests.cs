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
/// Kiểm thử tích hợp cho 2 phân hệ ERP BIZ-DEPTH:
/// 1) Configurable N-step Approval Matrix (threshold tiers, delegation, SLA escalation, unified inbox)
/// 2) Unified Entity Audit Trail &amp; Field-Level Diff + Dry-run Restore Preview
/// </summary>
public class ApprovalMatrixAndAuditTests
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
            var claims = new[] { new Claim("sub", "tester"), new Claim("name", "tester"), new Claim("role", "Admin") };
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
        builder.Services.AddScoped<ITraceService, TraceService>();
        builder.Services.AddScoped<IInventoryReportAndSerialService, InventoryReportAndSerialService>();
        builder.Services.AddScoped<IMasterCatalogService, MasterCatalogService>();
        builder.Services.AddScoped<ISystemAndGeoService, SystemAndGeoService>();
        builder.Services.AddScoped<IMediaLibraryService, MediaLibraryService>();
        builder.Services.AddScoped<IContactInquiryService, ContactInquiryService>();
        builder.Services.AddScoped<IAccountAuthService, AccountAuthService>();
        builder.Services.AddScoped<IBrandPinService, BrandPinService>();
        builder.Services.AddScoped<ITraceExportService, TraceExportService>();
        builder.Services.AddScoped<IAuditTrailService, AuditTrailService>();
        builder.Services.AddScoped<IApprovalWorkflowEngine, ApprovalWorkflowEngine>();
        builder.Services.AddScoped<ITraceClosingService, TraceClosingService>();
        builder.Services.AddAuthentication(o =>
        {
            o.DefaultAuthenticateScheme = "TestScheme";
            o.DefaultChallengeScheme = "TestScheme";
        }).AddScheme<AuthenticationSchemeOptions, AlwaysAuthHandler>("TestScheme", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(ApprovalAndAuditController).Assembly);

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
    public async Task ApprovalMatrix_RuleCrud_ThresholdMatching_MultiLevelApprove_Delegate_Return_Reject_And_Escalate_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            // 1. List seeded rules + CRUD rule mới
            var listRes = await client.GetAsync("/api/v1/approval-matrix/rules");
            Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
            var seededRules = JsonDocument.Parse(await listRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(seededRules.GetArrayLength() >= 4);

            var createRes = await client.PostAsJsonAsync("/api/v1/approval-matrix/rules", new
            {
                RuleCode = "MAT-TEST-TIER",
                RuleName = "Quy tắc kiểm thử 2 cấp kho TIENSON",
                DocType = "INV_OUT_FG",
                InvCode = "TIENSON",
                MinThreshold = 50,
                MaxThreshold = 500,
                Priority = 5,
                IsActive = true,
                Description = "Rule test cho phiếu xuất kho TIENSON",
                Steps = new[]
                {
                    new { Level = 1, StepName = "Thủ kho TIENSON duyệt", ApproverRole = "WAREHOUSE", ApproverCode = "wh-ts", SlaHours = 4, EscalateToCode = "chief-acc" },
                    new { Level = 2, StepName = "Giám đốc duyệt xuất", ApproverRole = "DIRECTOR", ApproverCode = "dir-ts", SlaHours = 8, EscalateToCode = "ceo" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
            var createdRuleId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetInt32();

            var updateRes = await client.PutAsJsonAsync($"/api/v1/approval-matrix/rules/{createdRuleId}", new
            {
                RuleName = "Quy tắc kiểm thử 2 cấp kho TIENSON (Updated)",
                DocType = "INV_OUT_FG",
                InvCode = "TIENSON",
                MinThreshold = 40,
                MaxThreshold = 600,
                Priority = 5,
                IsActive = true,
                Steps = new[]
                {
                    new { Level = 1, StepName = "Thủ kho TIENSON duyệt", ApproverRole = "WAREHOUSE", ApproverCode = "wh-ts", SlaHours = 6, EscalateToCode = "chief-acc" },
                    new { Level = 2, StepName = "Giám đốc duyệt xuất", ApproverRole = "DIRECTOR", ApproverCode = "dir-ts", SlaHours = 12, EscalateToCode = "ceo" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);

            // 2. Submit khớp ngưỡng -> tạo instance 2 cấp
            var submitRes = await client.PostAsJsonAsync("/api/v1/approvals/submit", new
            {
                DocType = "INV_OUT_FG",
                DocRefId = "OUT-TEST-2026-01",
                DocTitle = "Xuất kho TIENSON 250 bộ",
                InvCode = "TIENSON",
                AmountOrVariance = 250,
                SubmittedBy = "maker01",
                Note = "Trình duyệt lô xuất khẩn"
            });
            Assert.Equal(HttpStatusCode.OK, submitRes.StatusCode);
            var subRoot = JsonDocument.Parse(await submitRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            var instId = subRoot.GetProperty("id").GetInt32();
            Assert.Equal("MAT-TEST-TIER", subRoot.GetProperty("ruleCode").GetString());
            Assert.Equal(2, subRoot.GetProperty("totalSteps").GetInt32());
            Assert.Equal("wh-ts", subRoot.GetProperty("currentApprover").GetString());

            // 3. Delegate bước 1 sang wh-backup
            var delRes = await client.PostAsJsonAsync($"/api/v1/approvals/{instId}/decide", new
            {
                Decision = "Delegate",
                Actor = "wh-ts",
                TargetApprover = "wh-backup",
                Comment = "Bàn giao ca chiều"
            });
            Assert.Equal(HttpStatusCode.OK, delRes.StatusCode);
            var delData = JsonDocument.Parse(await delRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal("wh-backup", delData.GetProperty("currentApprover").GetString());
            Assert.Equal("wh-ts", delData.GetProperty("delegatedFrom").GetString());

            // Kiểm tra Inbox scope=delegated & scope=pending_me
            var inboxDel = JsonDocument.Parse(await (await client.GetAsync("/api/v1/approvals/inbox?scope=delegated")).Content.ReadAsStringAsync()).RootElement;
            Assert.True(inboxDel.GetProperty("totalCount").GetInt32() >= 1);
            var inboxMe = JsonDocument.Parse(await (await client.GetAsync("/api/v1/approvals/inbox?scope=pending_me&actor=wh-backup")).Content.ReadAsStringAsync()).RootElement;
            Assert.True(inboxMe.GetProperty("totalCount").GetInt32() >= 1);

            // 4. Approve bước 1 -> tiến tới bước 2 (dir-ts)
            var app1 = await client.PostAsJsonAsync($"/api/v1/approvals/{instId}/decide", new
            {
                Decision = "Approve",
                Actor = "wh-backup",
                Comment = "Đã kiểm đếm đủ"
            });
            Assert.Equal(HttpStatusCode.OK, app1.StatusCode);
            var app1Data = JsonDocument.Parse(await app1.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal(2, app1Data.GetProperty("currentStep").GetInt32());
            Assert.Equal("IN_PROGRESS", app1Data.GetProperty("status").GetString());
            Assert.Equal("dir-ts", app1Data.GetProperty("currentApprover").GetString());

            // 5. Return bước 2 về bước 1, rồi Approve lại bước 1 và bước 2 -> APPROVED
            var retRes = await client.PostAsJsonAsync($"/api/v1/approvals/{instId}/decide", new
            {
                Decision = "Return",
                Actor = "dir-ts",
                Comment = "Bổ sung số xe vận chuyển"
            });
            Assert.Equal(HttpStatusCode.OK, retRes.StatusCode);
            var retData = JsonDocument.Parse(await retRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal(1, retData.GetProperty("currentStep").GetInt32());
            Assert.Equal("RETURNED", retData.GetProperty("status").GetString());

            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/approvals/{instId}/decide", new { Decision = "Approve", Actor = "wh-ts", Comment = "Đã bổ sung" })).StatusCode);
            var finalApp = await client.PostAsJsonAsync($"/api/v1/approvals/{instId}/decide", new { Decision = "Approve", Actor = "dir-ts", Comment = "Đồng ý xuất kho" });
            Assert.Equal(HttpStatusCode.OK, finalApp.StatusCode);
            Assert.Equal("APPROVED", JsonDocument.Parse(await finalApp.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("status").GetString());

            // 6. Submit hồ sơ thứ 2 và Reject
            var sub2 = await client.PostAsJsonAsync("/api/v1/approvals/submit", new
            {
                DocType = "INV_BAL_PERIOD",
                DocRefId = "2026-09-01",
                DocTitle = "Kỳ kiểm thử 2026-09-01",
                InvCode = "ALL",
                AmountOrVariance = 150,
                SubmittedBy = "maker01"
            });
            Assert.Equal(HttpStatusCode.OK, sub2.StatusCode);
            var inst2Data = JsonDocument.Parse(await sub2.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
            Assert.Equal("MAT-VAR-HIGH", inst2Data.GetProperty("ruleCode").GetString());
            Assert.Equal(3, inst2Data.GetProperty("totalSteps").GetInt32());
            var inst2Id = inst2Data.GetProperty("id").GetInt32();

            var rejRes = await client.PostAsJsonAsync($"/api/v1/approvals/{inst2Id}/decide", new { Decision = "Reject", Actor = "kcs01", Comment = "Sai lệch số liệu lớn" });
            Assert.Equal(HttpStatusCode.OK, rejRes.StatusCode);
            Assert.Equal("REJECTED", JsonDocument.Parse(await rejRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("status").GetString());

            // 7. Overdue escalation (seeded APR-2026-0002 quá hạn SLA 3h)
            var inboxOverdue = JsonDocument.Parse(await (await client.GetAsync("/api/v1/approvals/inbox?scope=overdue")).Content.ReadAsStringAsync()).RootElement;
            Assert.True(inboxOverdue.GetProperty("totalCount").GetInt32() >= 1);

            var escRes = await client.PostAsJsonAsync("/api/v1/approvals/escalate-overdue", new { Actor = "sla-job" });
            Assert.Equal(HttpStatusCode.OK, escRes.StatusCode);
            var escRoot = JsonDocument.Parse(await escRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(escRoot.GetProperty("escalatedCount").GetInt32() >= 1);

            // 8. Export Excel & PDF + Delete rule
            var xlsx = await (await client.GetAsync("/api/v1/approval-matrix/export.xlsx")).Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', xlsx[0]);
            Assert.Equal((byte)'K', xlsx[1]);
            var pdf = await (await client.GetAsync("/api/v1/approval-matrix/export.pdf")).Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));

            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/approval-matrix/rules/{createdRuleId}")).StatusCode);
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }

    [Fact]
    public async Task AuditTrail_List_FieldDiff_RestorePreview_And_LockGuard_Work()
    {
        var (app, client, conn) = await StartServerAsync();
        try
        {
            // 1. Tạo hoạt động thật trên ApprInvBal để phát sinh EntityAuditLog mới
            var periodCode = "2026-10-01";
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/reconcile", new { PeriodCode = periodCode, InvCode = "ALL", Actor = "appr-job" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/approve", new { PeriodCode = periodCode, Actor = "chief-acc", Note = "Duyệt thử Audit" })).StatusCode);

            // 2. Truy vấn danh sách audit trail
            var auditRes = await client.GetAsync($"/api/v1/audit-trail?entityKey={periodCode}");
            Assert.Equal(HttpStatusCode.OK, auditRes.StatusCode);
            var auditRoot = JsonDocument.Parse(await auditRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(auditRoot.GetProperty("totalCount").GetInt32() >= 1);
            var entryId = auditRoot.GetProperty("items")[0].GetProperty("id").GetInt32();

            // 3. Field Diff endpoint
            var diffRes = await client.GetAsync($"/api/v1/audit-trail/{entryId}/diff");
            Assert.Equal(HttpStatusCode.OK, diffRes.StatusCode);
            var diffRoot = JsonDocument.Parse(await diffRes.Content.ReadAsStringAsync()).RootElement;
            Assert.True(diffRoot.GetProperty("changes").GetArrayLength() >= 1);
            Assert.True(diffRoot.GetProperty("history").GetArrayLength() >= 1);

            // 4. Dry-run Restore Preview khi kỳ chưa bị LOCK -> canRestore = true
            var previewOk = await client.PostAsJsonAsync($"/api/v1/audit-trail/{entryId}/restore-preview", new { TargetMode = "before" });
            Assert.Equal(HttpStatusCode.OK, previewOk.StatusCode);
            var previewOkRoot = JsonDocument.Parse(await previewOk.Content.ReadAsStringAsync()).RootElement;
            Assert.True(previewOkRoot.GetProperty("dryRun").GetBoolean());
            Assert.True(previewOkRoot.GetProperty("canRestore").GetBoolean());
            Assert.True(previewOkRoot.GetProperty("revertChanges").GetArrayLength() >= 1);

            // 5. Khóa cứng kỳ (LOCK) rồi kiểm tra Restore Preview -> canRestore = false (cảnh báo LOCKED)
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/inv-bal-approval/lock", new { PeriodCode = periodCode, Actor = "cfo" })).StatusCode);
            var previewLocked = await client.PostAsJsonAsync($"/api/v1/audit-trail/{entryId}/restore-preview", new { TargetMode = "before" });
            Assert.Equal(HttpStatusCode.OK, previewLocked.StatusCode);
            var previewLockedRoot = JsonDocument.Parse(await previewLocked.Content.ReadAsStringAsync()).RootElement;
            Assert.False(previewLockedRoot.GetProperty("canRestore").GetBoolean());
            Assert.True(previewLockedRoot.GetProperty("warnings").GetArrayLength() >= 1);

            // 6. Export Audit Trail Excel & PDF
            var xlsx = await (await client.GetAsync("/api/v1/audit-trail/export.xlsx")).Content.ReadAsByteArrayAsync();
            Assert.Equal((byte)'P', xlsx[0]);
            Assert.Equal((byte)'K', xlsx[1]);
            var pdf = await (await client.GetAsync("/api/v1/audit-trail/export.pdf")).Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
            await conn.DisposeAsync();
        }
    }
}
