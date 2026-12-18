using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public record AuditRecordReq(
    string EntityType,
    string EntityKey,
    string? EntityLabel,
    string Action,
    string Actor,
    string? ActorRole,
    string Summary,
    string? Reason,
    object? BeforeObj,
    object? AfterObj,
    string? ClientIp = null,
    IDictionary<string, string>? FieldLabels = null);

public interface IAuditTrailService
{
    Task<EntityAuditLog> RecordAuditAsync(AuditRecordReq req, CancellationToken ct = default);
    Task<PagedResult<EntityAuditLog>> ListAuditTrailAsync(
        string? entityType,
        string? entityKey,
        string? action,
        string? actor,
        string? q,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<object?> GetAuditDiffAsync(int entryId, CancellationToken ct = default);
    Task<object?> RestorePreviewAsync(int entryId, string? targetMode = "before", CancellationToken ct = default);
    Task<TableExportRequest> BuildAuditExportRequestAsync(string? entityType, string? action, string? q, CancellationToken ct = default);
    List<FieldChange> ComputeFieldChanges(string beforeJson, string afterJson, IDictionary<string, string>? labels = null);
}

public class AuditTrailService(AppDbContext db, ILogger<AuditTrailService> logger) : IAuditTrailService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<string, string> DefaultFieldLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["periodCode"] = "Kỳ đối soát",
        ["invCode"] = "Kho",
        ["partCode"] = "Mã sản phẩm",
        ["partName"] = "Tên sản phẩm",
        ["status"] = "Trạng thái",
        ["systemEndQty"] = "Tồn sổ sách",
        ["scannedSerialQty"] = "Serial quét thực tế",
        ["varianceQty"] = "Chênh lệch",
        ["varianceStatus"] = "Đánh giá chênh lệch",
        ["resolved"] = "Đã giải trình",
        ["adjustmentNote"] = "Ghi chú giải trình",
        ["approvedBy"] = "Người phê duyệt",
        ["lockedBy"] = "Người khóa sổ",
        ["note"] = "Ghi chú",
        ["ruleCode"] = "Mã quy tắc",
        ["ruleName"] = "Tên quy tắc",
        ["docType"] = "Loại chứng từ",
        ["minThreshold"] = "Ngưỡng tối thiểu",
        ["maxThreshold"] = "Ngưỡng tối đa",
        ["stepCount"] = "Số cấp duyệt",
        ["defaultSlaHours"] = "SLA mặc định (giờ)",
        ["isActive"] = "Kích hoạt",
        ["currentStep"] = "Cấp duyệt hiện tại",
        ["currentApprover"] = "Người duyệt hiện tại",
        ["delegatedFrom"] = "Người ủy quyền",
        ["delegatedTo"] = "Người nhận ủy quyền",
        ["delegationNote"] = "Lý do ủy quyền",
        ["escalatedCount"] = "Số lần leo thang",
        ["dueAtUtc"] = "Hạn SLA (UTC)",
        ["warrantyMonths"] = "Bảo hành (tháng)",
        ["qtyPerCan"] = "Quy cách đóng thùng",
        ["flagActive"] = "Đang hoạt động"
    };

    private static string ToJson(object? obj)
    {
        if (obj is null) return "{}";
        if (obj is string s)
        {
            var trimmed = s.Trim();
            return string.IsNullOrEmpty(trimmed) ? "{}" : trimmed;
        }
        return JsonSerializer.Serialize(obj, JsonOpts);
    }

    private static string? ElementToDisplay(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => string.IsNullOrEmpty(el.GetString()) ? null : el.GetString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => el.GetRawText(),
        _ => el.GetRawText()
    };

    public List<FieldChange> ComputeFieldChanges(string beforeJson, string afterJson, IDictionary<string, string>? labels = null)
    {
        var changes = new List<FieldChange>();
        try
        {
            using var bDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(beforeJson) ? "{}" : beforeJson);
            using var aDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(afterJson) ? "{}" : afterJson);

            var bMap = bDoc.RootElement.ValueKind == JsonValueKind.Object
                ? bDoc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal)
                : new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            var aMap = aDoc.RootElement.ValueKind == JsonValueKind.Object
                ? aDoc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal)
                : new Dictionary<string, JsonElement>(StringComparer.Ordinal);

            var allKeys = bMap.Keys.Union(aMap.Keys, StringComparer.Ordinal).ToList();
            foreach (var key in allKeys)
            {
                bMap.TryGetValue(key, out var bEl);
                aMap.TryGetValue(key, out var aEl);
                var oldVal = bMap.ContainsKey(key) ? ElementToDisplay(bEl) : null;
                var newVal = aMap.ContainsKey(key) ? ElementToDisplay(aEl) : null;

                var changeType = "UNCHANGED";
                if (!string.Equals(oldVal, newVal, StringComparison.Ordinal))
                {
                    if (oldVal == null && newVal != null) changeType = "ADDED";
                    else if (oldVal != null && newVal == null) changeType = "REMOVED";
                    else changeType = "MODIFIED";
                }

                var label = labels != null && labels.TryGetValue(key, out var custom)
                    ? custom
                    : (DefaultFieldLabels.TryGetValue(key, out var mapped) ? mapped : key);

                changes.Add(new FieldChange(key, label, oldVal, newVal, changeType));
            }
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Không phân tích được JSON diff trong AuditTrailService.");
            changes.Add(new FieldChange("raw", "Nội dung gốc", beforeJson, afterJson,
                string.Equals(beforeJson, afterJson, StringComparison.Ordinal) ? "UNCHANGED" : "MODIFIED"));
        }
        return changes;
    }

    public async Task<EntityAuditLog> RecordAuditAsync(AuditRecordReq req, CancellationToken ct = default)
    {
        var beforeJson = ToJson(req.BeforeObj);
        var afterJson = ToJson(req.AfterObj);
        var allChanges = ComputeFieldChanges(beforeJson, afterJson, req.FieldLabels);
        var changedOnly = allChanges.Where(c => c.ChangeType != "UNCHANGED").ToList();
        var now = DateTime.UtcNow;

        var entry = new EntityAuditLog
        {
            TraceId = $"AUD-{now:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}",
            EntityType = req.EntityType.Trim(),
            EntityKey = req.EntityKey.Trim(),
            EntityLabel = string.IsNullOrWhiteSpace(req.EntityLabel) ? req.EntityKey.Trim() : req.EntityLabel.Trim(),
            Action = string.IsNullOrWhiteSpace(req.Action) ? "UPDATE" : req.Action.Trim().ToUpperInvariant(),
            Actor = string.IsNullOrWhiteSpace(req.Actor) ? "system" : req.Actor.Trim(),
            ActorRole = string.IsNullOrWhiteSpace(req.ActorRole) ? "Operator" : req.ActorRole.Trim(),
            Summary = req.Summary.Trim(),
            Reason = req.Reason?.Trim(),
            BeforeJson = beforeJson,
            AfterJson = afterJson,
            ChangesJson = JsonSerializer.Serialize(changedOnly.Count > 0 ? changedOnly : allChanges, JsonOpts),
            ChangedFieldCount = changedOnly.Count,
            ClientIp = req.ClientIp,
            CreatedAtUtc = now
        };

        db.EntityAuditLogs.Add(entry);
        await db.SaveChangesAsync(ct);
        return entry;
    }

    public async Task<PagedResult<EntityAuditLog>> ListAuditTrailAsync(
        string? entityType,
        string? entityKey,
        string? action,
        string? actor,
        string? q,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 15 : pageSize;

        var query = db.EntityAuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType) && !string.Equals(entityType, "ALL", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => x.EntityType == entityType.Trim());
        if (!string.IsNullOrWhiteSpace(entityKey))
            query = query.Where(x => x.EntityKey == entityKey.Trim());
        if (!string.IsNullOrWhiteSpace(action) && !string.Equals(action, "ALL", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => x.Action == action.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(actor))
            query = query.Where(x => EF.Functions.Like(x.Actor, $"%{actor.Trim()}%"));
        if (fromUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc <= toUtc.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                EF.Functions.Like(x.EntityKey, $"%{term}%") ||
                EF.Functions.Like(x.EntityLabel, $"%{term}%") ||
                EF.Functions.Like(x.EntityType, $"%{term}%") ||
                EF.Functions.Like(x.Actor, $"%{term}%") ||
                EF.Functions.Like(x.Summary, $"%{term}%") ||
                (x.Reason != null && EF.Functions.Like(x.Reason, $"%{term}%")));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var allStats = await db.EntityAuditLogs.AsNoTracking()
            .Select(x => new { x.Action, x.EntityType, x.ChangedFieldCount })
            .ToListAsync(ct);

        var summary = new
        {
            total = allStats.Count,
            updates = allStats.Count(x => x.Action == "UPDATE"),
            approvals = allStats.Count(x => x.Action is "APPROVE" or "REJECT" or "DELEGATE" or "ESCALATE" or "LOCK"),
            totalChangedFields = allStats.Sum(x => x.ChangedFieldCount),
            entityTypes = allStats.Select(x => x.EntityType).Distinct().OrderBy(x => x).ToList(),
            actions = allStats.Select(x => x.Action).Distinct().OrderBy(x => x).ToList()
        };

        return new PagedResult<EntityAuditLog>(items, total, page, pageSize, summary);
    }

    public async Task<object?> GetAuditDiffAsync(int entryId, CancellationToken ct = default)
    {
        var entry = await db.EntityAuditLogs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == entryId, ct);
        if (entry == null) return null;

        var changes = ComputeFieldChanges(entry.BeforeJson, entry.AfterJson);
        var beforeObj = ParseJsonObjectOrEmpty(entry.BeforeJson);
        var afterObj = ParseJsonObjectOrEmpty(entry.AfterJson);

        var history = await db.EntityAuditLogs.AsNoTracking()
            .Where(x => x.EntityType == entry.EntityType && x.EntityKey == entry.EntityKey)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(ct);

        var diff = new AuditDiff(
            entry.Id,
            entry.EntityType,
            entry.EntityKey,
            entry.EntityLabel,
            entry.Action,
            entry.Actor,
            entry.ActorRole,
            entry.Summary,
            entry.Reason,
            entry.CreatedAtUtc,
            entry.BeforeJson,
            entry.AfterJson,
            changes);

        return new
        {
            entry,
            diff,
            before = beforeObj,
            after = afterObj,
            changes,
            history = history.Select(h => new
            {
                h.Id,
                actionLabel = h.Action,
                h.Action,
                h.Actor,
                h.ActorRole,
                timestamp = h.CreatedAtUtc,
                note = h.Reason ?? h.Summary,
                before = ParseJsonObjectOrEmpty(h.BeforeJson),
                after = ParseJsonObjectOrEmpty(h.AfterJson)
            })
        };
    }

    public async Task<object?> RestorePreviewAsync(int entryId, string? targetMode = "before", CancellationToken ct = default)
    {
        var entry = await db.EntityAuditLogs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == entryId, ct);
        if (entry == null) return null;

        var useBefore = !string.Equals(targetMode, "after", StringComparison.OrdinalIgnoreCase);
        var targetJson = useBefore ? entry.BeforeJson : entry.AfterJson;
        var currentJson = entry.AfterJson;
        var warnings = new List<string>();
        var canRestore = true;

        // Kiểm tra trạng thái thực tế trong DB để phát hiện khóa sổ hoặc xung đột
        if (string.Equals(entry.EntityType, "InvBalanceApprovalPeriod", StringComparison.OrdinalIgnoreCase))
        {
            var period = await db.InvBalanceApprovalPeriods.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PeriodCode == entry.EntityKey, ct);
            if (period != null)
            {
                currentJson = JsonSerializer.Serialize(new
                {
                    period.PeriodCode,
                    period.Status,
                    period.VarianceLines,
                    period.ApprovedBy,
                    period.Note
                }, JsonOpts);
                if (period.Status == "LOCKED")
                {
                    canRestore = false;
                    warnings.Add($"Kỳ tồn kho {period.PeriodCode} đã KHÓA CỨNG (LOCKED), không cho phép khôi phục trạng thái trước đó.");
                }
            }
        }
        else if (string.Equals(entry.EntityType, "ApprovalMatrixRule", StringComparison.OrdinalIgnoreCase))
        {
            var rule = await db.ApprovalMatrixRules.AsNoTracking()
                .FirstOrDefaultAsync(r => r.RuleCode == entry.EntityKey, ct);
            if (rule != null)
            {
                currentJson = JsonSerializer.Serialize(new
                {
                    rule.RuleCode,
                    rule.MinThreshold,
                    rule.MaxThreshold,
                    rule.DefaultSlaHours,
                    rule.IsActive
                }, JsonOpts);
            }
        }
        else if (string.Equals(entry.EntityType, "MstPart", StringComparison.OrdinalIgnoreCase))
        {
            var part = await db.MstParts.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PartCode == entry.EntityKey, ct);
            if (part == null)
                warnings.Add($"Sản phẩm {entry.EntityKey} hiện không còn trong Mst_Part; khôi phục sẽ tạo lại bản ghi.");
        }

        if (string.IsNullOrWhiteSpace(targetJson) || targetJson == "{}")
        {
            canRestore = false;
            warnings.Add("Bản ghi trước thay đổi (BeforeJson) rỗng — không có dữ liệu để hoàn tác.");
        }

        var revertChanges = ComputeFieldChanges(currentJson, targetJson);
        var changedCount = revertChanges.Count(c => c.ChangeType != "UNCHANGED");
        if (changedCount == 0 && canRestore)
            warnings.Add("Dữ liệu hiện tại đã trùng khớp với ảnh chụp mục tiêu, không có trường nào cần hoàn tác.");

        return new
        {
            dryRun = true,
            canRestore,
            targetMode = useBefore ? "before" : "after",
            entryId = entry.Id,
            traceId = entry.TraceId,
            entityType = entry.EntityType,
            entityKey = entry.EntityKey,
            entityLabel = entry.EntityLabel,
            originalAction = entry.Action,
            warnings,
            changedFieldCount = changedCount,
            revertChanges,
            currentSnapshot = ParseJsonObjectOrEmpty(currentJson),
            targetSnapshot = ParseJsonObjectOrEmpty(targetJson),
            message = canRestore
                ? $"Mô phỏng hoàn tác (Dry-run): {changedCount} trường sẽ được khôi phục về phiên bản {(useBefore ? "trước thay đổi" : "sau thay đổi")} (chưa ghi vào DB)."
                : "Không thể khôi phục do ràng buộc khóa dữ liệu hoặc thiếu ảnh chụp Before."
        };
    }

    public async Task<TableExportRequest> BuildAuditExportRequestAsync(string? entityType, string? action, string? q, CancellationToken ct = default)
    {
        var paged = await ListAuditTrailAsync(entityType, null, action, null, q, null, null, 1, 200, ct);
        var rows = paged.Items.Select(x => new List<object?>
        {
            x.Id,
            x.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"),
            x.EntityType,
            x.EntityKey,
            x.Action,
            x.Actor,
            x.ActorRole,
            x.ChangedFieldCount,
            x.Summary,
            x.Reason ?? ""
        }).ToList();

        return new TableExportRequest(
            "Nhật ký Kiểm toán Chi tiết Cấp trường (Audit Trail)",
            $"Tổng số bản ghi: {paged.TotalCount} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            $"MiniTrace-AuditTrail-{DateTime.Now:yyyyMMdd}",
            ["ID", "Thời gian (UTC)", "Đối tượng", "Mã khóa", "Hành động", "Người thực hiện", "Vai trò", "Số trường đổi", "Tóm tắt", "Lý do"],
            rows,
            [7, 18, 22, 18, 11, 14, 12, 11, 30, 24]);
    }

    private JsonElement ParseJsonObjectOrEmpty(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "JSON snapshot không hợp lệ khi parse Audit Trail.");
            using var empty = JsonDocument.Parse("{}");
            return empty.RootElement.Clone();
        }
    }
}
