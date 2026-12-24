using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Controllers đóng gói 7 nhóm API còn thiếu của iNOS.InBrand (InvInventoryVerifiedID, ELTSSyncManual,
/// QueSync, MapIDInBox, ReportServer, MstNNT, OSInos) và 2 phân hệ P0 (bizSupplier.web &amp; ApprInvBal.Console).
/// </summary>
[ApiController]
[Authorize]
public class TraceClosingController(ITraceClosingService svc, ITraceExportService exportSvc) : ControllerBase
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfMime = "application/pdf";

    private string Actor() => User?.Identity is { IsAuthenticated: true, Name: { Length: > 0 } name } ? name : Request.Headers["X-Actor"].FirstOrDefault() ?? "admin";

    // ── 1. InvInventoryVerifiedID ───────────────────────────────────────────

    [HttpGet("/api/v1/verified-ids")]
    public async Task<IActionResult> ListVerifiedIds(
        [FromQuery] string? q,
        [FromQuery] string? partCode,
        [FromQuery] string? invCode,
        [FromQuery] string? flagRecall,
        [FromQuery] string? flagBlock,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15)
        => Ok(await svc.ListVerifiedIdsAsync(q, partCode, invCode, flagRecall, flagBlock, page, pageSize));

    [HttpGet("/api/v1/verified-ids/{idNo}")]
    public async Task<IActionResult> GetVerifiedId(string idNo)
    {
        var item = await svc.GetVerifiedIdDetailAsync(Uri.UnescapeDataString(idNo));
        return item == null ? NotFound(new { error = $"Không tìm thấy tem {idNo}." }) : Ok(item);
    }

    [HttpPost("/api/v1/verified-ids")]
    public async Task<IActionResult> UpsertVerifiedId([FromBody] VerifiedIdSaveReq req)
    {
        var (ok, msg, item) = await svc.UpsertVerifiedIdAsync(req, Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/verified-ids/scan-check")]
    public async Task<IActionResult> ScanCheckVerifiedId([FromBody] VerifiedIdScanCheckReq req)
        => Ok(await svc.ScanCheckVerifiedIdAsync(req));

    [HttpPost("/api/v1/verified-ids/{idNo}/recall")]
    public async Task<IActionResult> ToggleVerifiedIdRecall(string idNo, [FromBody] VerifiedIdToggleReq req)
    {
        var (ok, msg, item) = await svc.ToggleVerifiedIdRecallAsync(Uri.UnescapeDataString(idNo), req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpPost("/api/v1/verified-ids/{idNo}/block")]
    public async Task<IActionResult> ToggleVerifiedIdBlock(string idNo, [FromBody] VerifiedIdToggleReq req)
    {
        var (ok, msg, item) = await svc.ToggleVerifiedIdBlockAsync(Uri.UnescapeDataString(idNo), req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    // ── 2. ELTSSyncManual ───────────────────────────────────────────────────

    [HttpGet("/api/v1/elts-sync")]
    public async Task<IActionResult> GetEltsSyncCombined([FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        var status = await svc.GetEltsStatusAsync();
        var logs = await svc.ListEltsLogsAsync(page, pageSize);
        var queue = await svc.ListQueSyncAsync(null, null, 1, 10);
        return Ok(new { status, logs, queue });
    }

    [HttpPost("/api/v1/elts-sync")]
    public async Task<IActionResult> TriggerEltsSyncRoot([FromBody] EltsSyncTriggerReq? req)
    {
        var log = await svc.TriggerEltsSyncAsync(req ?? new EltsSyncTriggerReq("VERIFIED_ID", Actor()));
        return Ok(new { ok = true, message = $"Đồng bộ {log.SyncType} hoàn tất ({log.SuccessCount} bản ghi).", data = log });
    }

    [HttpGet("/api/v1/elts-sync/status")]
    public async Task<IActionResult> GetEltsStatus()
        => Ok(await svc.GetEltsStatusAsync());

    [HttpGet("/api/v1/elts-sync/logs")]
    public async Task<IActionResult> ListEltsLogs([FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListEltsLogsAsync(page, pageSize));

    [HttpPost("/api/v1/elts-sync/trigger")]
    public async Task<IActionResult> TriggerEltsSync([FromBody] EltsSyncTriggerReq req)
    {
        var log = await svc.TriggerEltsSyncAsync(req);
        return Ok(new { ok = true, message = $"Đồng bộ {log.SyncType} hoàn tất ({log.SuccessCount} bản ghi).", data = log });
    }

    // ── 3. QueSync ──────────────────────────────────────────────────────────

    [HttpGet("/api/v1/que-sync")]
    public async Task<IActionResult> ListQueSync([FromQuery] string? status, [FromQuery] string? queueType, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListQueSyncAsync(status, queueType, page, pageSize));

    [HttpPost("/api/v1/que-sync")]
    public async Task<IActionResult> EnqueueSync([FromBody] QueSyncEnqueueReq req)
    {
        var (ok, msg, item) = await svc.EnqueueSyncAsync(req);
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/que-sync/process")]
    public async Task<IActionResult> ProcessQueSync()
        => Ok(await svc.ProcessPendingQueSyncAsync(Actor()));

    [HttpPost("/api/v1/que-sync/{id:int}/retry")]
    public async Task<IActionResult> RetryQueSync(int id)
    {
        var (ok, msg, item) = await svc.RetryQueSyncAsync(id, Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpDelete("/api/v1/que-sync/{id:int}")]
    public async Task<IActionResult> DeleteQueSync(int id)
    {
        var (ok, msg) = await svc.DeleteQueSyncAsync(id);
        return ok ? Ok(new { ok, message = msg }) : NotFound(new { error = msg });
    }

    // ── 4. MapIDInBox ───────────────────────────────────────────────────────

    [HttpGet("/api/v1/map-id-in-box")]
    [HttpGet("/api/v1/map-id-box")]
    public async Task<IActionResult> ListMapIdInBox([FromQuery] string? boxNo, [FromQuery] string? idNo, [FromQuery] string? invCode, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListMapIdInBoxAsync(boxNo, idNo, invCode, page, pageSize));

    [HttpGet("/api/v1/map-id-in-box/by-id/{idNo}")]
    [HttpGet("/api/v1/map-id-box/by-id/{idNo}")]
    public async Task<IActionResult> GetMapIdInBoxById(string idNo)
        => Ok(await svc.GetBoxMappingByIdAsync(Uri.UnescapeDataString(idNo)));

    [HttpPost("/api/v1/map-id-in-box/add")]
    [HttpPost("/api/v1/map-id-box")]
    public async Task<IActionResult> AddToBox([FromBody] MapBoxAddReq req)
    {
        var (ok, msg, count) = await svc.AddToBoxAsync(req);
        return ok ? Ok(new { ok, message = msg, mappedCount = count }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/map-id-in-box/merge")]
    [HttpPost("/api/v1/map-id-box/merge")]
    public async Task<IActionResult> MergeBoxes([FromBody] MapBoxMergeReq req)
    {
        var (ok, msg, count) = await svc.MergeBoxesAsync(req);
        return ok ? Ok(new { ok, message = msg, movedCount = count }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/map-id-in-box/restore")]
    [HttpPost("/api/v1/map-id-box/restore")]
    public async Task<IActionResult> RestoreBox([FromBody] MapBoxRestoreReq req)
    {
        var (ok, msg, count) = await svc.RestoreBoxAsync(req);
        return ok ? Ok(new { ok, message = msg, restoredCount = count }) : BadRequest(new { error = msg });
    }

    [HttpGet("/api/v1/map-id-in-box/history")]
    [HttpGet("/api/v1/map-id-box/history")]
    public async Task<IActionResult> ListMapBoxHistory([FromQuery] string? boxNo, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListMapBoxHistoryAsync(boxNo, page, pageSize));

    // ── 5. ReportServer ─────────────────────────────────────────────────────

    [HttpGet("/api/v1/report-server/summary")]
    public async Task<IActionResult> ReportServerSummary()
        => Ok(await svc.GetReportServerSummaryAsync());

    [HttpGet("/api/v1/report-server/verified-ids")]
    public async Task<IActionResult> ReportVerifiedIds([FromQuery] string? invCode, [FromQuery] string? partCode, [FromQuery] string? flagSales, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ReportVerifiedIdsAsync(invCode, partCode, flagSales, page, pageSize));

    [HttpGet("/api/v1/report-server/balance-serial")]
    public async Task<IActionResult> ReportBalanceSerial([FromQuery] string? invCode, [FromQuery] string? partCode)
        => Ok(await svc.ReportBalanceSerialAsync(invCode, partCode));

    [HttpGet("/api/v1/report-server/nnt")]
    public async Task<IActionResult> ReportNnt([FromQuery] string? q)
        => Ok(await svc.ReportNntAsync(q));

    [HttpGet("/api/v1/report-server/invoices")]
    public async Task<IActionResult> ReportInvoices([FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ReportInvoicesAsync(page, pageSize));

    [HttpPost("/api/v1/report-server/activate-pin")]
    public async Task<IActionResult> ReportActivatePin([FromBody] ActivatePinReq req)
    {
        var (ok, msg, data) = await svc.ReportActivatePinAsync(req);
        return ok ? Ok(new { ok, message = msg, data }) : BadRequest(new { error = msg });
    }

    // ── 6. MstNNT ───────────────────────────────────────────────────────────

    [HttpGet("/api/v1/mst-nnt")]
    public async Task<IActionResult> ListMstNnt([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListMstNntAsync(q, page, pageSize));

    [HttpPost("/api/v1/mst-nnt")]
    public async Task<IActionResult> CreateMstNnt([FromBody] MstNntSaveReq req)
    {
        var (ok, msg, item) = await svc.CreateMstNntAsync(req, Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPut("/api/v1/mst-nnt/{mst}")]
    public async Task<IActionResult> UpdateMstNnt(string mst, [FromBody] MstNntSaveReq req)
    {
        var (ok, msg, item) = await svc.UpdateMstNntAsync(Uri.UnescapeDataString(mst), req, Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpDelete("/api/v1/mst-nnt/{mst}")]
    public async Task<IActionResult> DeleteMstNnt(string mst)
    {
        var (ok, msg) = await svc.DeleteMstNntAsync(Uri.UnescapeDataString(mst));
        return ok ? Ok(new { ok, message = msg }) : NotFound(new { error = msg });
    }

    [HttpPost("/api/v1/mst-nnt/{mst}/register-status")]
    public async Task<IActionResult> UpdateMstNntStatus(string mst, [FromBody] StatusReq req)
    {
        var (ok, msg, item) = await svc.UpdateMstNntStatusAsync(Uri.UnescapeDataString(mst), req.Status ?? "APPROVED", Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpPost("/api/v1/mst-nnt/{mst}/que-sync")]
    public async Task<IActionResult> EnqueueMstNntSync(string mst)
    {
        var (ok, msg, item) = await svc.EnqueueMstNntSyncAsync(Uri.UnescapeDataString(mst), Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    // ── 7. OSInos ───────────────────────────────────────────────────────────

    [HttpGet("/api/v1/os-inos/packages")]
    public async Task<IActionResult> ListOsInosPackages()
        => Ok(await svc.ListOsInosPackagesAsync());

    [HttpGet("/api/v1/os-inos/licenses")]
    public async Task<IActionResult> ListOsInosLicenses()
        => Ok(await svc.ListOsInosLicensesAsync());

    [HttpPost("/api/v1/os-inos/licenses")]
    public async Task<IActionResult> SaveOsInosLicense([FromBody] OsInosLicenseSaveReq req)
    {
        var (ok, msg, item) = await svc.SaveOsInosLicenseAsync(req);
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpGet("/api/v1/os-inos/orders")]
    public async Task<IActionResult> ListOsInosOrders()
        => Ok(await svc.ListOsInosOrdersAsync());

    [HttpPost("/api/v1/os-inos/orders")]
    public async Task<IActionResult> CreateOsInosOrder([FromBody] OsInosOrderCreateReq req)
    {
        var (ok, msg, order) = await svc.CreateOsInosOrderAsync(req);
        return ok ? Ok(new { ok, message = msg, data = order }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/os-inos/orders/{orderNo}/activate")]
    public async Task<IActionResult> ActivateOsInosOrder(string orderNo)
    {
        var (ok, msg, order, lic) = await svc.ActivateOsInosOrderAsync(Uri.UnescapeDataString(orderNo));
        return ok ? Ok(new { ok, message = msg, order, license = lic }) : NotFound(new { error = msg });
    }

    // ── P0 Module 1: bizSupplier.web ────────────────────────────────────────

    [HttpGet("/api/v1/supplier-portal/summary")]
    public async Task<IActionResult> GetSupplierPortalSummary()
        => Ok(await svc.GetSupplierPortalSummaryAsync());

    [HttpGet("/api/v1/supplier-portal/suppliers")]
    public async Task<IActionResult> ListSuppliers([FromQuery] string? q, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListSuppliersAsync(q, status, page, pageSize));

    [HttpPost("/api/v1/supplier-portal/suppliers")]
    public async Task<IActionResult> CreateSupplier([FromBody] SupplierSaveReq req)
    {
        var (ok, msg, item) = await svc.CreateSupplierAsync(req, Actor());
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPut("/api/v1/supplier-portal/suppliers/{supCode}")]
    public async Task<IActionResult> UpdateSupplier(string supCode, [FromBody] SupplierSaveReq req)
    {
        var (ok, msg, item) = await svc.UpdateSupplierAsync(Uri.UnescapeDataString(supCode), req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpPost("/api/v1/supplier-portal/suppliers/{supCode}/approve")]
    public async Task<IActionResult> ApproveSupplier(string supCode, [FromQuery] bool suspend = false)
    {
        var (ok, msg, item) = await svc.ApproveSupplierAsync(Uri.UnescapeDataString(supCode), Actor(), suspend);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpGet("/api/v1/supplier-portal/lots")]
    [HttpGet("/api/v1/biz-supplier/lots")]
    public async Task<IActionResult> ListSupplierLots([FromQuery] string? q, [FromQuery] string? supCode, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListSupplierLotsAsync(q, supCode, status, page, pageSize));

    [HttpPost("/api/v1/supplier-portal/lots")]
    [HttpPost("/api/v1/biz-supplier/lots")]
    public async Task<IActionResult> SubmitSupplierLot([FromBody] SupplierLotSaveReq req)
    {
        var (ok, msg, item) = await svc.SubmitSupplierLotAsync(req);
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/supplier-portal/lots/{id:int}/verify")]
    [HttpPost("/api/v1/biz-supplier/lots/{id:int}/verify")]
    public async Task<IActionResult> VerifySupplierLot(int id, [FromBody] SupplierLotVerifyReq req)
    {
        var (ok, msg, item) = await svc.VerifySupplierLotAsync(id, req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpGet("/api/v1/supplier-portal/asns")]
    [HttpGet("/api/v1/biz-supplier/deliveries")]
    [HttpGet("/api/v1/biz-supplier/orders")]
    public async Task<IActionResult> ListSupplierAsns([FromQuery] string? q, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListSupplierAsnsAsync(q, status, page, pageSize));

    [HttpPost("/api/v1/supplier-portal/asns")]
    [HttpPost("/api/v1/biz-supplier/deliveries")]
    [HttpPost("/api/v1/biz-supplier/orders")]
    public async Task<IActionResult> CreateSupplierAsn([FromBody] SupplierAsnSaveReq req)
    {
        var (ok, msg, item) = await svc.CreateSupplierAsnAsync(req);
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/supplier-portal/asns/{id:int}/status")]
    [HttpPost("/api/v1/biz-supplier/deliveries/{id:int}/status")]
    public async Task<IActionResult> UpdateSupplierAsnStatus(int id, [FromBody] SupplierAsnStatusReq req)
    {
        var (ok, msg, item) = await svc.UpdateSupplierAsnStatusAsync(id, req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpGet("/api/v1/supplier-portal/recall-responses")]
    public async Task<IActionResult> ListSupplierRecallResponses([FromQuery] string? q, [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListSupplierRecallResponsesAsync(q, status, page, pageSize));

    [HttpPost("/api/v1/supplier-portal/recall-responses")]
    public async Task<IActionResult> CreateSupplierRecallResponse([FromBody] SupplierRecallSaveReq req)
    {
        var (ok, msg, item) = await svc.CreateSupplierRecallResponseAsync(req);
        return ok ? Ok(new { ok, message = msg, data = item }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/supplier-portal/recall-responses/{id:int}/respond")]
    public async Task<IActionResult> RespondSupplierRecall(int id, [FromBody] SupplierRecallRespondReq req)
    {
        var (ok, msg, item) = await svc.RespondSupplierRecallAsync(id, req);
        return ok ? Ok(new { ok, message = msg, data = item }) : NotFound(new { error = msg });
    }

    [HttpGet("/api/v1/supplier-portal/export.{ext}")]
    public async Task<IActionResult> ExportSupplierPortal(string ext)
    {
        var req = await svc.BuildSupplierExportRequestAsync();
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(exportSvc.ExportTablePdf(req), PdfMime, $"{req.FileName}.pdf");
        return File(exportSvc.ExportTableExcel(req), XlsxMime, $"{req.FileName}.xlsx");
    }

    // ── P0 Module 2: ApprInvBal.Console ─────────────────────────────────────

    [HttpGet("/api/v1/appr-inv-bal/pending")]
    public async Task<IActionResult> ListApprInvBalPending()
        => Ok(await svc.GetPendingApprovalsAsync());

    [HttpPost("/api/v1/appr-inv-bal/{id:int}/approve")]
    public async Task<IActionResult> ApproveApprInvBalItem(int id, [FromQuery] string? scope, [FromBody] ApprInvBalDecisionReq? req)
    {
        var (ok, msg, data) = await svc.ApproveApprovalItemByIdAsync(id, scope, Actor(), req?.Note);
        return ok ? Ok(new { ok, message = msg, data }) : BadRequest(new { error = msg, data });
    }

    [HttpPost("/api/v1/appr-inv-bal/{id:int}/reject")]
    public async Task<IActionResult> RejectApprInvBalItem(int id, [FromQuery] string? scope, [FromBody] ApprInvBalDecisionReq? req)
    {
        var (ok, msg, data) = await svc.RejectApprovalItemByIdAsync(id, scope, Actor(), req?.Reason ?? req?.Note);
        return ok ? Ok(new { ok, message = msg, data }) : BadRequest(new { error = msg, data });
    }

    [HttpGet("/api/v1/inv-bal-approval/periods")]
    public async Task<IActionResult> ListApprovalPeriods()
        => Ok(await svc.ListApprovalPeriodsAsync());

    [HttpGet("/api/v1/inv-bal-approval/lines")]
    public async Task<IActionResult> ListApprovalLines([FromQuery] string? periodCode, [FromQuery] string? invCode, [FromQuery] bool onlyVariance = false, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await svc.ListApprovalLinesAsync(periodCode, invCode, onlyVariance, q, page, pageSize));

    [HttpGet("/api/v1/inv-bal-approval/logs")]
    public async Task<IActionResult> ListApprovalLogs([FromQuery] string? periodCode)
        => Ok(await svc.ListApprovalLogsAsync(periodCode));

    [HttpPost("/api/v1/inv-bal-approval/reconcile")]
    public async Task<IActionResult> RunReconciliation([FromBody] InvBalPeriodActionReq req)
    {
        var (ok, msg, period) = await svc.RunReconciliationAsync(req);
        return ok ? Ok(new { ok, message = msg, period }) : BadRequest(new { error = msg, period });
    }

    [HttpPost("/api/v1/inv-bal-approval/lines/{id:int}/resolve")]
    public async Task<IActionResult> ResolveApprovalLine(int id, [FromBody] InvBalResolveLineReq req)
    {
        var (ok, msg, line) = await svc.ResolveApprovalLineAsync(id, req);
        return ok ? Ok(new { ok, message = msg, data = line }) : BadRequest(new { error = msg });
    }

    [HttpPost("/api/v1/inv-bal-approval/approve")]
    public async Task<IActionResult> ApprovePeriod([FromBody] InvBalPeriodActionReq req)
    {
        var (ok, msg, period) = await svc.ApprovePeriodAsync(req);
        return ok ? Ok(new { ok, message = msg, period }) : BadRequest(new { error = msg, period });
    }

    [HttpPost("/api/v1/inv-bal-approval/lock")]
    public async Task<IActionResult> LockPeriod([FromBody] InvBalPeriodActionReq req)
    {
        var (ok, msg, period) = await svc.LockPeriodAsync(req);
        return ok ? Ok(new { ok, message = msg, period }) : BadRequest(new { error = msg, period });
    }

    [HttpPost("/api/v1/inv-bal-approval/reopen")]
    public async Task<IActionResult> ReopenPeriod([FromBody] InvBalPeriodActionReq req)
    {
        var (ok, msg, period) = await svc.ReopenPeriodAsync(req);
        return ok ? Ok(new { ok, message = msg, period }) : BadRequest(new { error = msg, period });
    }

    [HttpGet("/api/v1/inv-bal-approval/export.{ext}")]
    public async Task<IActionResult> ExportApprovalReport(string ext, [FromQuery] string? periodCode)
    {
        var req = await svc.BuildApprovalExportRequestAsync(periodCode);
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(exportSvc.ExportTablePdf(req), PdfMime, $"{req.FileName}.pdf");
        return File(exportSvc.ExportTableExcel(req), XlsxMime, $"{req.FileName}.xlsx");
    }

    public record StatusReq(string? Status);
    public record ApprInvBalDecisionReq(string? Actor, string? Note, string? Reason);
}
