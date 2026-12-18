using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Endpoints cho Ma trận Phê duyệt N-cấp (Approval Matrix + Workflow Engine + Inbox + SLA Escalation)
/// và Nhật ký Kiểm toán Thống nhất Cấp trường (Unified Audit Trail + Field Diff + Dry-Run Restore Preview).
/// </summary>
[ApiController]
[Authorize]
public class ApprovalAndAuditController(
    IApprovalWorkflowEngine approvalEngine,
    IAuditTrailService auditSvc,
    ITraceExportService exportSvc) : ControllerBase
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfMime = "application/pdf";

    private string Actor() =>
        Request.Headers["X-Actor"].FirstOrDefault()
        ?? User.Identity?.Name
        ?? User.FindFirst("name")?.Value
        ?? User.FindFirst("sub")?.Value
        ?? "admin";

    // ── 1. Configurable N-Step Approval Matrix Rules ───────────────────────

    [HttpGet("/api/v1/approval-matrix/rules")]
    public async Task<IActionResult> ListRules([FromQuery] string? docType, [FromQuery] bool? activeOnly, CancellationToken ct)
        => Ok(await approvalEngine.ListRulesAsync(docType, activeOnly, ct));

    [HttpPost("/api/v1/approval-matrix/rules")]
    public async Task<IActionResult> CreateRule([FromBody] ApprovalMatrixRuleSaveReq req, CancellationToken ct)
    {
        var (ok, msg, rule) = await approvalEngine.CreateRuleAsync(req, Actor(), ct);
        return ok ? Ok(new { ok, message = msg, data = rule }) : BadRequest(new { error = msg });
    }

    [HttpPut("/api/v1/approval-matrix/rules/{id:int}")]
    public async Task<IActionResult> UpdateRule(int id, [FromBody] ApprovalMatrixRuleSaveReq req, CancellationToken ct)
    {
        var (ok, msg, rule) = await approvalEngine.UpdateRuleAsync(id, req, Actor(), ct);
        return ok ? Ok(new { ok, message = msg, data = rule }) : BadRequest(new { error = msg });
    }

    [HttpDelete("/api/v1/approval-matrix/rules/{id:int}")]
    public async Task<IActionResult> DeleteRule(int id, CancellationToken ct)
    {
        var (ok, msg) = await approvalEngine.DeleteRuleAsync(id, Actor(), ct);
        return ok ? Ok(new { ok, message = msg }) : NotFound(new { error = msg });
    }

    [HttpGet("/api/v1/approval-matrix/export.{ext}")]
    public async Task<IActionResult> ExportMatrix(string ext, CancellationToken ct)
    {
        var req = await approvalEngine.BuildApprovalMatrixExportRequestAsync(ct);
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(exportSvc.ExportTablePdf(req), PdfMime, $"{req.FileName}.pdf");
        return File(exportSvc.ExportTableExcel(req), XlsxMime, $"{req.FileName}.xlsx");
    }

    // ── 2. Multi-step Approval Workflow & Unified Inbox ─────────────────────

    [HttpPost("/api/v1/approvals/submit")]
    public async Task<IActionResult> Submit([FromBody] ApprovalSubmitReq req, CancellationToken ct)
    {
        var (ok, msg, inst) = await approvalEngine.SubmitForApprovalAsync(req, Actor(), ct);
        return ok ? Ok(new { ok, message = msg, data = inst }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/approvals/{instanceId:int}/decide")]
    public async Task<IActionResult> Decide(int instanceId, [FromBody] ApprovalDecideReq req, CancellationToken ct)
    {
        var (ok, msg, inst) = await approvalEngine.DecideAsync(instanceId, req, Actor(), ct);
        return ok ? Ok(new { ok, message = msg, data = inst }) : BadRequest(new { error = msg });
    }

    [HttpGet("/api/v1/approvals/inbox")]
    public async Task<IActionResult> GetInbox(
        [FromQuery] string? scope = "all",
        [FromQuery] string? actor = null,
        [FromQuery] string? docType = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(await approvalEngine.GetInboxAsync(scope, actor, docType, page, pageSize, ct));

    [HttpGet("/api/v1/approvals/{instanceId:int}")]
    public async Task<IActionResult> GetInstance(int instanceId, CancellationToken ct)
    {
        var inst = await approvalEngine.GetInstanceDetailAsync(instanceId, ct);
        return inst == null ? NotFound(new { error = $"Không tìm thấy hồ sơ duyệt #{instanceId}." }) : Ok(inst);
    }

    [HttpPost("/api/v1/approvals/escalate-overdue")]
    public async Task<IActionResult> EscalateOverdue([FromBody] ApprovalEscalateReq? req, CancellationToken ct)
        => Ok(await approvalEngine.EscalateOverdueAsync(req?.Actor ?? Actor(), req?.AsOfUtc, ct));

    // ── 3. Unified Entity Audit Trail & Field-Level Diff ────────────────────

    [HttpGet("/api/v1/audit-trail")]
    public async Task<IActionResult> ListAuditTrail(
        [FromQuery] string? entityType = null,
        [FromQuery] string? entityKey = null,
        [FromQuery] string? action = null,
        [FromQuery] string? actor = null,
        [FromQuery] string? q = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(await auditSvc.ListAuditTrailAsync(entityType, entityKey, action, actor, q, fromUtc, toUtc, page, pageSize, ct));

    [HttpGet("/api/v1/audit-trail/{entryId:int}/diff")]
    public async Task<IActionResult> GetAuditDiff(int entryId, CancellationToken ct)
    {
        var res = await auditSvc.GetAuditDiffAsync(entryId, ct);
        return res == null ? NotFound(new { error = $"Không tìm thấy bản ghi kiểm toán #{entryId}." }) : Ok(res);
    }

    [HttpPost("/api/v1/audit-trail/{entryId:int}/restore-preview")]
    public async Task<IActionResult> RestorePreview(int entryId, [FromBody] RestorePreviewReq? req, CancellationToken ct)
    {
        var res = await auditSvc.RestorePreviewAsync(entryId, req?.TargetMode, ct);
        return res == null ? NotFound(new { error = $"Không tìm thấy bản ghi kiểm toán #{entryId}." }) : Ok(res);
    }

    [HttpGet("/api/v1/audit-trail/export.{ext}")]
    public async Task<IActionResult> ExportAuditTrail(
        string ext,
        [FromQuery] string? entityType = null,
        [FromQuery] string? action = null,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        var req = await auditSvc.BuildAuditExportRequestAsync(entityType, action, q, ct);
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(exportSvc.ExportTablePdf(req), PdfMime, $"{req.FileName}.pdf");
        return File(exportSvc.ExportTableExcel(req), XlsxMime, $"{req.FileName}.xlsx");
    }

    public record RestorePreviewReq(string? TargetMode);
}
