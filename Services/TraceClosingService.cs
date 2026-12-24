using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

// ═══════════════════════════════════════════════════════════════════════════
// REQUEST / RESPONSE RECORDS FOR 7 INBRAND APIs + bizSupplier.web + ApprInvBal.Console
// ═══════════════════════════════════════════════════════════════════════════

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize, object? Summary = null);

public record VerifiedIdSaveReq(
    string? IDNo,
    string? PIN,
    string? ProductCode,
    string? ProductName,
    string? ProductionLotNo,
    string? ProductionDate,
    string? ShiftInCode,
    string? UserKCS,
    string? BoxNo,
    string? CanNo,
    string? InvCode,
    string? IDType);

public record VerifiedIdScanCheckReq(string? IDNo, string? PIN, string? Latitude, string? Longitude, string? Actor);
public record VerifiedIdToggleReq(bool Flag, string? Reason, string? Actor);

public record EltsSyncTriggerReq(string? SyncType, string? Actor);
public record QueSyncEnqueueReq(string? QueueType, string? RefKey, string? PayloadJson, string? Actor);

public record MapBoxAddReq(string? BoxNo, List<string>? IdNos, string? InvCode, string? ProductCode, string? RefBoxNo, string? Actor);
public record MapBoxMergeReq(string? SourceBoxNo, string? TargetBoxNo, string? Actor);
public record MapBoxRestoreReq(string? BoxNo, string? IdNo, string? Actor);

public record MstNntSaveReq(
    string? MST,
    string? NNTFullName,
    string? NetworkID,
    string? MSTParent,
    string? ProvinceCode,
    string? DistrictCode,
    string? DLCode,
    string? NNTAddress,
    string? NNTPhone,
    string? PresentBy,
    string? GovTaxID,
    string? ContactName,
    string? ContactPhone,
    string? ContactEmail,
    string? BizType,
    string? DealerType,
    string? GLN,
    string? FlagActive);

public record OsInosLicenseSaveReq(string? LicenseKey, string? PackageCode, string? MST, string? OrgName, int TotalQuota, int UsedQuota, string? Status);
public record OsInosOrderCreateReq(string? PackageCode, string? MST, int Qty, string? DiscountCode, string? Remark);

public record SupplierSaveReq(
    string? SupCode,
    string? SupType,
    string? SupName,
    string? TaxCode,
    string? ProvinceCode,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? ContactEmail,
    string? CertIso,
    string? OnboardingStatus,
    string? Remark);

public record SupplierLotSaveReq(
    string? SupCode,
    string? PartCode,
    string? LotNo,
    string? ProductionDate,
    string? ExpiryDate,
    double Quantity,
    string? UnitCode,
    string? CoaFileName,
    string? CoaRefNo,
    string? CooFileName,
    string? CooOriginCountry,
    string? Remark);

public record SupplierLotVerifyReq(bool Approve, string? Remark, string? Actor);

public record SupplierAsnSaveReq(
    string? SupCode,
    string? SubmissionNo,
    string? InvCode,
    string? CarrierName,
    string? VehiclePlate,
    string? TrackingNo,
    string? ExpectedArrival,
    double ShippedQty,
    string? Remark);

public record SupplierAsnStatusReq(string? Status, double? ReceivedQty, string? Actor, string? Remark);

public record SupplierRecallSaveReq(
    string? RecallRefNo,
    string? SupCode,
    string? LotNo,
    string? PartCode,
    double AffectedQty,
    double QuarantinedQty,
    string? CorrectiveAction,
    string? EvidenceDoc,
    string? Status);

public record SupplierRecallRespondReq(double QuarantinedQty, string? CorrectiveAction, string? EvidenceDoc, string? Status, string? RespondedBy);

public record InvBalPeriodActionReq(string? PeriodCode, string? InvCode, string? Actor, string? Note);
public record InvBalResolveLineReq(bool Resolved, string? AdjustmentNote);

public interface ITraceClosingService
{
    // 1. InvInventoryVerifiedID
    Task<PagedResult<InvInventoryVerifiedId>> ListVerifiedIdsAsync(string? q, string? partCode, string? invCode, string? flagRecall, string? flagBlock, int page, int pageSize);
    Task<object?> GetVerifiedIdDetailAsync(string idNo);
    Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> UpsertVerifiedIdAsync(VerifiedIdSaveReq req, string actor);
    Task<object> ScanCheckVerifiedIdAsync(VerifiedIdScanCheckReq req);
    Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> ToggleVerifiedIdRecallAsync(string idNo, VerifiedIdToggleReq req);
    Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> ToggleVerifiedIdBlockAsync(string idNo, VerifiedIdToggleReq req);

    // 2. ELTSSyncManual
    Task<object> GetEltsStatusAsync();
    Task<PagedResult<EltsSyncLog>> ListEltsLogsAsync(int page, int pageSize);
    Task<EltsSyncLog> TriggerEltsSyncAsync(EltsSyncTriggerReq req);

    // 3. QueSync
    Task<PagedResult<QueSyncItem>> ListQueSyncAsync(string? status, string? queueType, int page, int pageSize);
    Task<(bool Ok, string Message, QueSyncItem? Item)> EnqueueSyncAsync(QueSyncEnqueueReq req);
    Task<object> ProcessPendingQueSyncAsync(string actor);
    Task<(bool Ok, string Message, QueSyncItem? Item)> RetryQueSyncAsync(int id, string actor);
    Task<(bool Ok, string Message)> DeleteQueSyncAsync(int id);

    // 4. MapIDInBox
    Task<PagedResult<MapIdInBox>> ListMapIdInBoxAsync(string? boxNo, string? idNo, string? invCode, int page, int pageSize);
    Task<object> GetBoxMappingByIdAsync(string idNo);
    Task<(bool Ok, string Message, int MappedCount)> AddToBoxAsync(MapBoxAddReq req);
    Task<(bool Ok, string Message, int MovedCount)> MergeBoxesAsync(MapBoxMergeReq req);
    Task<(bool Ok, string Message, int RestoredCount)> RestoreBoxAsync(MapBoxRestoreReq req);
    Task<PagedResult<MapIdInBoxHist>> ListMapBoxHistoryAsync(string? boxNo, int page, int pageSize);

    // 5. ReportServer
    Task<PagedResult<InvInventoryVerifiedId>> ReportVerifiedIdsAsync(string? invCode, string? partCode, string? flagSales, int page, int pageSize);
    Task<object> ReportBalanceSerialAsync(string? invCode, string? partCode);
    Task<List<MstNnt>> ReportNntAsync(string? q);
    Task<PagedResult<object>> ReportInvoicesAsync(int page, int pageSize);
    Task<object> GetReportServerSummaryAsync();
    Task<(bool Ok, string Message, object? Data)> ReportActivatePinAsync(ActivatePinReq req);

    // 6. MstNNT
    Task<PagedResult<MstNnt>> ListMstNntAsync(string? q, int page, int pageSize);
    Task<(bool Ok, string Message, MstNnt? Item)> CreateMstNntAsync(MstNntSaveReq req, string actor);
    Task<(bool Ok, string Message, MstNnt? Item)> UpdateMstNntAsync(string mst, MstNntSaveReq req, string actor);
    Task<(bool Ok, string Message)> DeleteMstNntAsync(string mst);
    Task<(bool Ok, string Message, MstNnt? Item)> UpdateMstNntStatusAsync(string mst, string status, string actor);
    Task<(bool Ok, string Message, QueSyncItem? QueueItem)> EnqueueMstNntSyncAsync(string mst, string actor);

    // 7. OSInos
    Task<List<OsInosPackage>> ListOsInosPackagesAsync();
    Task<List<OsInosOrgLicense>> ListOsInosLicensesAsync();
    Task<(bool Ok, string Message, OsInosOrgLicense? Item)> SaveOsInosLicenseAsync(OsInosLicenseSaveReq req);
    Task<List<OsInosLicOrder>> ListOsInosOrdersAsync();
    Task<(bool Ok, string Message, OsInosLicOrder? Order)> CreateOsInosOrderAsync(OsInosOrderCreateReq req);
    Task<(bool Ok, string Message, OsInosLicOrder? Order, OsInosOrgLicense? License)> ActivateOsInosOrderAsync(string orderNo);

    // P0 Module 1: bizSupplier.web
    Task<object> GetSupplierPortalSummaryAsync();
    Task<PagedResult<MstSupplier>> ListSuppliersAsync(string? q, string? status, int page, int pageSize);
    Task<(bool Ok, string Message, MstSupplier? Item)> CreateSupplierAsync(SupplierSaveReq req, string actor);
    Task<(bool Ok, string Message, MstSupplier? Item)> UpdateSupplierAsync(string supCode, SupplierSaveReq req);
    Task<(bool Ok, string Message, MstSupplier? Item)> ApproveSupplierAsync(string supCode, string actor, bool suspend = false);
    Task<PagedResult<SupplierLotSubmission>> ListSupplierLotsAsync(string? q, string? supCode, string? status, int page, int pageSize);
    Task<(bool Ok, string Message, SupplierLotSubmission? Item)> SubmitSupplierLotAsync(SupplierLotSaveReq req);
    Task<(bool Ok, string Message, SupplierLotSubmission? Item)> VerifySupplierLotAsync(int id, SupplierLotVerifyReq req);
    Task<PagedResult<SupplierAsnShipment>> ListSupplierAsnsAsync(string? q, string? status, int page, int pageSize);
    Task<(bool Ok, string Message, SupplierAsnShipment? Item)> CreateSupplierAsnAsync(SupplierAsnSaveReq req);
    Task<(bool Ok, string Message, SupplierAsnShipment? Item)> UpdateSupplierAsnStatusAsync(int id, SupplierAsnStatusReq req);
    Task<PagedResult<SupplierRecallResponse>> ListSupplierRecallResponsesAsync(string? q, string? status, int page, int pageSize);
    Task<(bool Ok, string Message, SupplierRecallResponse? Item)> CreateSupplierRecallResponseAsync(SupplierRecallSaveReq req);
    Task<(bool Ok, string Message, SupplierRecallResponse? Item)> RespondSupplierRecallAsync(int id, SupplierRecallRespondReq req);
    Task<TableExportRequest> BuildSupplierExportRequestAsync();

    // P0 Module 2: ApprInvBal.Console
    Task<List<InvBalanceApprovalPeriod>> ListApprovalPeriodsAsync();
    Task<PagedResult<InvBalanceApprovalLine>> ListApprovalLinesAsync(string? periodCode, string? invCode, bool onlyVariance, string? q, int page, int pageSize);
    Task<List<InvBalanceApprovalLog>> ListApprovalLogsAsync(string? periodCode);
    Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> RunReconciliationAsync(InvBalPeriodActionReq req);
    Task<(bool Ok, string Message, InvBalanceApprovalLine? Line)> ResolveApprovalLineAsync(int id, InvBalResolveLineReq req);
    Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> ApprovePeriodAsync(InvBalPeriodActionReq req);
    Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> LockPeriodAsync(InvBalPeriodActionReq req);
    Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> ReopenPeriodAsync(InvBalPeriodActionReq req);
    Task<object> GetPendingApprovalsAsync();
    Task<(bool Ok, string Message, object? Data)> ApproveApprovalItemByIdAsync(int id, string? scope, string actor, string? note);
    Task<(bool Ok, string Message, object? Data)> RejectApprovalItemByIdAsync(int id, string? scope, string actor, string? reason);
    Task<TableExportRequest> BuildApprovalExportRequestAsync(string? periodCode);
}

public class TraceClosingService(AppDbContext db, IBrandPinService brandPinSvc, IAuditTrailService? auditSvc = null) : ITraceClosingService
{
    private static (int page, int pageSize) ClampPaging(int page, int pageSize)
        => (page < 1 ? 1 : page, pageSize is < 1 or > 200 ? 15 : pageSize);

    private static string NowStr() => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");

    private static string DefaultPeriodCode(string? periodCode)
        => string.IsNullOrWhiteSpace(periodCode) ? DateTime.Now.ToString("yyyy-MM") + "-01" : periodCode.Trim();

    // ── 1. InvInventoryVerifiedID ───────────────────────────────────────────

    public async Task<PagedResult<InvInventoryVerifiedId>> ListVerifiedIdsAsync(
        string? q, string? partCode, string? invCode, string? flagRecall, string? flagBlock, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.InvVerifiedIds.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                EF.Functions.Like(x.IDNo, $"%{term}%") ||
                EF.Functions.Like(x.PIN, $"%{term}%") ||
                EF.Functions.Like(x.ProductCode, $"%{term}%") ||
                (x.ProductName != null && EF.Functions.Like(x.ProductName, $"%{term}%")) ||
                (x.ProductionLotNo != null && EF.Functions.Like(x.ProductionLotNo, $"%{term}%")) ||
                (x.BoxNo != null && EF.Functions.Like(x.BoxNo, $"%{term}%")));
        }
        if (!string.IsNullOrWhiteSpace(partCode)) query = query.Where(x => x.ProductCode == partCode.Trim());
        if (!string.IsNullOrWhiteSpace(invCode)) query = query.Where(x => x.InvCode == invCode.Trim());
        if (!string.IsNullOrWhiteSpace(flagRecall)) query = query.Where(x => x.FlagRecall == flagRecall.Trim());
        if (!string.IsNullOrWhiteSpace(flagBlock)) query = query.Where(x => x.FlagBlock == flagBlock.Trim());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var allStats = await db.InvVerifiedIds.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                total = g.Count(),
                recalled = g.Count(x => x.FlagRecall == "1"),
                blocked = g.Count(x => x.FlagBlock == "1"),
                sold = g.Count(x => x.FlagSales == "1"),
                boxed = g.Count(x => x.FlagBox == "1")
            }).FirstOrDefaultAsync();

        return new PagedResult<InvInventoryVerifiedId>(items, total, page, pageSize, allStats ?? new { total = 0, recalled = 0, blocked = 0, sold = 0, boxed = 0 });
    }

    public async Task<object?> GetVerifiedIdDetailAsync(string idNo)
    {
        var key = idNo.Trim();
        var item = await db.InvVerifiedIds.AsNoTracking().FirstOrDefaultAsync(x => x.IDNo == key);
        if (item == null) return null;
        var boxes = await db.MapIdInBoxes.AsNoTracking().Where(m => m.IDNo == key).OrderByDescending(m => m.DTimeCreate).ToListAsync();
        return new { item, boxes };
    }

    public async Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> UpsertVerifiedIdAsync(VerifiedIdSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(req.IDNo) || string.IsNullOrWhiteSpace(req.ProductCode))
            return (false, "Cần nhập IDNo (Mã tem định danh) và ProductCode.", null);

        var idNo = req.IDNo.Trim();
        var prodCode = req.ProductCode.Trim();
        var existing = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == idNo);
        var partName = req.ProductName?.Trim();
        if (string.IsNullOrWhiteSpace(partName))
            partName = await db.MstParts.AsNoTracking().Where(p => p.PartCode == prodCode).Select(p => p.PartName).FirstOrDefaultAsync();

        if (existing == null)
        {
            existing = new InvInventoryVerifiedId
            {
                IDNo = idNo,
                PIN = string.IsNullOrWhiteSpace(req.PIN) ? $"PIN{Random.Shared.Next(100000, 999999)}" : req.PIN.Trim(),
                ProductCode = prodCode,
                ProductName = partName ?? prodCode,
                ProductionLotNo = req.ProductionLotNo?.Trim(),
                ProductionDate = req.ProductionDate?.Trim(),
                ShiftInCode = string.IsNullOrWhiteSpace(req.ShiftInCode) ? "CA1" : req.ShiftInCode.Trim(),
                UserKCS = string.IsNullOrWhiteSpace(req.UserKCS) ? actor : req.UserKCS.Trim(),
                BoxNo = req.BoxNo?.Trim(),
                CanNo = req.CanNo?.Trim(),
                InvCode = string.IsNullOrWhiteSpace(req.InvCode) ? InvConst.DefaultInvCode : req.InvCode.Trim(),
                FlagBox = string.IsNullOrWhiteSpace(req.BoxNo) ? "0" : "1",
                FlagCan = string.IsNullOrWhiteSpace(req.CanNo) ? "0" : "1",
                IDType = string.IsNullOrWhiteSpace(req.IDType) ? "NORMAL" : req.IDType.Trim(),
                LogLUDTimeUTC = NowStr(),
                LogLUBy = actor
            };
            db.InvVerifiedIds.Add(existing);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(req.PIN)) existing.PIN = req.PIN.Trim();
            existing.ProductCode = prodCode;
            existing.ProductName = partName ?? existing.ProductName;
            existing.ProductionLotNo = req.ProductionLotNo?.Trim() ?? existing.ProductionLotNo;
            existing.ProductionDate = req.ProductionDate?.Trim() ?? existing.ProductionDate;
            existing.BoxNo = req.BoxNo?.Trim() ?? existing.BoxNo;
            existing.CanNo = req.CanNo?.Trim() ?? existing.CanNo;
            if (!string.IsNullOrWhiteSpace(req.InvCode)) existing.InvCode = req.InvCode.Trim();
            existing.FlagBox = string.IsNullOrWhiteSpace(existing.BoxNo) ? "0" : "1";
            existing.FlagCan = string.IsNullOrWhiteSpace(existing.CanNo) ? "0" : "1";
            existing.LogLUDTimeUTC = NowStr();
            existing.LogLUBy = actor;
        }

        await db.SaveChangesAsync();
        return (true, $"Đã lưu định danh VerifiedID {existing.IDNo}.", existing);
    }

    public async Task<object> ScanCheckVerifiedIdAsync(VerifiedIdScanCheckReq req)
    {
        if (string.IsNullOrWhiteSpace(req.IDNo))
            return new { valid = false, verdict = "INVALID_INPUT", message = "Cần nhập mã IDNo / Serial cần kiểm tra." };

        var idNo = req.IDNo.Trim();
        var upper = idNo.ToUpperInvariant();
        var item = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo.ToUpper() == upper);
        if (item == null)
            return new { valid = false, verdict = "NOT_FOUND", idNo, message = $"Không tìm thấy tem VerifiedID '{idNo}' trong hệ thống." };

        item.ScanCount += 1;
        item.LastScanAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(req.Latitude)) item.MapLatitude = req.Latitude.Trim();
        if (!string.IsNullOrWhiteSpace(req.Longitude)) item.MapLongitude = req.Longitude.Trim();
        item.LogLUDTimeUTC = NowStr();
        item.LogLUBy = string.IsNullOrWhiteSpace(req.Actor) ? "scanner" : req.Actor.Trim();
        await db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(req.PIN) && !string.Equals(item.PIN, req.PIN.Trim(), StringComparison.OrdinalIgnoreCase))
            return new { valid = false, verdict = "INVALID_PIN", item, message = "Mã PIN xác thực không khớp với tem VerifiedID." };

        if (item.FlagRecall == "1")
            return new { valid = false, verdict = "RECALLED", item, message = $"CẢNH BÁO THU HỒI: Tem {item.IDNo} ({item.ProductName}) thuộc lô bị thu hồi." };

        if (item.FlagBlock == "1")
            return new { valid = false, verdict = "BLOCKED", item, message = $"TEM ĐANG BỊ KHÓA: {item.BlockReason ?? "Đã khóa lưu hành"}." };

        if (item.FlagNG == "1")
            return new { valid = false, verdict = "NG", item, message = $"HÀNG LỖI KCS (NG): Tem {item.IDNo} không đạt chuẩn xuất xưởng." };

        return new
        {
            valid = true,
            verdict = "VALID",
            item,
            message = $"Hợp lệ · {item.ProductName} · Lô {item.ProductionLotNo ?? "—"} · Đã quét {item.ScanCount} lần."
        };
    }

    public async Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> ToggleVerifiedIdRecallAsync(string idNo, VerifiedIdToggleReq req)
    {
        var item = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == idNo.Trim());
        if (item == null) return (false, $"Không tìm thấy VerifiedID {idNo}.", null);

        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();
        item.FlagRecall = req.Flag ? "1" : "0";
        item.BlockReason = req.Flag ? (req.Reason ?? "Thu hồi từ VerifiedID Lifecycle") : item.BlockReason;
        item.LogLUDTimeUTC = NowStr();
        item.LogLUBy = actor;

        var serials = await db.InvBalanceSerials.Where(s => s.SerialNo_Actual == item.IDNo || s.SerialNo == item.IDNo).ToListAsync();
        foreach (var s in serials)
        {
            s.FlagRecall = item.FlagRecall;
            s.RecallReason = req.Flag ? (req.Reason ?? "Thu hồi từ VerifiedID Lifecycle") : null;
            s.RecalledAt = req.Flag ? NowStr() : null;
            s.RecalledBy = req.Flag ? actor : null;
            s.BlockStatus = req.Flag ? "S" : "0";
        }

        await db.SaveChangesAsync();
        return (true, req.Flag ? $"Đã bật cờ thu hồi {item.IDNo}." : $"Đã gỡ cờ thu hồi {item.IDNo}.", item);
    }

    public async Task<(bool Ok, string Message, InvInventoryVerifiedId? Item)> ToggleVerifiedIdBlockAsync(string idNo, VerifiedIdToggleReq req)
    {
        var item = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == idNo.Trim());
        if (item == null) return (false, $"Không tìm thấy VerifiedID {idNo}.", null);

        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();
        item.FlagBlock = req.Flag ? "1" : "0";
        item.BlockReason = req.Flag ? (req.Reason ?? "Khóa lưu hành bởi quản trị") : null;
        item.LogLUDTimeUTC = NowStr();
        item.LogLUBy = actor;

        var serials = await db.InvBalanceSerials.Where(s => s.SerialNo_Actual == item.IDNo || s.SerialNo == item.IDNo).ToListAsync();
        foreach (var s in serials)
            s.BlockStatus = req.Flag ? "S" : "0";

        await db.SaveChangesAsync();
        return (true, req.Flag ? $"Đã khóa tem {item.IDNo}." : $"Đã mở khóa tem {item.IDNo}.", item);
    }

    // ── 2. ELTSSyncManual ───────────────────────────────────────────────────

    public async Task<object> GetEltsStatusAsync()
    {
        var verifiedCount = await db.InvVerifiedIds.AsNoTracking().CountAsync();
        var serialCount = await db.InvBalanceSerials.AsNoTracking().CountAsync();
        var eventCount = await db.Events.AsNoTracking().CountAsync();
        var boxCount = await db.MapIdInBoxes.AsNoTracking().Where(x => x.FlagActive == "1").CountAsync();
        var nntCount = await db.MstNnts.AsNoTracking().CountAsync();
        var syncLogsCount = await db.EltsSyncLogs.AsNoTracking().CountAsync();
        var latest = await db.EltsSyncLogs.AsNoTracking().OrderByDescending(x => x.Id).FirstOrDefaultAsync();

        return new
        {
            verifiedCount,
            serialCount,
            eventCount,
            boxCount,
            nntCount,
            syncLogsCount,
            lastSyncedAtUtc = latest?.SyncedAtUtc,
            lastBatchNo = latest?.SyncBatchNo,
            lastStatus = latest?.Status ?? "READY"
        };
    }

    public async Task<PagedResult<EltsSyncLog>> ListEltsLogsAsync(int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.EltsSyncLogs.AsNoTracking();
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<EltsSyncLog>(items, total, page, pageSize);
    }

    public async Task<EltsSyncLog> TriggerEltsSyncAsync(EltsSyncTriggerReq req)
    {
        var type = string.IsNullOrWhiteSpace(req.SyncType) ? "SNAPSHOT" : req.SyncType.Trim().ToUpperInvariant();
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();

        int count = type switch
        {
            "NNT" => await db.MstNnts.CountAsync(),
            "NETWORK" => await db.MstDealers.CountAsync() + await db.MstAgents.CountAsync(),
            "VERIFIED_ID" => await db.InvVerifiedIds.CountAsync(),
            "BOX" => await db.MapIdInBoxes.CountAsync(x => x.FlagActive == "1"),
            "EVENT" => await db.Events.CountAsync(),
            _ => await db.InvVerifiedIds.CountAsync() + await db.Events.CountAsync() + await db.MstNnts.CountAsync()
        };

        string target = type switch
        {
            "NNT" => "Mst_NNT",
            "NETWORK" => "Mst_Dealer + Mst_Agent",
            "VERIFIED_ID" => "Inv_InventoryVerifiedID",
            "BOX" => "Map_IDInBox",
            "EVENT" => "TraceEvents",
            _ => "AllTraceIndices"
        };

        var log = new EltsSyncLog
        {
            SyncBatchNo = $"ELTS-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            SyncType = type,
            TargetEntity = target,
            RecordCount = count,
            SuccessCount = count,
            ErrorCount = 0,
            Status = "SUCCESS",
            TriggeredBy = actor,
            SyncedAtUtc = DateTime.UtcNow
        };
        db.EltsSyncLogs.Add(log);
        await db.SaveChangesAsync();
        return log;
    }

    // ── 3. QueSync ──────────────────────────────────────────────────────────

    public async Task<PagedResult<QueSyncItem>> ListQueSyncAsync(string? status, string? queueType, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.QueSyncItems.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(queueType)) query = query.Where(x => x.QueueType == queueType.Trim().ToUpperInvariant());

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var summary = await db.QueSyncItems.AsNoTracking().GroupBy(_ => 1).Select(g => new
        {
            total = g.Count(),
            pending = g.Count(x => x.Status == "PENDING"),
            done = g.Count(x => x.Status == "DONE"),
            failed = g.Count(x => x.Status == "FAILED")
        }).FirstOrDefaultAsync();

        return new PagedResult<QueSyncItem>(items, total, page, pageSize, summary ?? new { total = 0, pending = 0, done = 0, failed = 0 });
    }

    public async Task<(bool Ok, string Message, QueSyncItem? Item)> EnqueueSyncAsync(QueSyncEnqueueReq req)
    {
        if (string.IsNullOrWhiteSpace(req.RefKey))
            return (false, "Cần nhập RefKey cho hàng đợi đồng bộ.", null);

        var item = new QueSyncItem
        {
            QueueNo = $"QUE-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            QueueType = string.IsNullOrWhiteSpace(req.QueueType) ? "EVENT" : req.QueueType.Trim().ToUpperInvariant(),
            RefKey = req.RefKey.Trim(),
            PayloadJson = string.IsNullOrWhiteSpace(req.PayloadJson) ? JsonSerializer.Serialize(new { refKey = req.RefKey.Trim() }) : req.PayloadJson.Trim(),
            Status = "PENDING",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedBy = string.IsNullOrWhiteSpace(req.Actor) ? "system" : req.Actor.Trim()
        };
        db.QueSyncItems.Add(item);
        await db.SaveChangesAsync();
        return (true, $"Đã đưa {item.QueueNo} vào hàng đợi QueSync.", item);
    }

    public async Task<object> ProcessPendingQueSyncAsync(string actor)
    {
        var pending = await db.QueSyncItems.Where(x => x.Status == "PENDING" || x.Status == "FAILED").ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var q in pending)
        {
            q.Status = "DONE";
            q.ProcessedAtUtc = now;
            q.ErrorMessage = null;
        }
        if (pending.Count > 0)
        {
            db.EltsSyncLogs.Add(new EltsSyncLog
            {
                SyncBatchNo = $"ELTS-QUE-{now:yyyyMMddHHmmss}",
                SyncType = "QUE_BATCH",
                TargetEntity = "Que_Sync",
                RecordCount = pending.Count,
                SuccessCount = pending.Count,
                ErrorCount = 0,
                Status = "SUCCESS",
                TriggeredBy = actor,
                SyncedAtUtc = now
            });
        }
        await db.SaveChangesAsync();
        return new { processedCount = pending.Count, processedAtUtc = now };
    }

    public async Task<(bool Ok, string Message, QueSyncItem? Item)> RetryQueSyncAsync(int id, string actor)
    {
        var item = await db.QueSyncItems.FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return (false, "Không tìm thấy mục hàng đợi.", null);
        item.RetryCount += 1;
        item.Status = "DONE";
        item.ProcessedAtUtc = DateTime.UtcNow;
        item.ErrorMessage = null;
        await db.SaveChangesAsync();
        return (true, $"Đã xử lý lại {item.QueueNo} (lần {item.RetryCount}).", item);
    }

    public async Task<(bool Ok, string Message)> DeleteQueSyncAsync(int id)
    {
        var item = await db.QueSyncItems.FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return (false, "Không tìm thấy mục hàng đợi.");
        db.QueSyncItems.Remove(item);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa mục hàng đợi {item.QueueNo}.");
    }

    // ── 4. MapIDInBox ───────────────────────────────────────────────────────

    public async Task<PagedResult<MapIdInBox>> ListMapIdInBoxAsync(string? boxNo, string? idNo, string? invCode, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.MapIdInBoxes.AsNoTracking().Where(x => x.FlagActive == "1");
        if (!string.IsNullOrWhiteSpace(boxNo)) query = query.Where(x => EF.Functions.Like(x.BoxNo, $"%{boxNo.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(idNo)) query = query.Where(x => EF.Functions.Like(x.IDNo, $"%{idNo.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(invCode)) query = query.Where(x => x.InvCode == invCode.Trim());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var distinctBoxes = await db.MapIdInBoxes.AsNoTracking().Where(x => x.FlagActive == "1").Select(x => x.BoxNo).Distinct().CountAsync();
        return new PagedResult<MapIdInBox>(items, total, page, pageSize, new { totalMappings = total, distinctBoxes });
    }

    public async Task<object> GetBoxMappingByIdAsync(string idNo)
    {
        var key = idNo.Trim();
        var mappings = await db.MapIdInBoxes.AsNoTracking().Where(x => x.IDNo == key).OrderByDescending(x => x.DTimeCreate).ToListAsync();
        var siblings = new List<MapIdInBox>();
        var activeBox = mappings.FirstOrDefault(m => m.FlagActive == "1")?.BoxNo;
        if (!string.IsNullOrWhiteSpace(activeBox))
            siblings = await db.MapIdInBoxes.AsNoTracking().Where(m => m.BoxNo == activeBox && m.FlagActive == "1").ToListAsync();
        return new { idNo = key, activeBox, mappings, siblings };
    }

    public async Task<(bool Ok, string Message, int MappedCount)> AddToBoxAsync(MapBoxAddReq req)
    {
        if (string.IsNullOrWhiteSpace(req.BoxNo) || req.IdNos == null || req.IdNos.Count == 0)
            return (false, "Cần nhập mã hộp (BoxNo) và danh sách mã IDNo.", 0);

        var boxNo = req.BoxNo.Trim();
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "kcs01" : req.Actor.Trim();
        var invCode = string.IsNullOrWhiteSpace(req.InvCode) ? InvConst.DefaultInvCode : req.InvCode.Trim();
        var mapped = 0;

        foreach (var rawId in req.IdNos.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var vid = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == rawId);
            var serial = await db.InvBalanceSerials.FirstOrDefaultAsync(s => s.SerialNo_Actual == rawId || s.SerialNo == rawId);
            var partCode = req.ProductCode?.Trim() ?? vid?.ProductCode ?? serial?.PartCode ?? "SV-VG111";

            var existing = await db.MapIdInBoxes.FirstOrDefaultAsync(m => m.BoxNo == boxNo && m.IDNo == rawId);
            if (existing == null)
            {
                db.MapIdInBoxes.Add(new MapIdInBox
                {
                    BoxNo = boxNo,
                    IDNo = rawId,
                    InvCode = vid?.InvCode ?? serial?.InvCode ?? invCode,
                    ProductCode = partCode,
                    ProductCodeUser = partCode,
                    ProductName = vid?.ProductName,
                    RefBoxNo = req.RefBoxNo?.Trim(),
                    FlagActive = "1",
                    DTimeCreate = DateTime.UtcNow,
                    LogLUDTimeUTC = NowStr(),
                    LogLUBy = actor
                });
            }
            else
            {
                existing.FlagActive = "1";
                existing.RefBoxNo = req.RefBoxNo?.Trim() ?? existing.RefBoxNo;
                existing.LogLUDTimeUTC = NowStr();
                existing.LogLUBy = actor;
            }

            if (vid != null) { vid.BoxNo = boxNo; vid.FlagBox = "1"; vid.LogLUDTimeUTC = NowStr(); vid.LogLUBy = actor; }
            if (serial != null) { serial.BoxNo = boxNo; serial.FlagBox = "1"; serial.BoxBy = actor; serial.BoxDTime = NowStr(); }

            db.MapIdInBoxHists.Add(new MapIdInBoxHist
            {
                ActionType = "ADD",
                BoxNo = boxNo,
                IDNo = rawId,
                Actor = actor,
                Note = $"Ghép ID {rawId} vào hộp {boxNo}",
                CreatedAtUtc = DateTime.UtcNow
            });
            mapped++;
        }

        await db.SaveChangesAsync();
        return (true, $"Đã đóng gói {mapped} tem vào hộp {boxNo}.", mapped);
    }

    public async Task<(bool Ok, string Message, int MovedCount)> MergeBoxesAsync(MapBoxMergeReq req)
    {
        if (string.IsNullOrWhiteSpace(req.SourceBoxNo) || string.IsNullOrWhiteSpace(req.TargetBoxNo))
            return (false, "Cần nhập SourceBoxNo và TargetBoxNo.", 0);

        var src = req.SourceBoxNo.Trim();
        var dst = req.TargetBoxNo.Trim();
        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase))
            return (false, "Mã hộp nguồn và hộp đích không được trùng nhau.", 0);

        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "kcs01" : req.Actor.Trim();
        var srcRows = await db.MapIdInBoxes.Where(m => m.BoxNo == src && m.FlagActive == "1").ToListAsync();
        if (srcRows.Count == 0) return (false, $"Không tìm thấy tem hoạt động trong hộp {src}.", 0);

        var moved = 0;
        foreach (var r in srcRows)
        {
            r.FlagActive = "0";
            r.FlagReplace = "1";
            r.LogLUDTimeUTC = NowStr();
            r.LogLUBy = actor;

            var dstRow = await db.MapIdInBoxes.FirstOrDefaultAsync(m => m.BoxNo == dst && m.IDNo == r.IDNo);
            if (dstRow == null)
            {
                db.MapIdInBoxes.Add(new MapIdInBox
                {
                    BoxNo = dst,
                    IDNo = r.IDNo,
                    InvCode = r.InvCode,
                    ProductCode = r.ProductCode,
                    ProductCodeUser = r.ProductCodeUser,
                    ProductName = r.ProductName,
                    RefBoxNo = src,
                    FlagActive = "1",
                    DTimeCreate = DateTime.UtcNow,
                    LogLUDTimeUTC = NowStr(),
                    LogLUBy = actor
                });
            }
            else
            {
                dstRow.FlagActive = "1";
                dstRow.RefBoxNo = src;
                dstRow.LogLUDTimeUTC = NowStr();
                dstRow.LogLUBy = actor;
            }

            var vid = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == r.IDNo);
            if (vid != null) { vid.BoxNo = dst; vid.FlagBox = "1"; }
            var serial = await db.InvBalanceSerials.FirstOrDefaultAsync(s => s.SerialNo_Actual == r.IDNo || s.SerialNo == r.IDNo);
            if (serial != null) { serial.BoxNo = dst; serial.FlagBox = "1"; }

            db.MapIdInBoxHists.Add(new MapIdInBoxHist
            {
                ActionType = "MERGE",
                BoxNo = src,
                TargetBoxNo = dst,
                IDNo = r.IDNo,
                Actor = actor,
                Note = $"Gộp từ hộp {src} -> {dst}",
                CreatedAtUtc = DateTime.UtcNow
            });
            moved++;
        }

        await db.SaveChangesAsync();
        return (true, $"Đã gộp {moved} tem từ hộp {src} sang {dst}.", moved);
    }

    public async Task<(bool Ok, string Message, int RestoredCount)> RestoreBoxAsync(MapBoxRestoreReq req)
    {
        if (string.IsNullOrWhiteSpace(req.BoxNo) && string.IsNullOrWhiteSpace(req.IdNo))
            return (false, "Cần nhập BoxNo hoặc IDNo cần tháo/khôi phục.", 0);

        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "kcs01" : req.Actor.Trim();
        var query = db.MapIdInBoxes.Where(m => m.FlagActive == "1");
        if (!string.IsNullOrWhiteSpace(req.BoxNo)) query = query.Where(m => m.BoxNo == req.BoxNo.Trim());
        if (!string.IsNullOrWhiteSpace(req.IdNo)) query = query.Where(m => m.IDNo == req.IdNo.Trim());

        var targets = await query.ToListAsync();
        if (targets.Count == 0) return (false, "Không có ánh xạ hoạt động phù hợp để khôi phục.", 0);

        foreach (var t in targets)
        {
            t.FlagActive = "0";
            t.LogLUDTimeUTC = NowStr();
            t.LogLUBy = actor;

            var vid = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == t.IDNo);
            if (vid != null) { vid.BoxNo = null; vid.FlagBox = "0"; }
            var serial = await db.InvBalanceSerials.FirstOrDefaultAsync(s => s.SerialNo_Actual == t.IDNo || s.SerialNo == t.IDNo);
            if (serial != null) { serial.BoxNo = null; serial.FlagBox = "0"; }

            db.MapIdInBoxHists.Add(new MapIdInBoxHist
            {
                ActionType = "RESTORE",
                BoxNo = t.BoxNo,
                IDNo = t.IDNo,
                Actor = actor,
                Note = $"Tháo/Khôi phục ID {t.IDNo} khỏi hộp {t.BoxNo}",
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
        return (true, $"Đã tháo/khôi phục {targets.Count} ánh xạ khỏi hộp.", targets.Count);
    }

    public async Task<PagedResult<MapIdInBoxHist>> ListMapBoxHistoryAsync(string? boxNo, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.MapIdInBoxHists.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(boxNo))
            query = query.Where(h => h.BoxNo == boxNo.Trim() || h.TargetBoxNo == boxNo.Trim());
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(h => h.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<MapIdInBoxHist>(items, total, page, pageSize);
    }

    // ── 5. ReportServer ─────────────────────────────────────────────────────

    public Task<PagedResult<InvInventoryVerifiedId>> ReportVerifiedIdsAsync(string? invCode, string? partCode, string? flagSales, int page, int pageSize)
        => ListVerifiedIdsAsync(null, partCode, invCode, null, null, page, pageSize);

    public async Task<object> ReportBalanceSerialAsync(string? invCode, string? partCode)
    {
        var balQ = db.InvBalances.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(invCode)) balQ = balQ.Where(b => b.InvCode == invCode.Trim());
        if (!string.IsNullOrWhiteSpace(partCode)) balQ = balQ.Where(b => b.PartCode == partCode.Trim());
        var rows = await balQ.OrderBy(b => b.InvCode).ThenBy(b => b.PartCode).ToListAsync();
        var serTotal = await db.InvBalanceSerials.AsNoTracking().CountAsync();
        return new { rows, totalBalanceQty = rows.Sum(r => r.QtyTotalOK), totalSerialCount = serTotal };
    }

    public async Task<List<MstNnt>> ReportNntAsync(string? q)
    {
        var query = db.MstNnts.AsNoTracking().Where(n => n.FlagActive == "1");
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(n => EF.Functions.Like(n.MST, $"%{term}%") || EF.Functions.Like(n.NNTFullName, $"%{term}%"));
        }
        return await query.AsNoTracking().OrderBy(n => n.MST).ToListAsync();
    }

    public async Task<PagedResult<object>> ReportInvoicesAsync(int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var outs = await db.InvOutFGs.AsNoTracking().OrderByDescending(o => o.Id).ToListAsync();
        var orders = await db.OsInosLicOrders.AsNoTracking().OrderByDescending(o => o.Id).ToListAsync();

        var combined = new List<object>();
        foreach (var o in outs)
        {
            combined.Add(new
            {
                invoiceNo = o.IF_InvOutFGNo,
                sourceType = "XUAT_KHO_FG",
                refCode = o.DLCode,
                invCode = o.InvCode,
                status = o.IF_InvOutFGStatus,
                issuedAt = o.CreateDTimeSv,
                remark = o.Remark ?? "Phiếu xuất kho thành phẩm"
            });
        }
        foreach (var ord in orders)
        {
            combined.Add(new
            {
                invoiceNo = ord.OrderNo,
                sourceType = "BAN_QUYEN_OSINOS",
                refCode = ord.MST,
                invCode = ord.PackageCode,
                status = ord.Status,
                issuedAt = ord.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm"),
                remark = $"Đơn bản quyền {ord.PackageCode} · {ord.TotalAmount:N0} đ"
            });
        }

        var pageItems = combined.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<object>(pageItems, combined.Count, page, pageSize);
    }

    public async Task<(bool Ok, string Message, object? Data)> ReportActivatePinAsync(ActivatePinReq req)
    {
        var res = await brandPinSvc.ActivatePinAsync(req);
        if (res.Success && !string.IsNullOrWhiteSpace(req.SerialOrCode))
        {
            var code = req.SerialOrCode.Trim();
            var vid = await db.InvVerifiedIds.FirstOrDefaultAsync(x => x.IDNo == code);
            if (vid != null)
            {
                vid.FlagSales = "1";
                vid.CustomerName = req.CustomerName?.Trim();
                vid.PhoneNoUser = req.CustomerPhoneNo?.Trim();
                vid.WarrantyDateStart = DateTime.Now.ToString("yyyy-MM-dd");
                vid.LogLUDTimeUTC = NowStr();
                await db.SaveChangesAsync();
            }
        }
        return (res.Success, res.Message, new { res.PrizeStampStatus, res.WarrantyResult, res.Log });
    }

    // ── 6. MstNNT ───────────────────────────────────────────────────────────

    public async Task<PagedResult<MstNnt>> ListMstNntAsync(string? q, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.MstNnts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(n =>
                EF.Functions.Like(n.MST, $"%{term}%") ||
                EF.Functions.Like(n.NNTFullName, $"%{term}%") ||
                (n.GLN != null && EF.Functions.Like(n.GLN, $"%{term}%")));
        }
        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderBy(n => n.MST).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<MstNnt>(items, total, page, pageSize);
    }

    public async Task<(bool Ok, string Message, MstNnt? Item)> CreateMstNntAsync(MstNntSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(req.MST) || string.IsNullOrWhiteSpace(req.NNTFullName))
            return (false, "Cần nhập Mã số thuế (MST) và Tên đầy đủ Người nộp thuế.", null);

        var mst = req.MST.Trim();
        if (await db.MstNnts.AnyAsync(n => n.MST == mst))
            return (false, $"MST {mst} đã tồn tại trong danh mục Mst_NNT.", null);

        var entity = new MstNnt
        {
            MST = mst,
            OrgIDCode = mst,
            NNTFullName = req.NNTFullName.Trim(),
            NetworkID = string.IsNullOrWhiteSpace(req.NetworkID) ? "4221896000" : req.NetworkID.Trim(),
            MSTParent = req.MSTParent?.Trim(),
            ProvinceCode = req.ProvinceCode?.Trim(),
            DistrictCode = req.DistrictCode?.Trim(),
            DLCode = req.DLCode?.Trim(),
            NNTAddress = req.NNTAddress?.Trim(),
            NNTPhone = req.NNTPhone?.Trim(),
            PresentBy = req.PresentBy?.Trim(),
            GovTaxID = req.GovTaxID?.Trim(),
            ContactName = req.ContactName?.Trim(),
            ContactPhone = req.ContactPhone?.Trim(),
            ContactEmail = req.ContactEmail?.Trim(),
            BizType = string.IsNullOrWhiteSpace(req.BizType) ? "PRODUCTION" : req.BizType.Trim(),
            DealerType = string.IsNullOrWhiteSpace(req.DealerType) ? "MANUFACTURER" : req.DealerType.Trim(),
            GLN = req.GLN?.Trim(),
            RegisterStatus = "PENDING",
            FlagActive = string.IsNullOrWhiteSpace(req.FlagActive) ? "1" : req.FlagActive.Trim(),
            LogLUDTimeUTC = NowStr(),
            LogLUBy = actor
        };
        db.MstNnts.Add(entity);
        await db.SaveChangesAsync();
        return (true, $"Đã thêm NNT {entity.MST}.", entity);
    }

    public async Task<(bool Ok, string Message, MstNnt? Item)> UpdateMstNntAsync(string mst, MstNntSaveReq req, string actor)
    {
        var entity = await db.MstNnts.FirstOrDefaultAsync(n => n.MST == mst.Trim());
        if (entity == null) return (false, $"Không tìm thấy NNT MST={mst}.", null);

        if (!string.IsNullOrWhiteSpace(req.NNTFullName)) entity.NNTFullName = req.NNTFullName.Trim();
        entity.NetworkID = req.NetworkID?.Trim() ?? entity.NetworkID;
        entity.MSTParent = req.MSTParent?.Trim() ?? entity.MSTParent;
        entity.ProvinceCode = req.ProvinceCode?.Trim() ?? entity.ProvinceCode;
        entity.DistrictCode = req.DistrictCode?.Trim() ?? entity.DistrictCode;
        entity.DLCode = req.DLCode?.Trim() ?? entity.DLCode;
        entity.NNTAddress = req.NNTAddress?.Trim() ?? entity.NNTAddress;
        entity.NNTPhone = req.NNTPhone?.Trim() ?? entity.NNTPhone;
        entity.PresentBy = req.PresentBy?.Trim() ?? entity.PresentBy;
        entity.GovTaxID = req.GovTaxID?.Trim() ?? entity.GovTaxID;
        entity.ContactName = req.ContactName?.Trim() ?? entity.ContactName;
        entity.ContactEmail = req.ContactEmail?.Trim() ?? entity.ContactEmail;
        entity.GLN = req.GLN?.Trim() ?? entity.GLN;
        if (!string.IsNullOrWhiteSpace(req.BizType)) entity.BizType = req.BizType.Trim();
        if (!string.IsNullOrWhiteSpace(req.DealerType)) entity.DealerType = req.DealerType.Trim();
        if (!string.IsNullOrWhiteSpace(req.FlagActive)) entity.FlagActive = req.FlagActive.Trim();
        entity.LogLUDTimeUTC = NowStr();
        entity.LogLUBy = actor;
        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật NNT {entity.MST}.", entity);
    }

    public async Task<(bool Ok, string Message)> DeleteMstNntAsync(string mst)
    {
        var entity = await db.MstNnts.FirstOrDefaultAsync(n => n.MST == mst.Trim());
        if (entity == null) return (false, $"Không tìm thấy NNT MST={mst}.");
        db.MstNnts.Remove(entity);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa NNT {entity.MST}.");
    }

    public async Task<(bool Ok, string Message, MstNnt? Item)> UpdateMstNntStatusAsync(string mst, string status, string actor)
    {
        var entity = await db.MstNnts.FirstOrDefaultAsync(n => n.MST == mst.Trim());
        if (entity == null) return (false, $"Không tìm thấy NNT MST={mst}.", null);
        entity.RegisterStatus = string.IsNullOrWhiteSpace(status) ? "APPROVED" : status.Trim().ToUpperInvariant();
        entity.LogLUDTimeUTC = NowStr();
        entity.LogLUBy = actor;
        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật trạng thái đăng ký {entity.MST} -> {entity.RegisterStatus}.", entity);
    }

    public async Task<(bool Ok, string Message, QueSyncItem? QueueItem)> EnqueueMstNntSyncAsync(string mst, string actor)
    {
        var entity = await db.MstNnts.AsNoTracking().FirstOrDefaultAsync(n => n.MST == mst.Trim());
        if (entity == null) return (false, $"Không tìm thấy NNT MST={mst}.", null);
        var payload = JsonSerializer.Serialize(new { entity.MST, entity.NNTFullName, entity.GLN, entity.RegisterStatus });
        return await EnqueueSyncAsync(new QueSyncEnqueueReq("NNT", entity.MST, payload, actor));
    }

    // ── 7. OSInos ───────────────────────────────────────────────────────────

    public Task<List<OsInosPackage>> ListOsInosPackagesAsync()
        => db.OsInosPackages.AsNoTracking().OrderBy(p => p.Price).ToListAsync();

    public Task<List<OsInosOrgLicense>> ListOsInosLicensesAsync()
        => db.OsInosOrgLicenses.AsNoTracking().OrderByDescending(l => l.Id).ToListAsync();

    public async Task<(bool Ok, string Message, OsInosOrgLicense? Item)> SaveOsInosLicenseAsync(OsInosLicenseSaveReq req)
    {
        if (string.IsNullOrWhiteSpace(req.PackageCode) || string.IsNullOrWhiteSpace(req.MST))
            return (false, "Cần PackageCode và MST.", null);

        var key = string.IsNullOrWhiteSpace(req.LicenseKey) ? $"LIC-INBRAND-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}" : req.LicenseKey.Trim();
        var existing = await db.OsInosOrgLicenses.FirstOrDefaultAsync(l => l.LicenseKey == key);
        if (existing == null)
        {
            existing = new OsInosOrgLicense
            {
                LicenseKey = key,
                PackageCode = req.PackageCode.Trim(),
                MST = req.MST.Trim(),
                OrgName = req.OrgName?.Trim() ?? "Đơn vị thành viên InBrand",
                TotalQuota = req.TotalQuota > 0 ? req.TotalQuota : 50_000,
                UsedQuota = Math.Max(0, req.UsedQuota),
                Status = string.IsNullOrWhiteSpace(req.Status) ? "ACTIVE" : req.Status.Trim().ToUpperInvariant(),
                StartAtUtc = DateTime.UtcNow,
                EndAtUtc = DateTime.UtcNow.AddYears(1)
            };
            db.OsInosOrgLicenses.Add(existing);
        }
        else
        {
            existing.PackageCode = req.PackageCode.Trim();
            existing.MST = req.MST.Trim();
            if (!string.IsNullOrWhiteSpace(req.OrgName)) existing.OrgName = req.OrgName.Trim();
            if (req.TotalQuota > 0) existing.TotalQuota = req.TotalQuota;
            if (!string.IsNullOrWhiteSpace(req.Status)) existing.Status = req.Status.Trim().ToUpperInvariant();
        }
        await db.SaveChangesAsync();
        return (true, $"Đã lưu License {existing.LicenseKey}.", existing);
    }

    public Task<List<OsInosLicOrder>> ListOsInosOrdersAsync()
        => db.OsInosLicOrders.AsNoTracking().OrderByDescending(o => o.Id).ToListAsync();

    public async Task<(bool Ok, string Message, OsInosLicOrder? Order)> CreateOsInosOrderAsync(OsInosOrderCreateReq req)
    {
        if (string.IsNullOrWhiteSpace(req.PackageCode) || string.IsNullOrWhiteSpace(req.MST))
            return (false, "Cần chọn gói cước (PackageCode) và nhập MST.", null);

        var pkg = await db.OsInosPackages.AsNoTracking().FirstOrDefaultAsync(p => p.PackageCode == req.PackageCode.Trim());
        if (pkg == null) return (false, $"Không tìm thấy gói cước {req.PackageCode}.", null);

        var qty = req.Qty < 1 ? 1 : req.Qty;
        var order = new OsInosLicOrder
        {
            OrderNo = $"ORD-INOS-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(10, 99)}",
            PackageCode = pkg.PackageCode,
            MST = req.MST.Trim(),
            DiscountCode = req.DiscountCode?.Trim(),
            Qty = qty,
            TotalAmount = pkg.Price * qty,
            Status = "PENDING",
            CreatedAtUtc = DateTime.UtcNow,
            Remark = req.Remark?.Trim() ?? $"Đặt mua {qty} × {pkg.Name}"
        };
        db.OsInosLicOrders.Add(order);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo đơn gia hạn bản quyền {order.OrderNo}.", order);
    }

    public async Task<(bool Ok, string Message, OsInosLicOrder? Order, OsInosOrgLicense? License)> ActivateOsInosOrderAsync(string orderNo)
    {
        var order = await db.OsInosLicOrders.FirstOrDefaultAsync(o => o.OrderNo == orderNo.Trim());
        if (order == null) return (false, $"Không tìm thấy đơn hàng {orderNo}.", null, null);
        var pkg = await db.OsInosPackages.AsNoTracking().FirstOrDefaultAsync(p => p.PackageCode == order.PackageCode);

        order.Status = "ACTIVATED";
        order.ActivatedAtUtc = DateTime.UtcNow;

        var nntName = await db.MstNnts.AsNoTracking().Where(n => n.MST == order.MST).Select(n => n.NNTFullName).FirstOrDefaultAsync()
            ?? "Doanh nghiệp sử dụng InBrand";
        var quotaAdd = (pkg?.StampQuota ?? 50_000) * Math.Max(1, order.Qty);

        var lic = await db.OsInosOrgLicenses.FirstOrDefaultAsync(l => l.MST == order.MST && l.Status == "ACTIVE");
        if (lic == null)
        {
            lic = new OsInosOrgLicense
            {
                LicenseKey = $"LIC-{order.MST}-{DateTime.UtcNow:yyyyMMdd}",
                PackageCode = order.PackageCode,
                MST = order.MST,
                OrgName = nntName,
                TotalQuota = quotaAdd,
                UsedQuota = 0,
                Status = "ACTIVE",
                StartAtUtc = DateTime.UtcNow,
                EndAtUtc = DateTime.UtcNow.AddYears(1)
            };
            db.OsInosOrgLicenses.Add(lic);
        }
        else
        {
            lic.PackageCode = order.PackageCode;
            lic.TotalQuota += quotaAdd;
            lic.EndAtUtc = lic.EndAtUtc < DateTime.UtcNow ? DateTime.UtcNow.AddYears(1) : lic.EndAtUtc.AddYears(1);
        }

        await db.SaveChangesAsync();
        return (true, $"Đã kích hoạt đơn {order.OrderNo} · Cộng +{quotaAdd:N0} tem vào bản quyền {lic.LicenseKey}.", order, lic);
    }

    // ── P0 Module 1: bizSupplier.web (Cổng Nhà Cung Cấp) ────────────────────

    public async Task<object> GetSupplierPortalSummaryAsync()
    {
        return new
        {
            totalSuppliers = await db.MstSuppliers.CountAsync(),
            approvedSuppliers = await db.MstSuppliers.CountAsync(s => s.OnboardingStatus == "APPROVED"),
            pendingSuppliers = await db.MstSuppliers.CountAsync(s => s.OnboardingStatus == "SUBMITTED" || s.OnboardingStatus == "DRAFT"),
            totalLots = await db.SupplierLotSubmissions.CountAsync(),
            verifiedLots = await db.SupplierLotSubmissions.CountAsync(l => l.ApprovalStatus == "VERIFIED"),
            pendingLots = await db.SupplierLotSubmissions.CountAsync(l => l.ApprovalStatus == "PENDING"),
            totalAsns = await db.SupplierAsnShipments.CountAsync(),
            inTransitAsns = await db.SupplierAsnShipments.CountAsync(a => a.Status == "IN_TRANSIT" || a.Status == "ARRIVED"),
            openRecalls = await db.SupplierRecallResponses.CountAsync(r => r.Status != "CLOSED")
        };
    }

    public async Task<PagedResult<MstSupplier>> ListSuppliersAsync(string? q, string? status, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.MstSuppliers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(s =>
                EF.Functions.Like(s.SupCode, $"%{term}%") ||
                EF.Functions.Like(s.SupName, $"%{term}%") ||
                (s.TaxCode != null && EF.Functions.Like(s.TaxCode, $"%{term}%")));
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.OnboardingStatus == status.Trim().ToUpperInvariant());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(s => s.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<MstSupplier>(items, total, page, pageSize);
    }

    public async Task<(bool Ok, string Message, MstSupplier? Item)> CreateSupplierAsync(SupplierSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(req.SupCode) || string.IsNullOrWhiteSpace(req.SupName))
            return (false, "Cần nhập Mã NCC (SupCode) và Tên Nhà cung cấp.", null);

        var code = req.SupCode.Trim().ToUpperInvariant();
        if (await db.MstSuppliers.AnyAsync(s => s.SupCode == code))
            return (false, $"Nhà cung cấp '{code}' đã tồn tại.", null);

        var item = new MstSupplier
        {
            SupCode = code,
            SupType = string.IsNullOrWhiteSpace(req.SupType) ? "MATERIAL" : req.SupType.Trim().ToUpperInvariant(),
            SupName = req.SupName.Trim(),
            TaxCode = req.TaxCode?.Trim(),
            ProvinceCode = req.ProvinceCode?.Trim(),
            Address = req.Address?.Trim(),
            ContactName = req.ContactName?.Trim(),
            ContactPhone = req.ContactPhone?.Trim(),
            ContactEmail = req.ContactEmail?.Trim(),
            CertIso = req.CertIso?.Trim(),
            OnboardingStatus = string.IsNullOrWhiteSpace(req.OnboardingStatus) ? "SUBMITTED" : req.OnboardingStatus.Trim().ToUpperInvariant(),
            FlagActive = "1",
            CreatedAtUtc = DateTime.UtcNow,
            Remark = req.Remark?.Trim()
        };
        db.MstSuppliers.Add(item);
        await db.SaveChangesAsync();
        return (true, $"Đã tiếp nhận hồ sơ Nhà cung cấp {item.SupCode}.", item);
    }

    public async Task<(bool Ok, string Message, MstSupplier? Item)> UpdateSupplierAsync(string supCode, SupplierSaveReq req)
    {
        var item = await db.MstSuppliers.FirstOrDefaultAsync(s => s.SupCode == supCode.Trim().ToUpperInvariant());
        if (item == null) return (false, $"Không tìm thấy NCC {supCode}.", null);

        if (!string.IsNullOrWhiteSpace(req.SupName)) item.SupName = req.SupName.Trim();
        if (!string.IsNullOrWhiteSpace(req.SupType)) item.SupType = req.SupType.Trim().ToUpperInvariant();
        item.TaxCode = req.TaxCode?.Trim() ?? item.TaxCode;
        item.ProvinceCode = req.ProvinceCode?.Trim() ?? item.ProvinceCode;
        item.Address = req.Address?.Trim() ?? item.Address;
        item.ContactName = req.ContactName?.Trim() ?? item.ContactName;
        item.ContactPhone = req.ContactPhone?.Trim() ?? item.ContactPhone;
        item.ContactEmail = req.ContactEmail?.Trim() ?? item.ContactEmail;
        item.CertIso = req.CertIso?.Trim() ?? item.CertIso;
        item.Remark = req.Remark?.Trim() ?? item.Remark;
        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật Nhà cung cấp {item.SupCode}.", item);
    }

    public async Task<(bool Ok, string Message, MstSupplier? Item)> ApproveSupplierAsync(string supCode, string actor, bool suspend = false)
    {
        var item = await db.MstSuppliers.FirstOrDefaultAsync(s => s.SupCode == supCode.Trim().ToUpperInvariant());
        if (item == null) return (false, $"Không tìm thấy NCC {supCode}.", null);

        if (item.OnboardingStatus == (suspend ? "SUSPENDED" : "APPROVED")) return (true, $"NCC {item.SupCode} đã ở trạng thái này từ trước.", item); // bấm hai lần không ghi đè người duyệt
        item.OnboardingStatus = suspend ? "SUSPENDED" : "APPROVED";
        item.FlagActive = suspend ? "0" : "1";
        item.ApprovedBy = actor;
        item.ApprovedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (true, suspend ? $"Đã tạm ngưng NCC {item.SupCode}." : $"Đã phê duyệt NCC {item.SupCode}.", item);
    }

    public async Task<PagedResult<SupplierLotSubmission>> ListSupplierLotsAsync(string? q, string? supCode, string? status, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.SupplierLotSubmissions.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(l =>
                EF.Functions.Like(l.SubmissionNo, $"%{term}%") ||
                EF.Functions.Like(l.LotNo, $"%{term}%") ||
                EF.Functions.Like(l.PartCode, $"%{term}%") ||
                EF.Functions.Like(l.SupName, $"%{term}%"));
        }
        if (!string.IsNullOrWhiteSpace(supCode)) query = query.Where(l => l.SupCode == supCode.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(l => l.ApprovalStatus == status.Trim().ToUpperInvariant());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(l => l.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<SupplierLotSubmission>(items, total, page, pageSize);
    }

    public async Task<(bool Ok, string Message, SupplierLotSubmission? Item)> SubmitSupplierLotAsync(SupplierLotSaveReq req)
    {
        if (string.IsNullOrWhiteSpace(req.SupCode) || string.IsNullOrWhiteSpace(req.PartCode) || string.IsNullOrWhiteSpace(req.LotNo))
            return (false, "Cần chọn Nhà cung cấp, Mã sản phẩm và Số lô.", null);
        if (req.Quantity <= 0) return (false, "Số lượng phải lớn hơn 0.", null);

        var supCode = req.SupCode.Trim().ToUpperInvariant();
        var sup = await db.MstSuppliers.AsNoTracking().FirstOrDefaultAsync(s => s.SupCode == supCode);
        if (sup == null) return (false, $"Nhà cung cấp '{supCode}' không tồn tại.", null);

        var partCode = req.PartCode.Trim();
        var partName = await db.MstParts.AsNoTracking().Where(p => p.PartCode == partCode).Select(p => p.PartName).FirstOrDefaultAsync()
            ?? await db.Products.AsNoTracking().Where(p => p.Code == partCode).Select(p => p.Name).FirstOrDefaultAsync()
            ?? partCode;

        var sub = new SupplierLotSubmission
        {
            SubmissionNo = $"LOTSUB-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
            SupCode = sup.SupCode,
            SupName = sup.SupName,
            PartCode = partCode,
            PartName = partName,
            LotNo = req.LotNo.Trim(),
            ProductionDate = string.IsNullOrWhiteSpace(req.ProductionDate) ? DateTime.Now.ToString("yyyy-MM-dd") : req.ProductionDate.Trim(),
            ExpiryDate = req.ExpiryDate?.Trim(),
            Quantity = req.Quantity,
            UnitCode = string.IsNullOrWhiteSpace(req.UnitCode) ? "CAI" : req.UnitCode.Trim(),
            CoaFileName = req.CoaFileName?.Trim(),
            CoaRefNo = req.CoaRefNo?.Trim(),
            CooFileName = req.CooFileName?.Trim(),
            CooOriginCountry = string.IsNullOrWhiteSpace(req.CooOriginCountry) ? "Việt Nam" : req.CooOriginCountry.Trim(),
            ApprovalStatus = "PENDING",
            Remark = req.Remark?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.SupplierLotSubmissions.Add(sub);
        await db.SaveChangesAsync();
        return (true, $"Đã nộp hồ sơ lô {sub.LotNo} kèm chứng từ CoA/CoO ({sub.SubmissionNo}).", sub);
    }

    public async Task<(bool Ok, string Message, SupplierLotSubmission? Item)> VerifySupplierLotAsync(int id, SupplierLotVerifyReq req)
    {
        var item = await db.SupplierLotSubmissions.FirstOrDefaultAsync(l => l.Id == id);
        if (item == null) return (false, "Không tìm thấy hồ sơ khai báo lô.", null);

        item.ApprovalStatus = req.Approve ? "VERIFIED" : "REJECTED";
        item.VerifiedBy = string.IsNullOrWhiteSpace(req.Actor) ? "kcs01" : req.Actor.Trim();
        item.VerifiedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(req.Remark)) item.Remark = req.Remark.Trim();
        await db.SaveChangesAsync();
        return (true, req.Approve ? $"Đã kiểm duyệt CoA/CoO lô {item.LotNo}." : $"Đã từ chối lô {item.LotNo}.", item);
    }

    public async Task<PagedResult<SupplierAsnShipment>> ListSupplierAsnsAsync(string? q, string? status, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.SupplierAsnShipments.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a =>
                EF.Functions.Like(a.AsnNo, $"%{term}%") ||
                EF.Functions.Like(a.SubmissionNo, $"%{term}%") ||
                (a.TrackingNo != null && EF.Functions.Like(a.TrackingNo, $"%{term}%")));
        }
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(a => a.Status == status.Trim().ToUpperInvariant());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<SupplierAsnShipment>(items, total, page, pageSize);
    }

    public async Task<(bool Ok, string Message, SupplierAsnShipment? Item)> CreateSupplierAsnAsync(SupplierAsnSaveReq req)
    {
        if (string.IsNullOrWhiteSpace(req.SupCode) || string.IsNullOrWhiteSpace(req.SubmissionNo))
            return (false, "Cần chọn NCC và Mã hồ sơ lô (SubmissionNo).", null);

        var lot = await db.SupplierLotSubmissions.AsNoTracking().FirstOrDefaultAsync(l => l.SubmissionNo == req.SubmissionNo.Trim());
        if (lot == null) return (false, $"Không tìm thấy hồ sơ lô '{req.SubmissionNo}'.", null);

        var asn = new SupplierAsnShipment
        {
            AsnNo = $"ASN-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
            SupCode = req.SupCode.Trim().ToUpperInvariant(),
            SubmissionNo = lot.SubmissionNo,
            InvCode = string.IsNullOrWhiteSpace(req.InvCode) ? InvConst.DefaultInvCode : req.InvCode.Trim(),
            CarrierName = req.CarrierName?.Trim(),
            VehiclePlate = req.VehiclePlate?.Trim(),
            TrackingNo = req.TrackingNo?.Trim(),
            ExpectedArrival = string.IsNullOrWhiteSpace(req.ExpectedArrival) ? DateTime.Now.AddDays(1).ToString("yyyy-MM-dd") : req.ExpectedArrival.Trim(),
            ShippedQty = req.ShippedQty > 0 ? req.ShippedQty : lot.Quantity,
            ReceivedQty = 0,
            Status = "IN_TRANSIT",
            CreatedAtUtc = DateTime.UtcNow,
            Remark = req.Remark?.Trim()
        };
        db.SupplierAsnShipments.Add(asn);
        await db.SaveChangesAsync();
        return (true, $"Đã phát hành vận đơn ASN {asn.AsnNo}.", asn);
    }

    public async Task<(bool Ok, string Message, SupplierAsnShipment? Item)> UpdateSupplierAsnStatusAsync(int id, SupplierAsnStatusReq req)
    {
        var asn = await db.SupplierAsnShipments.FirstOrDefaultAsync(a => a.Id == id);
        if (asn == null) return (false, "Không tìm thấy vận đơn ASN.", null);

        var nextStatus = string.IsNullOrWhiteSpace(req.Status) ? "RECEIVED" : req.Status.Trim().ToUpperInvariant();
        asn.Status = nextStatus;
        if (req.ReceivedQty.HasValue && req.ReceivedQty.Value >= 0) asn.ReceivedQty = req.ReceivedQty.Value;
        else if (nextStatus == "RECEIVED" && asn.ReceivedQty <= 0) asn.ReceivedQty = asn.ShippedQty;
        if (!string.IsNullOrWhiteSpace(req.Remark)) asn.Remark = req.Remark.Trim();

        // Đồng bộ chặng truy xuất GS1 TraceUnit khi ASN đến nơi / đã nhận kho
        var lotSub = await db.SupplierLotSubmissions.AsNoTracking().FirstOrDefaultAsync(l => l.SubmissionNo == asn.SubmissionNo);
        if (lotSub != null && (nextStatus == "ARRIVED" || nextStatus == "RECEIVED"))
        {
            var unit = await db.Units.Include(u => u.Events).FirstOrDefaultAsync(u => u.LotNo == lotSub.LotNo);
            if (unit != null)
            {
                var targetStage = nextStatus == "RECEIVED" ? EventType.Warehoused : EventType.Shipped;
                var maxStage = unit.LastStage;
                if (maxStage == null || (int)targetStage > (int)maxStage)
                {
                    db.Events.Add(new TraceEvent
                    {
                        UnitId = unit.Id,
                        Type = targetStage,
                        Location = $"Kho {asn.InvCode}",
                        Actor = string.IsNullOrWhiteSpace(req.Actor) ? lotSub.SupName : req.Actor.Trim(),
                        OccurredAt = DateTime.Now,
                        Note = $"ASN {asn.AsnNo} ({nextStatus}) · Thực nhận {asn.ReceivedQty} {lotSub.UnitCode}"
                    });
                }
            }
        }

        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật vận đơn {asn.AsnNo} -> {asn.Status}.", asn);
    }

    public async Task<PagedResult<SupplierRecallResponse>> ListSupplierRecallResponsesAsync(string? q, string? status, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var query = db.SupplierRecallResponses.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r =>
                EF.Functions.Like(r.ResponseNo, $"%{term}%") ||
                EF.Functions.Like(r.RecallRefNo, $"%{term}%") ||
                EF.Functions.Like(r.LotNo, $"%{term}%") ||
                EF.Functions.Like(r.SupCode, $"%{term}%"));
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status.Trim().ToUpperInvariant());

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderByDescending(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<SupplierRecallResponse>(items, total, page, pageSize);
    }

    public async Task<(bool Ok, string Message, SupplierRecallResponse? Item)> CreateSupplierRecallResponseAsync(SupplierRecallSaveReq req)
    {
        if (string.IsNullOrWhiteSpace(req.RecallRefNo) || string.IsNullOrWhiteSpace(req.SupCode) || string.IsNullOrWhiteSpace(req.LotNo))
            return (false, "Cần nhập Mã lệnh thu hồi, Mã NCC và Số lô.", null);

        var rec = new SupplierRecallResponse
        {
            ResponseNo = $"REC-SUP-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}",
            RecallRefNo = req.RecallRefNo.Trim(),
            SupCode = req.SupCode.Trim().ToUpperInvariant(),
            LotNo = req.LotNo.Trim(),
            PartCode = req.PartCode?.Trim() ?? "",
            AffectedQty = Math.Max(0, req.AffectedQty),
            QuarantinedQty = Math.Max(0, req.QuarantinedQty),
            CorrectiveAction = req.CorrectiveAction?.Trim() ?? "Đang rà soát & cách ly lô tại kho",
            EvidenceDoc = req.EvidenceDoc?.Trim(),
            Status = string.IsNullOrWhiteSpace(req.Status) ? "OPEN" : req.Status.Trim().ToUpperInvariant(),
            RespondedBy = "portal",
            RespondedAtUtc = DateTime.UtcNow
        };
        db.SupplierRecallResponses.Add(rec);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo yêu cầu phản hồi thu hồi {rec.ResponseNo}.", rec);
    }

    public async Task<(bool Ok, string Message, SupplierRecallResponse? Item)> RespondSupplierRecallAsync(int id, SupplierRecallRespondReq req)
    {
        var item = await db.SupplierRecallResponses.FirstOrDefaultAsync(r => r.Id == id);
        if (item == null) return (false, "Không tìm thấy phiếu phản hồi thu hồi NCC.", null);

        item.QuarantinedQty = Math.Max(0, req.QuarantinedQty);
        if (!string.IsNullOrWhiteSpace(req.CorrectiveAction)) item.CorrectiveAction = req.CorrectiveAction.Trim();
        if (!string.IsNullOrWhiteSpace(req.EvidenceDoc)) item.EvidenceDoc = req.EvidenceDoc.Trim();
        item.Status = string.IsNullOrWhiteSpace(req.Status) ? "CONTAINED" : req.Status.Trim().ToUpperInvariant();
        item.RespondedBy = string.IsNullOrWhiteSpace(req.RespondedBy) ? "supplier" : req.RespondedBy.Trim();
        item.RespondedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (true, $"Đã ghi nhận phản hồi thu hồi {item.ResponseNo} ({item.Status}).", item);
    }

    public async Task<TableExportRequest> BuildSupplierExportRequestAsync()
    {
        var sups = await db.MstSuppliers.AsNoTracking().OrderBy(s => s.SupCode).ToListAsync();
        var lotCounts = await db.SupplierLotSubmissions.AsNoTracking()
            .GroupBy(l => l.SupCode).ToDictionaryAsync(g => g.Key, g => g.Count());
        var asnCounts = await db.SupplierAsnShipments.AsNoTracking()
            .GroupBy(a => a.SupCode).ToDictionaryAsync(g => g.Key, g => g.Count());

        var rows = sups.Select(s => new List<object?>
        {
            s.SupCode,
            s.SupName,
            s.SupType,
            s.TaxCode ?? "—",
            s.CertIso ?? "—",
            s.OnboardingStatus,
            lotCounts.GetValueOrDefault(s.SupCode),
            asnCounts.GetValueOrDefault(s.SupCode),
            s.ContactName ?? "—",
            s.ContactPhone ?? "—"
        }).ToList();

        return new TableExportRequest(
            "Báo cáo Cổng Nhà Cung Cấp (bizSupplier.web)",
            $"Tổng số NCC: {sups.Count} | Đã duyệt: {sups.Count(x => x.OnboardingStatus == "APPROVED")} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            $"MiniTrace-SupplierPortal-{DateTime.Now:yyyyMMdd}",
            ["Mã NCC", "Tên Nhà cung cấp", "Nhóm", "MST", "Chứng chỉ", "Trạng thái", "Số lô khai báo", "Số ASN", "Liên hệ", "Điện thoại"],
            rows,
            [14, 30, 11, 14, 15, 13, 12, 10, 18, 13]);
    }

    // ── P0 Module 2: ApprInvBal.Console (Phê duyệt & Chốt Tồn kho Định kỳ) ─

    public Task<List<InvBalanceApprovalPeriod>> ListApprovalPeriodsAsync()
        => db.InvBalanceApprovalPeriods.AsNoTracking().OrderByDescending(p => p.PeriodCode).ToListAsync();

    public async Task<PagedResult<InvBalanceApprovalLine>> ListApprovalLinesAsync(
        string? periodCode, string? invCode, bool onlyVariance, string? q, int page, int pageSize)
    {
        (page, pageSize) = ClampPaging(page, pageSize);
        var period = DefaultPeriodCode(periodCode);
        var query = db.InvBalanceApprovalLines.AsNoTracking().Where(l => l.PeriodCode == period);

        if (!string.IsNullOrWhiteSpace(invCode) && !string.Equals(invCode, "ALL", StringComparison.OrdinalIgnoreCase))
            query = query.Where(l => l.InvCode == invCode.Trim());
        if (onlyVariance)
            query = query.Where(l => l.VarianceStatus != "MATCH");
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(l => EF.Functions.Like(l.PartCode, $"%{term}%") || EF.Functions.Like(l.PartName, $"%{term}%"));
        }

        var total = await query.CountAsync();
        var items = await query.AsNoTracking().OrderBy(l => l.InvCode).ThenBy(l => l.PartCode)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var header = await db.InvBalanceApprovalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PeriodCode == period);
        return new PagedResult<InvBalanceApprovalLine>(items, total, page, pageSize, header);
    }

    public async Task<List<InvBalanceApprovalLog>> ListApprovalLogsAsync(string? periodCode)
    {
        var query = db.InvBalanceApprovalLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(periodCode))
            query = query.Where(l => l.PeriodCode == periodCode.Trim());
        return await query.OrderByDescending(l => l.Id).Take(100).ToListAsync();
    }

    public async Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> RunReconciliationAsync(InvBalPeriodActionReq req)
    {
        var periodCode = DefaultPeriodCode(req.PeriodCode);
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "appr-engine" : req.Actor.Trim();

        var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == periodCode);
        if (period != null && period.Status == "LOCKED")
            return (false, $"Kỳ tồn kho {periodCode} đã KHÓA CỨNG (LOCKED), không thể tính lại.", period);

        var invFilter = !string.IsNullOrWhiteSpace(req.InvCode) && !string.Equals(req.InvCode, "ALL", StringComparison.OrdinalIgnoreCase)
            ? req.InvCode.Trim()
            : null;

        var balQ = db.InvBalances.AsNoTracking().AsQueryable();
        if (invFilter != null) balQ = balQ.Where(b => b.InvCode == invFilter);
        var balRows = await balQ.ToListAsync();

        var serCounts = await db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.FlagSales != "1" && s.FlagNG != "1" && s.FlagRecall != "1")
            .GroupBy(s => new { s.InvCode, s.PartCode })
            .Select(g => new { g.Key.InvCode, g.Key.PartCode, Cnt = g.Count() })
            .ToListAsync();

        var monthBegin = await db.InvBalanceMonthDtls.AsNoTracking()
            .Where(m => m.InvBalMonth == periodCode)
            .ToDictionaryAsync(m => $"{m.InvCode}|{m.PartCode}", m => m, StringComparer.OrdinalIgnoreCase);

        var txList = await db.InvTransactions.AsNoTracking().ToListAsync();
        var txByKey = txList.GroupBy(t => $"{t.InvCode}|{t.PartCode}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var parts = await db.MstParts.AsNoTracking().ToDictionaryAsync(p => p.PartCode, p => p.PartName, StringComparer.OrdinalIgnoreCase);

        // Xóa các dòng đối soát cũ của kỳ để tái tạo sạch
        var oldLines = await db.InvBalanceApprovalLines.Where(l => l.PeriodCode == periodCode && (invFilter == null || l.InvCode == invFilter)).ToListAsync();
        if (oldLines.Count > 0) db.InvBalanceApprovalLines.RemoveRange(oldLines);

        var newLines = new List<InvBalanceApprovalLine>();
        foreach (var b in balRows)
        {
            var key = $"{b.InvCode}|{b.PartCode}";
            var sc = serCounts.FirstOrDefault(x => x.InvCode == b.InvCode && x.PartCode == b.PartCode)?.Cnt ?? 0;
            var txs = txByKey.GetValueOrDefault(key);
            var inQty = txs?.Where(t => t.QtyChTotalOK > 0).Sum(t => t.QtyChTotalOK)
                ?? (monthBegin.TryGetValue(key, out var mb1) ? mb1.QtyIn : 0);
            var outQty = txs?.Where(t => t.QtyChTotalOK < 0).Sum(t => Math.Abs(t.QtyChTotalOK))
                ?? (monthBegin.TryGetValue(key, out var mb2) ? mb2.QtyOut : 0);
            var beginQty = monthBegin.TryGetValue(key, out var mb0) ? mb0.QtyInvBegin : b.QtyTotalOK - inQty + outQty;

            var diff = sc - b.QtyTotalOK;
            var status = Math.Abs(diff) < 0.001 ? "MATCH" : diff > 0 ? "SURPLUS" : "SHORTAGE";
            newLines.Add(new InvBalanceApprovalLine
            {
                PeriodCode = periodCode,
                InvCode = b.InvCode,
                PartCode = b.PartCode,
                PartName = parts.GetValueOrDefault(b.PartCode) ?? b.PartCode,
                BeginQty = Math.Round(beginQty, 2),
                InQty = Math.Round(inQty, 2),
                OutQty = Math.Round(outQty, 2),
                SystemEndQty = Math.Round(b.QtyTotalOK, 2),
                ScannedSerialQty = sc,
                VarianceQty = Math.Round(diff, 2),
                VarianceStatus = status,
                AdjustmentNote = status == "MATCH" ? "Khớp 100% giữa sổ kho & tem Serial" : $"Chênh lệch {diff:+#;-#;0} tem so với sổ kho",
                Resolved = status == "MATCH"
            });
        }

        if (newLines.Count > 0) db.InvBalanceApprovalLines.AddRange(newLines);

        var now = DateTime.UtcNow;
        if (period == null)
        {
            period = new InvBalanceApprovalPeriod { PeriodCode = periodCode, InvCode = invFilter ?? "ALL" };
            db.InvBalanceApprovalPeriods.Add(period);
        }
        period.Status = "RECONCILED";
        period.SystemTotalQty = newLines.Sum(l => l.SystemEndQty);
        period.ScannedTotalQty = newLines.Sum(l => l.ScannedSerialQty);
        period.VarianceQty = newLines.Sum(l => l.VarianceQty);
        period.MatchedLines = newLines.Count(l => l.VarianceStatus == "MATCH");
        period.VarianceLines = newLines.Count(l => l.VarianceStatus != "MATCH");
        period.LastRunAtUtc = now;
        period.Note = string.IsNullOrWhiteSpace(req.Note) ? "Đối soát hoàn tất từ ApprInvBal Engine" : req.Note.Trim();

        db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
        {
            PeriodCode = periodCode,
            ActionType = "RECONCILE",
            Actor = actor,
            Summary = $"Chạy đối soát kỳ {periodCode}: {newLines.Count} SKU ({period.VarianceLines} dòng chênh lệch)",
            DetailText = $"Sổ kho: {period.SystemTotalQty} · Quét Serial thực tế: {period.ScannedTotalQty} · Chênh lệch: {period.VarianceQty}",
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync();
        return (true, $"Đã chạy đối soát kỳ {periodCode}: {newLines.Count} dòng ({period.VarianceLines} dòng chênh lệch).", period);
    }

    public async Task<(bool Ok, string Message, InvBalanceApprovalLine? Line)> ResolveApprovalLineAsync(int id, InvBalResolveLineReq req)
    {
        var line = await db.InvBalanceApprovalLines.FirstOrDefaultAsync(l => l.Id == id);
        if (line == null) return (false, "Không tìm thấy dòng đối soát.", null);

        var period = await db.InvBalanceApprovalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodCode == line.PeriodCode);
        if (period?.Status == "LOCKED")
            return (false, $"Kỳ {line.PeriodCode} đã khóa cứng, không thể điều chỉnh dòng.", null);

        var before = new { line.InvCode, line.PartCode, line.Resolved, line.AdjustmentNote };
        line.Resolved = req.Resolved;
        if (!string.IsNullOrWhiteSpace(req.AdjustmentNote))
            line.AdjustmentNote = req.AdjustmentNote.Trim();

        await db.SaveChangesAsync();
        if (auditSvc != null)
        {
            await auditSvc.RecordAuditAsync(new AuditRecordReq(
                "InvBalanceApprovalLine",
                $"{line.PeriodCode}|{line.InvCode}|{line.PartCode}",
                $"Dòng đối soát {line.PartCode} · {line.InvCode}",
                "UPDATE",
                "maker",
                "Maker",
                $"Cập nhật giải trình dòng {line.InvCode}/{line.PartCode} (kỳ {line.PeriodCode})",
                line.AdjustmentNote,
                before,
                new { line.InvCode, line.PartCode, line.Resolved, line.AdjustmentNote }));
        }
        return (true, $"Đã cập nhật giải trình dòng {line.InvCode}/{line.PartCode}.", line);
    }

    public async Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> ApprovePeriodAsync(InvBalPeriodActionReq req)
    {
        var periodCode = DefaultPeriodCode(req.PeriodCode);
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();

        var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == periodCode);
        if (period == null) return (false, $"Chưa có dữ liệu đối soát cho kỳ {periodCode}. Vui lòng chạy Đối soát trước.", null);
        if (period.Status == "LOCKED") return (false, $"Kỳ {periodCode} đã KHÓA CỨNG (LOCKED).", period);

        if (period.Status == "APPROVED") return (true, $"Kỳ {periodCode} đã được {period.ApprovedBy} duyệt từ trước.", period); // bấm hai lần không ghi đè người duyệt

        var before = new { period.PeriodCode, period.Status, period.ApprovedBy, period.Note };
        var now = DateTime.UtcNow;
        period.Status = "APPROVED";
        period.ApprovedBy = actor;
        period.ApprovedAtUtc = now;
        if (!string.IsNullOrWhiteSpace(req.Note)) period.Note = req.Note.Trim();

        // Đồng bộ kết quả chốt tồn xuống Inv_InventoryBalanceMonthDtl (theo hành vi ApprInvBal.Console gốc)
        var lines = await db.InvBalanceApprovalLines.AsNoTracking().Where(l => l.PeriodCode == periodCode).ToListAsync();
        foreach (var l in lines)
        {
            var m = await db.InvBalanceMonthDtls.FirstOrDefaultAsync(x => x.InvBalMonth == periodCode && x.InvCode == l.InvCode && x.PartCode == l.PartCode);
            if (m == null)
            {
                db.InvBalanceMonthDtls.Add(new InvInventoryBalanceMonthDtl
                {
                    InvBalMonth = periodCode,
                    InvCode = l.InvCode,
                    PartCode = l.PartCode,
                    QtyInvBegin = l.BeginQty,
                    QtyIn = l.InQty,
                    QtyOut = l.OutQty,
                    QtyInvEnd = l.SystemEndQty,
                    LUBy = actor,
                    LUDTime = NowStr(),
                    Remark = $"Chốt bởi ApprInvBal ({actor})"
                });
            }
            else
            {
                m.QtyInvBegin = l.BeginQty;
                m.QtyIn = l.InQty;
                m.QtyOut = l.OutQty;
                m.QtyInvEnd = l.SystemEndQty;
                m.LUBy = actor;
                m.LUDTime = NowStr();
            }
        }

        db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
        {
            PeriodCode = periodCode,
            ActionType = "APPROVE",
            Actor = actor,
            Summary = $"Phê duyệt chốt kỳ {periodCode} bởi {actor} ({lines.Count} SKU)",
            DetailText = period.Note,
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync();
        if (auditSvc != null)
        {
            await auditSvc.RecordAuditAsync(new AuditRecordReq(
                "InvBalanceApprovalPeriod",
                period.PeriodCode,
                $"Kỳ đối soát tồn kho {period.PeriodCode}",
                "APPROVE",
                actor,
                "Checker",
                $"Phê duyệt chốt kỳ {periodCode} bởi {actor} ({lines.Count} SKU)",
                period.Note,
                before,
                new { period.PeriodCode, period.Status, period.ApprovedBy, period.Note }));
        }
        return (true, $"Đã phê duyệt chốt kỳ {periodCode} và đồng bộ {lines.Count} dòng InvBalanceMonthDtl.", period);
    }

    public async Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> LockPeriodAsync(InvBalPeriodActionReq req)
    {
        var periodCode = DefaultPeriodCode(req.PeriodCode);
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();
        var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == periodCode);
        if (period == null) return (false, $"Không tìm thấy kỳ {periodCode}.", null);
        if (period.Status != "APPROVED" && period.Status != "LOCKED")
            return (false, "Chỉ có thể khóa kỳ sau khi đã Phê duyệt (APPROVED).", period);

        var before = new { period.PeriodCode, period.Status, period.LockedBy };
        var now = DateTime.UtcNow;
        period.Status = "LOCKED";
        period.LockedBy = actor;
        period.LockedAtUtc = now;

        db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
        {
            PeriodCode = periodCode,
            ActionType = "LOCK",
            Actor = actor,
            Summary = $"Khóa sổ cứng kỳ {periodCode} bởi {actor}",
            DetailText = "Ngăn chỉnh sửa hoặc tính lại số liệu kỳ đã khóa",
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync();
        if (auditSvc != null)
        {
            await auditSvc.RecordAuditAsync(new AuditRecordReq(
                "InvBalanceApprovalPeriod",
                period.PeriodCode,
                $"Kỳ đối soát tồn kho {period.PeriodCode}",
                "LOCK",
                actor,
                "CFO",
                $"Khóa sổ cứng kỳ {periodCode} bởi {actor}",
                "Khóa sổ cuối kỳ",
                before,
                new { period.PeriodCode, period.Status, period.LockedBy }));
        }
        return (true, $"Đã khóa cứng kỳ tồn kho {periodCode}.", period);
    }

    public async Task<(bool Ok, string Message, InvBalanceApprovalPeriod? Period)> ReopenPeriodAsync(InvBalPeriodActionReq req)
    {
        var periodCode = DefaultPeriodCode(req.PeriodCode);
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();
        var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == periodCode);
        if (period == null) return (false, $"Không tìm thấy kỳ {periodCode}.", null);
        if (period.Status == "LOCKED")
            return (false, $"Kỳ {periodCode} đã KHÓA CỨNG (LOCKED), không cho phép mở lại.", period);

        var before = new { period.PeriodCode, period.Status, period.Note };
        period.Status = "RECONCILED";
        db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
        {
            PeriodCode = periodCode,
            ActionType = "REOPEN",
            Actor = actor,
            Summary = $"Mở lại kỳ {periodCode} để đối soát bổ sung",
            DetailText = req.Note ?? "Yêu cầu kiểm kê lại",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        if (auditSvc != null)
        {
            await auditSvc.RecordAuditAsync(new AuditRecordReq(
                "InvBalanceApprovalPeriod",
                period.PeriodCode,
                $"Kỳ đối soát tồn kho {period.PeriodCode}",
                "REOPEN",
                actor,
                "Checker",
                $"Mở lại kỳ {periodCode} để đối soát bổ sung",
                req.Note,
                before,
                new { period.PeriodCode, period.Status, period.Note }));
        }
        return (true, $"Đã mở lại kỳ {periodCode} về trạng thái RECONCILED.", period);
    }

    public async Task<TableExportRequest> BuildApprovalExportRequestAsync(string? periodCode)
    {
        var period = DefaultPeriodCode(periodCode);
        var header = await db.InvBalanceApprovalPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.PeriodCode == period);
        var lines = await db.InvBalanceApprovalLines.AsNoTracking()
            .Where(l => l.PeriodCode == period)
            .OrderBy(l => l.InvCode).ThenBy(l => l.PartCode)
            .ToListAsync();

        var rows = lines.Select(l => new List<object?>
        {
            l.PeriodCode,
            l.InvCode,
            l.PartCode,
            l.PartName,
            l.BeginQty,
            l.InQty,
            l.OutQty,
            l.SystemEndQty,
            l.ScannedSerialQty,
            l.VarianceQty,
            l.VarianceStatus,
            l.Resolved ? "Đã xử lý" : "Cần kiểm tra",
            l.AdjustmentNote ?? ""
        }).ToList();

        return new TableExportRequest(
            $"Biên bản Đối soát & Chốt Tồn kho Định kỳ ({period})",
            $"Trạng thái: {header?.Status ?? "CHƯA CHỐT"} | Sổ kho: {header?.SystemTotalQty ?? 0:N0} | Thực quét Serial: {header?.ScannedTotalQty ?? 0:N0} | Chênh lệch: {header?.VarianceQty ?? 0:+#;-#;0}",
            $"MiniTrace-ApprInvBal-{period}",
            ["Kỳ", "Kho", "Mã SP", "Tên sản phẩm", "Tồn đầu", "Nhập", "Xuất", "Tồn sổ", "Quét Serial", "Chênh lệch", "Đánh giá", "Xử lý", "Ghi chú"],
            rows,
            [11, 12, 13, 24, 9, 9, 9, 10, 11, 10, 11, 12, 24]);
    }

    public async Task<object> GetReportServerSummaryAsync()
    {
        var verifiedIds = await db.InvVerifiedIds.AsNoTracking().ToListAsync();
        var nntCount = await db.MstNnts.AsNoTracking().CountAsync();
        var mapCount = await db.MapIdInBoxes.AsNoTracking().CountAsync(x => x.FlagActive == "1");
        var quePending = await db.QueSyncItems.AsNoTracking().CountAsync(x => x.Status == "PENDING" || x.Status == "FAILED");
        var queDone = await db.QueSyncItems.AsNoTracking().CountAsync(x => x.Status == "DONE");
        var eltsCount = await db.EltsSyncLogs.AsNoTracking().CountAsync();
        var lastElts = await db.EltsSyncLogs.AsNoTracking().OrderByDescending(x => x.SyncedAtUtc).FirstOrDefaultAsync();
        var bal = await ReportBalanceSerialAsync(null, null);
        var invs = await ReportInvoicesAsync(1, 5);
        return new
        {
            generatedAtUtc = DateTime.UtcNow,
            verifiedIds = new
            {
                total = verifiedIds.Count,
                sold = verifiedIds.Count(x => x.FlagSales == "1"),
                boxed = verifiedIds.Count(x => x.FlagBox == "1"),
                recalled = verifiedIds.Count(x => x.FlagRecall == "1"),
                blocked = verifiedIds.Count(x => x.FlagBlock == "1")
            },
            nntCount,
            mappedBoxSerials = mapCount,
            invoicesTotal = invs.TotalCount,
            eltsSync = new { totalRuns = eltsCount, lastSyncedAtUtc = lastElts?.SyncedAtUtc, lastStatus = lastElts?.Status ?? "IDLE" },
            queSync = new { pending = quePending, done = queDone },
            balanceSummary = bal
        };
    }

    public async Task<object> GetPendingApprovalsAsync()
    {
        var periods = await db.InvBalanceApprovalPeriods.AsNoTracking()
            .Where(p => p.Status != "LOCKED")
            .OrderByDescending(p => p.PeriodCode)
            .ToListAsync();
        var pendingLines = await db.InvBalanceApprovalLines.AsNoTracking()
            .Where(l => !l.Resolved || l.VarianceStatus != "MATCH")
            .OrderByDescending(l => l.Id)
            .Take(100)
            .ToListAsync();
        return new
        {
            pendingPeriodCount = periods.Count(p => p.Status != "APPROVED"),
            pendingLineCount = pendingLines.Count(l => !l.Resolved),
            periods,
            items = pendingLines
        };
    }

    public async Task<(bool Ok, string Message, object? Data)> ApproveApprovalItemByIdAsync(int id, string? scope, string actor, string? note)
    {
        var who = string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim();
        if (!string.Equals(scope, "line", StringComparison.OrdinalIgnoreCase))
        {
            var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.Id == id);
            if (period != null)
            {
                var (ok, msg, updated) = await ApprovePeriodAsync(new InvBalPeriodActionReq(period.PeriodCode, period.InvCode, who, note ?? "Phê duyệt qua /api/v1/appr-inv-bal"));
                return (ok, msg, updated);
            }
        }

        var line = await db.InvBalanceApprovalLines.FirstOrDefaultAsync(l => l.Id == id);
        if (line == null) return (false, $"Không tìm thấy kỳ hoặc dòng đối soát #{id}.", null);

        var (lok, lmsg, ldata) = await ResolveApprovalLineAsync(id, new InvBalResolveLineReq(true, string.IsNullOrWhiteSpace(note) ? $"Đã duyệt đối soát bởi {who}" : note));
        return (lok, lmsg, ldata);
    }

    public async Task<(bool Ok, string Message, object? Data)> RejectApprovalItemByIdAsync(int id, string? scope, string actor, string? reason)
    {
        var who = string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim();
        var noteText = string.IsNullOrWhiteSpace(reason) ? "Từ chối — yêu cầu kiểm kê đối soát lại" : reason.Trim();
        if (!string.Equals(scope, "line", StringComparison.OrdinalIgnoreCase))
        {
            var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.Id == id);
            if (period != null)
            {
                if (period.Status == "LOCKED")
                    return (false, $"Kỳ {period.PeriodCode} đã khóa cứng (LOCKED), không thể từ chối.", period);
                period.Status = "REJECTED";
                period.Note = noteText;
                db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
                {
                    PeriodCode = period.PeriodCode,
                    ActionType = "REJECT",
                    Actor = who,
                    Summary = $"Từ chối phê duyệt kỳ {period.PeriodCode} bởi {who}",
                    DetailText = noteText,
                    CreatedAtUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
                return (true, $"Đã từ chối phê duyệt kỳ {period.PeriodCode}.", period);
            }
        }

        var line = await db.InvBalanceApprovalLines.FirstOrDefaultAsync(l => l.Id == id);
        if (line == null) return (false, $"Không tìm thấy kỳ hoặc dòng đối soát #{id}.", null);

        var (lok, lmsg, ldata) = await ResolveApprovalLineAsync(id, new InvBalResolveLineReq(false, $"[REJECTED by {who}] {noteText}"));
        return (lok, lok ? $"Đã từ chối dòng đối soát {line.InvCode}/{line.PartCode}." : lmsg, ldata);
    }
}
