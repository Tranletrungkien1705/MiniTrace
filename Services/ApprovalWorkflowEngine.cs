using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public record ApprovalMatrixRuleSaveReq(
    string? RuleCode,
    string? RuleName,
    string? DocType,
    string? InvCode,
    double MinThreshold,
    double? MaxThreshold,
    int? DefaultSlaHours,
    int Priority,
    bool AutoApproveBelowMin,
    bool IsActive,
    string? Description,
    List<ApprovalStepDef>? Steps,
    string? ApproverCode = null,
    string? ApproverRole = null,
    string? EscalateToCode = null);

public record ApprovalSubmitReq(
    string? DocType,
    string? DocRefId,
    string? DocTitle,
    string? InvCode,
    double AmountOrVariance,
    string? SubmittedBy,
    string? Note);

public record ApprovalDecideReq(
    string Decision, // Approve | Reject | Return | Delegate
    string? Actor,
    string? Comment,
    string? TargetApprover = null);

public record ApprovalEscalateReq(string? Actor, DateTime? AsOfUtc = null);

public interface IApprovalWorkflowEngine
{
    Task<List<object>> ListRulesAsync(string? docType, bool? activeOnly, CancellationToken ct = default);
    Task<(bool Ok, string Message, object? Rule)> CreateRuleAsync(ApprovalMatrixRuleSaveReq req, string actor, CancellationToken ct = default);
    Task<(bool Ok, string Message, object? Rule)> UpdateRuleAsync(int id, ApprovalMatrixRuleSaveReq req, string actor, CancellationToken ct = default);
    Task<(bool Ok, string Message)> DeleteRuleAsync(int id, string actor, CancellationToken ct = default);

    Task<(bool Ok, string Message, object? Instance)> SubmitForApprovalAsync(ApprovalSubmitReq req, string actor, CancellationToken ct = default);
    Task<(bool Ok, string Message, object? Instance)> DecideAsync(int instanceId, ApprovalDecideReq req, string actor, CancellationToken ct = default);
    Task<(bool Ok, string Message, object? Instance)> DelegateApprovalAsync(int instanceId, string actor, string? targetApprover, string? note, CancellationToken ct = default);
    Task<object> EscalateOverdueAsync(string actor, DateTime? asOfUtc = null, CancellationToken ct = default);
    Task<object> GetInboxAsync(string? scope, string? actor, string? docType, int page, int pageSize, CancellationToken ct = default);
    Task<object?> GetInstanceDetailAsync(int instanceId, CancellationToken ct = default);
    Task<TableExportRequest> BuildApprovalMatrixExportRequestAsync(CancellationToken ct = default);
}

public class ApprovalWorkflowEngine(
    AppDbContext db,
    IAuditTrailService auditSvc,
    ILogger<ApprovalWorkflowEngine> logger) : IApprovalWorkflowEngine
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static List<ApprovalStepDef> NormalizeSteps(ApprovalMatrixRuleSaveReq req)
    {
        var steps = req.Steps is { Count: > 0 }
            ? req.Steps.Select((s, idx) => new ApprovalStepDef
            {
                Level = idx + 1,
                StepName = string.IsNullOrWhiteSpace(s.StepName) ? $"Cấp duyệt {idx + 1}" : s.StepName.Trim(),
                ApproverRole = string.IsNullOrWhiteSpace(s.ApproverRole) ? "CHECKER" : s.ApproverRole.Trim().ToUpperInvariant(),
                ApproverCode = string.IsNullOrWhiteSpace(s.ApproverCode) ? "checker01" : s.ApproverCode.Trim(),
                BackupApproverCode = string.IsNullOrWhiteSpace(s.BackupApproverCode) ? null : s.BackupApproverCode.Trim(),
                SlaHours = s.SlaHours is < 1 or > 720 ? 24 : s.SlaHours,
                EscalateToCode = string.IsNullOrWhiteSpace(s.EscalateToCode) ? "cfo" : s.EscalateToCode.Trim()
            }).ToList()
            : [
                new ApprovalStepDef
                {
                    Level = 1,
                    StepName = "Kiểm tra & Phê duyệt",
                    ApproverRole = string.IsNullOrWhiteSpace(req.ApproverRole) ? "CHECKER" : req.ApproverRole.Trim().ToUpperInvariant(),
                    ApproverCode = string.IsNullOrWhiteSpace(req.ApproverCode) ? "checker01" : req.ApproverCode.Trim(),
                    SlaHours = req.DefaultSlaHours is > 0 and <= 720 ? req.DefaultSlaHours.Value : 24,
                    EscalateToCode = string.IsNullOrWhiteSpace(req.EscalateToCode) ? "cfo" : req.EscalateToCode.Trim()
                }
            ];
        return steps;
    }

    private List<ApprovalStepDef> DeserializeStepDefs(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ApprovalStepDef>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, JsonOpts) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Không đọc được StepsJson của ApprovalMatrixRule.");
            return [];
        }
    }

    private List<ApprovalStepState> DeserializeStepStates(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ApprovalStepState>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, JsonOpts) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Không đọc được StepsStateJson của ApprovalInstance.");
            return [];
        }
    }

    private object ToRuleDto(ApprovalMatrixRule r)
    {
        var steps = DeserializeStepDefs(r.StepsJson);
        return new
        {
            r.Id,
            r.RuleCode,
            r.RuleName,
            r.DocType,
            r.InvCode,
            r.MinThreshold,
            r.MaxThreshold,
            r.StepCount,
            r.DefaultSlaHours,
            r.Priority,
            r.AutoApproveBelowMin,
            r.IsActive,
            r.Description,
            r.CreatedAtUtc,
            r.UpdatedAtUtc,
            r.UpdatedBy,
            steps
        };
    }

    private object ToInstanceDto(ApprovalInstance inst, List<ApprovalDecisionLog> logs, DateTime now)
    {
        var steps = DeserializeStepStates(inst.StepsStateJson);
        var active = inst.Status is "PENDING" or "IN_PROGRESS" or "ESCALATED" or "RETURNED";
        var isOverdue = active && inst.DueAtUtc <= now;
        var remainingMinutes = (int)Math.Round((inst.DueAtUtc - now).TotalMinutes);

        return new
        {
            inst.Id,
            inst.InstanceCode,
            inst.DocType,
            inst.DocRefId,
            inst.DocTitle,
            inst.InvCode,
            inst.AmountOrVariance,
            inst.RuleCode,
            inst.RuleName,
            inst.TotalSteps,
            inst.CurrentStep,
            inst.CurrentStepName,
            inst.CurrentApprover,
            inst.CurrentApproverRole,
            inst.DelegatedFrom,
            inst.DelegatedTo,
            inst.DelegationNote,
            inst.Status,
            inst.SubmittedBy,
            inst.SubmittedAtUtc,
            inst.DueAtUtc,
            inst.EscalatedCount,
            inst.LastEscalatedAtUtc,
            inst.CompletedAtUtc,
            inst.CompletedBy,
            isOverdue,
            slaRemainingMinutes = remainingMinutes,
            steps,
            decisionLogs = logs
        };
    }

    public async Task<List<object>> ListRulesAsync(string? docType, bool? activeOnly, CancellationToken ct = default)
    {
        var q = db.ApprovalMatrixRules.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(docType) && !string.Equals(docType, "ALL", StringComparison.OrdinalIgnoreCase))
            q = q.Where(r => r.DocType == docType.Trim().ToUpperInvariant() || r.DocType == "ALL");
        if (activeOnly == true)
            q = q.Where(r => r.IsActive);

        var items = await q.OrderBy(r => r.Priority).ThenBy(r => r.MinThreshold).ToListAsync(ct);
        return items.Select(ToRuleDto).ToList();
    }

    public async Task<(bool Ok, string Message, object? Rule)> CreateRuleAsync(ApprovalMatrixRuleSaveReq req, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.RuleName))
            return (false, "Cần nhập tên quy tắc ma trận phê duyệt (RuleName).", null);

        var who = string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim();
        var code = string.IsNullOrWhiteSpace(req.RuleCode)
            ? $"MAT-{DateTime.UtcNow:yyMMddHHmmss}"
            : req.RuleCode.Trim().ToUpperInvariant();

        if (await db.ApprovalMatrixRules.AnyAsync(r => r.RuleCode == code, ct))
            return (false, $"Mã quy tắc {code} đã tồn tại.", null);

        if (req.MaxThreshold.HasValue && req.MaxThreshold.Value < req.MinThreshold)
            return (false, "Ngưỡng tối đa không được nhỏ hơn ngưỡng tối thiểu.", null);

        var steps = NormalizeSteps(req);
        var now = DateTime.UtcNow;
        var rule = new ApprovalMatrixRule
        {
            RuleCode = code,
            RuleName = req.RuleName.Trim(),
            DocType = string.IsNullOrWhiteSpace(req.DocType) ? "INV_BAL_PERIOD" : req.DocType.Trim().ToUpperInvariant(),
            InvCode = string.IsNullOrWhiteSpace(req.InvCode) ? "ALL" : req.InvCode.Trim().ToUpperInvariant(),
            MinThreshold = req.MinThreshold,
            MaxThreshold = req.MaxThreshold,
            StepCount = steps.Count,
            DefaultSlaHours = steps.Sum(s => s.SlaHours),
            StepsJson = JsonSerializer.Serialize(steps, JsonOpts),
            Description = req.Description?.Trim(),
            Priority = req.Priority <= 0 ? 10 : req.Priority,
            AutoApproveBelowMin = req.AutoApproveBelowMin,
            IsActive = req.IsActive,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            UpdatedBy = who
        };

        db.ApprovalMatrixRules.Add(rule);
        await db.SaveChangesAsync(ct);

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalMatrixRule",
            rule.RuleCode,
            rule.RuleName,
            "CREATE",
            who,
            "Admin",
            $"Tạo quy tắc ma trận phê duyệt {rule.RuleCode} ({rule.StepCount} cấp)",
            rule.Description,
            new { },
            new { rule.RuleCode, rule.RuleName, rule.DocType, rule.InvCode, rule.MinThreshold, rule.MaxThreshold, rule.StepCount, rule.DefaultSlaHours, rule.IsActive }), ct);

        return (true, $"Đã tạo quy tắc ma trận {rule.RuleCode} ({rule.StepCount} cấp duyệt).", ToRuleDto(rule));
    }

    public async Task<(bool Ok, string Message, object? Rule)> UpdateRuleAsync(int id, ApprovalMatrixRuleSaveReq req, string actor, CancellationToken ct = default)
    {
        var rule = await db.ApprovalMatrixRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule == null) return (false, $"Không tìm thấy quy tắc ma trận #{id}.", null);

        if (req.MaxThreshold.HasValue && req.MaxThreshold.Value < req.MinThreshold)
            return (false, "Ngưỡng tối đa không được nhỏ hơn ngưỡng tối thiểu.", null);

        var who = string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim();
        var before = new
        {
            rule.RuleCode,
            rule.RuleName,
            rule.DocType,
            rule.InvCode,
            rule.MinThreshold,
            rule.MaxThreshold,
            rule.StepCount,
            rule.DefaultSlaHours,
            rule.Priority,
            rule.IsActive,
            rule.Description
        };

        var steps = NormalizeSteps(req);
        if (!string.IsNullOrWhiteSpace(req.RuleName)) rule.RuleName = req.RuleName.Trim();
        if (!string.IsNullOrWhiteSpace(req.DocType)) rule.DocType = req.DocType.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(req.InvCode)) rule.InvCode = req.InvCode.Trim().ToUpperInvariant();
        rule.MinThreshold = req.MinThreshold;
        rule.MaxThreshold = req.MaxThreshold;
        rule.StepCount = steps.Count;
        rule.DefaultSlaHours = steps.Sum(s => s.SlaHours);
        rule.StepsJson = JsonSerializer.Serialize(steps, JsonOpts);
        rule.Priority = req.Priority <= 0 ? rule.Priority : req.Priority;
        rule.AutoApproveBelowMin = req.AutoApproveBelowMin;
        rule.IsActive = req.IsActive;
        rule.Description = req.Description?.Trim();
        rule.UpdatedAtUtc = DateTime.UtcNow;
        rule.UpdatedBy = who;

        await db.SaveChangesAsync(ct);

        var after = new
        {
            rule.RuleCode,
            rule.RuleName,
            rule.DocType,
            rule.InvCode,
            rule.MinThreshold,
            rule.MaxThreshold,
            rule.StepCount,
            rule.DefaultSlaHours,
            rule.Priority,
            rule.IsActive,
            rule.Description
        };

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalMatrixRule",
            rule.RuleCode,
            rule.RuleName,
            "UPDATE",
            who,
            "Admin",
            $"Cập nhật quy tắc ma trận {rule.RuleCode} ({rule.StepCount} cấp)",
            req.Description,
            before,
            after), ct);

        return (true, $"Đã cập nhật quy tắc ma trận {rule.RuleCode}.", ToRuleDto(rule));
    }

    public async Task<(bool Ok, string Message)> DeleteRuleAsync(int id, string actor, CancellationToken ct = default)
    {
        var rule = await db.ApprovalMatrixRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule == null) return (false, $"Không tìm thấy quy tắc ma trận #{id}.");

        var who = string.IsNullOrWhiteSpace(actor) ? "admin" : actor.Trim();
        var before = new { rule.RuleCode, rule.RuleName, rule.DocType, rule.MinThreshold, rule.MaxThreshold, rule.StepCount, rule.IsActive };

        db.ApprovalMatrixRules.Remove(rule);
        await db.SaveChangesAsync(ct);

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalMatrixRule",
            before.RuleCode,
            before.RuleName,
            "DELETE",
            who,
            "Admin",
            $"Xóa quy tắc ma trận phê duyệt {before.RuleCode}",
            "Xóa theo yêu cầu quản trị ma trận phê duyệt",
            before,
            new { }), ct);

        return (true, $"Đã xóa quy tắc ma trận {before.RuleCode}.");
    }

    private async Task<ApprovalMatrixRule?> MatchRuleAsync(string docType, string invCode, double amountOrVariance, CancellationToken ct)
    {
        var absVal = Math.Abs(amountOrVariance);
        var rules = await db.ApprovalMatrixRules.AsNoTracking()
            .Where(r => r.IsActive && (r.DocType == docType || r.DocType == "ALL") && (r.InvCode == invCode || r.InvCode == "ALL"))
            .ToListAsync(ct);

        var matched = rules
            .Where(r => absVal >= r.MinThreshold && (!r.MaxThreshold.HasValue || absVal <= r.MaxThreshold.Value))
            .OrderByDescending(r => r.DocType == docType ? 1 : 0)
            .ThenByDescending(r => r.InvCode == invCode ? 1 : 0)
            .ThenBy(r => r.Priority)
            .ThenBy(r => r.MinThreshold)
            .FirstOrDefault();

        if (matched != null) return matched;

        return rules
            .OrderByDescending(r => r.DocType == docType ? 1 : 0)
            .ThenByDescending(r => r.InvCode == invCode ? 1 : 0)
            .ThenBy(r => r.Priority)
            .FirstOrDefault();
    }

    public async Task<(bool Ok, string Message, object? Instance)> SubmitForApprovalAsync(ApprovalSubmitReq req, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DocRefId))
            return (false, "Cần nhập mã chứng từ / kỳ đối soát (DocRefId).", null);

        var who = string.IsNullOrWhiteSpace(req.SubmittedBy)
            ? (string.IsNullOrWhiteSpace(actor) ? "maker01" : actor.Trim())
            : req.SubmittedBy.Trim();
        var docType = string.IsNullOrWhiteSpace(req.DocType) ? "INV_BAL_PERIOD" : req.DocType.Trim().ToUpperInvariant();
        var invCode = string.IsNullOrWhiteSpace(req.InvCode) ? "ALL" : req.InvCode.Trim().ToUpperInvariant();
        var docRefId = req.DocRefId.Trim();

        var rule = await MatchRuleAsync(docType, invCode, req.AmountOrVariance, ct);
        var stepDefs = rule != null
            ? DeserializeStepDefs(rule.StepsJson)
            : [];
        if (stepDefs.Count == 0)
        {
            stepDefs.Add(new ApprovalStepDef
            {
                Level = 1,
                StepName = "Checker Phê duyệt mặc định",
                ApproverRole = "CHECKER",
                ApproverCode = "checker01",
                SlaHours = 24,
                EscalateToCode = "chief-acc"
            });
        }

        var now = DateTime.UtcNow;
        var autoApprove = rule != null && rule.AutoApproveBelowMin && Math.Abs(req.AmountOrVariance) < rule.MinThreshold;
        var stepStates = stepDefs.Select((s, idx) => new ApprovalStepState
        {
            Level = idx + 1,
            StepName = s.StepName,
            ApproverRole = s.ApproverRole,
            ApproverCode = s.ApproverCode,
            SlaHours = s.SlaHours,
            Status = autoApprove ? "APPROVED" : (idx == 0 ? "CURRENT" : "PENDING"),
            DueAtUtc = idx == 0 ? now.AddHours(s.SlaHours) : null,
            DecidedBy = autoApprove ? "auto-matrix" : null,
            DecidedAtUtc = autoApprove ? now : null,
            Comment = autoApprove ? "Tự động duyệt dưới ngưỡng tối thiểu" : null
        }).ToList();

        var first = stepDefs[0];
        var instCode = $"APR-{now:yyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
        var inst = new ApprovalInstance
        {
            InstanceCode = instCode,
            DocType = docType,
            DocRefId = docRefId,
            DocTitle = string.IsNullOrWhiteSpace(req.DocTitle) ? $"Trình duyệt {docType} · {docRefId}" : req.DocTitle.Trim(),
            InvCode = invCode,
            AmountOrVariance = req.AmountOrVariance,
            RuleCode = rule?.RuleCode ?? "DEFAULT-1STEP",
            RuleName = rule?.RuleName ?? "Quy trình phê duyệt mặc định 1 cấp",
            TotalSteps = stepDefs.Count,
            CurrentStep = autoApprove ? stepDefs.Count : 1,
            CurrentStepName = first.StepName,
            CurrentApprover = first.ApproverCode,
            CurrentApproverRole = first.ApproverRole,
            Status = autoApprove ? "APPROVED" : "PENDING",
            SubmittedBy = who,
            SubmittedAtUtc = now,
            DueAtUtc = now.AddHours(first.SlaHours),
            CompletedAtUtc = autoApprove ? now : null,
            CompletedBy = autoApprove ? "auto-matrix" : null,
            StepsStateJson = JsonSerializer.Serialize(stepStates, JsonOpts),
            MetadataJson = JsonSerializer.Serialize(new { req.Note, req.InvCode, req.AmountOrVariance }, JsonOpts)
        };

        db.ApprovalInstances.Add(inst);
        await db.SaveChangesAsync(ct);

        var submitLog = new ApprovalDecisionLog
        {
            InstanceId = inst.Id,
            InstanceCode = inst.InstanceCode,
            StepOrder = 1,
            StepName = "Khởi tạo trình duyệt",
            Decision = autoApprove ? "APPROVE" : "SUBMIT",
            Actor = who,
            TargetActor = first.ApproverCode,
            Comment = string.IsNullOrWhiteSpace(req.Note) ? $"Áp dụng quy tắc {inst.RuleCode} ({inst.TotalSteps} cấp)" : req.Note.Trim(),
            CreatedAtUtc = now
        };
        db.ApprovalDecisionLogs.Add(submitLog);

        if (docType == "INV_BAL_PERIOD")
        {
            db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
            {
                PeriodCode = docRefId,
                ActionType = "SUBMIT",
                Actor = who,
                Summary = $"Trình duyệt ma trận {inst.InstanceCode} ({inst.RuleCode}, {inst.TotalSteps} cấp)",
                DetailText = submitLog.Comment,
                CreatedAtUtc = now
            });
        }

        await db.SaveChangesAsync(ct);

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalInstance",
            inst.InstanceCode,
            inst.DocTitle,
            "SUBMIT",
            who,
            "Maker",
            $"Khởi tạo hồ sơ trình duyệt {inst.InstanceCode} theo quy tắc {inst.RuleCode}",
            req.Note,
            new { },
            new { inst.InstanceCode, inst.DocType, inst.DocRefId, inst.RuleCode, inst.TotalSteps, inst.CurrentStep, inst.CurrentApprover, inst.Status }), ct);

        return (true, $"Đã trình duyệt {inst.InstanceCode} ({inst.TotalSteps} cấp · người duyệt bước 1: {inst.CurrentApprover}).", ToInstanceDto(inst, [submitLog], now));
    }

    public async Task<(bool Ok, string Message, object? Instance)> DecideAsync(int instanceId, ApprovalDecideReq req, string actor, CancellationToken ct = default)
    {
        var decision = (req.Decision ?? "").Trim().ToUpperInvariant();
        if (decision is not ("APPROVE" or "REJECT" or "RETURN" or "DELEGATE"))
            return (false, "Hành động quyết định phải là Approve, Reject, Return hoặc Delegate.", null);

        var who = string.IsNullOrWhiteSpace(req.Actor)
            ? (string.IsNullOrWhiteSpace(actor) ? "checker01" : actor.Trim())
            : req.Actor.Trim();

        if (decision == "DELEGATE")
            return await DelegateApprovalAsync(instanceId, who, req.TargetApprover, req.Comment, ct);

        var inst = await db.ApprovalInstances.FirstOrDefaultAsync(x => x.Id == instanceId, ct);
        if (inst == null) return (false, $"Không tìm thấy hồ sơ trình duyệt #{instanceId}.", null);
        if (inst.Status is "APPROVED" or "REJECTED")
            return (false, $"Hồ sơ {inst.InstanceCode} đã kết thúc ở trạng thái {inst.Status}.", null);

        var now = DateTime.UtcNow;
        var steps = DeserializeStepStates(inst.StepsStateJson);
        if (steps.Count == 0)
        {
            steps.Add(new ApprovalStepState
            {
                Level = 1,
                StepName = inst.CurrentStepName,
                ApproverRole = inst.CurrentApproverRole,
                ApproverCode = inst.CurrentApprover,
                Status = "CURRENT"
            });
        }

        var before = new
        {
            inst.CurrentStep,
            inst.CurrentApprover,
            inst.Status,
            inst.DelegatedFrom,
            inst.DelegatedTo
        };

        var idx = Math.Clamp(inst.CurrentStep - 1, 0, steps.Count - 1);
        var currentStepState = steps[idx];
        var note = req.Comment?.Trim();
        string? targetNextActor = null;

        if (decision == "APPROVE")
        {
            currentStepState.Status = "APPROVED";
            currentStepState.DecidedBy = who;
            currentStepState.DecidedAtUtc = now;
            currentStepState.Comment = string.IsNullOrWhiteSpace(note) ? $"Đã duyệt bởi {who}" : note;

            if (inst.CurrentStep < steps.Count)
            {
                inst.CurrentStep += 1;
                var next = steps[inst.CurrentStep - 1];
                next.Status = "CURRENT";
                next.DueAtUtc = now.AddHours(next.SlaHours > 0 ? next.SlaHours : 24);

                inst.CurrentStepName = next.StepName;
                inst.CurrentApprover = next.ApproverCode;
                inst.CurrentApproverRole = next.ApproverRole;
                inst.DelegatedFrom = null;
                inst.DelegatedTo = null;
                inst.DelegationNote = null;
                inst.Status = "IN_PROGRESS";
                inst.DueAtUtc = next.DueAtUtc.Value;
                targetNextActor = next.ApproverCode;
            }
            else
            {
                inst.Status = "APPROVED";
                inst.CompletedAtUtc = now;
                inst.CompletedBy = who;
                inst.DelegatedFrom = null;
                inst.DelegatedTo = null;
            }
        }
        else if (decision == "REJECT")
        {
            currentStepState.Status = "REJECTED";
            currentStepState.DecidedBy = who;
            currentStepState.DecidedAtUtc = now;
            currentStepState.Comment = string.IsNullOrWhiteSpace(note) ? $"Từ chối bởi {who}" : note;

            inst.Status = "REJECTED";
            inst.CompletedAtUtc = now;
            inst.CompletedBy = who;
        }
        else if (decision == "RETURN")
        {
            currentStepState.Status = "RETURNED";
            currentStepState.DecidedBy = who;
            currentStepState.DecidedAtUtc = now;
            currentStepState.Comment = string.IsNullOrWhiteSpace(note) ? $"Trả lại bước trước bởi {who}" : note;

            if (inst.CurrentStep > 1)
            {
                inst.CurrentStep -= 1;
                var prev = steps[inst.CurrentStep - 1];
                prev.Status = "CURRENT";
                prev.DueAtUtc = now.AddHours(prev.SlaHours > 0 ? prev.SlaHours : 24);
                inst.CurrentStepName = prev.StepName;
                inst.CurrentApprover = prev.ApproverCode;
                inst.CurrentApproverRole = prev.ApproverRole;
                inst.DueAtUtc = prev.DueAtUtc.Value;
                targetNextActor = prev.ApproverCode;
            }
            else
            {
                inst.DueAtUtc = now.AddHours(currentStepState.SlaHours > 0 ? currentStepState.SlaHours : 24);
                targetNextActor = inst.SubmittedBy;
            }
            inst.DelegatedFrom = null;
            inst.DelegatedTo = null;
            inst.Status = "RETURNED";
        }

        inst.StepsStateJson = JsonSerializer.Serialize(steps, JsonOpts);

        var log = new ApprovalDecisionLog
        {
            InstanceId = inst.Id,
            InstanceCode = inst.InstanceCode,
            StepOrder = currentStepState.Level,
            StepName = currentStepState.StepName,
            Decision = decision,
            Actor = who,
            TargetActor = targetNextActor,
            Comment = currentStepState.Comment,
            CreatedAtUtc = now
        };
        db.ApprovalDecisionLogs.Add(log);

        // Đồng bộ trạng thái sang Inv_BalanceApprovalPeriod nếu là chứng từ chốt kỳ
        if (inst.DocType == "INV_BAL_PERIOD" && (inst.Status == "APPROVED" || inst.Status == "REJECTED"))
        {
            var period = await db.InvBalanceApprovalPeriods.FirstOrDefaultAsync(p => p.PeriodCode == inst.DocRefId, ct);
            if (period != null && period.Status != "LOCKED")
            {
                period.Status = inst.Status;
                if (inst.Status == "APPROVED")
                {
                    period.ApprovedBy = who;
                    period.ApprovedAtUtc = now;
                }
                period.Note = currentStepState.Comment ?? period.Note;
                db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
                {
                    PeriodCode = period.PeriodCode,
                    ActionType = inst.Status == "APPROVED" ? "APPROVE" : "REJECT",
                    Actor = who,
                    Summary = $"Đồng bộ từ hồ sơ ma trận {inst.InstanceCode} ({inst.Status})",
                    DetailText = currentStepState.Comment,
                    CreatedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(ct);

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalInstance",
            inst.InstanceCode,
            inst.DocTitle,
            decision,
            who,
            currentStepState.ApproverRole,
            $"Thực hiện {decision} tại bước {currentStepState.Level}/{inst.TotalSteps} hồ sơ {inst.InstanceCode}",
            note,
            before,
            new { inst.CurrentStep, inst.CurrentApprover, inst.Status, inst.DelegatedFrom, inst.DelegatedTo }), ct);

        var allLogs = await db.ApprovalDecisionLogs.AsNoTracking()
            .Where(l => l.InstanceId == inst.Id).OrderByDescending(l => l.Id).ToListAsync(ct);

        return (true, $"Đã {decision} hồ sơ {inst.InstanceCode} (trạng thái: {inst.Status}).", ToInstanceDto(inst, allLogs, now));
    }

    public async Task<(bool Ok, string Message, object? Instance)> DelegateApprovalAsync(
        int instanceId,
        string actor,
        string? targetApprover,
        string? note,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(targetApprover))
            return (false, "Cần chọn người nhận ủy quyền (TargetApprover).", null);

        var inst = await db.ApprovalInstances.FirstOrDefaultAsync(x => x.Id == instanceId, ct);
        if (inst == null) return (false, $"Không tìm thấy hồ sơ trình duyệt #{instanceId}.", null);
        if (inst.Status is "APPROVED" or "REJECTED")
            return (false, $"Hồ sơ {inst.InstanceCode} đã kết thúc ({inst.Status}), không thể ủy quyền.", null);

        var target = targetApprover.Trim();
        var who = string.IsNullOrWhiteSpace(actor) ? inst.CurrentApprover : actor.Trim();
        if (string.Equals(target, inst.CurrentApprover, StringComparison.OrdinalIgnoreCase))
            return (false, $"Người nhận ủy quyền ({target}) trùng với người duyệt hiện tại.", null);

        var now = DateTime.UtcNow;
        var before = new
        {
            inst.CurrentStep,
            inst.CurrentApprover,
            inst.DelegatedFrom,
            inst.DelegatedTo,
            inst.DelegationNote
        };

        var steps = DeserializeStepStates(inst.StepsStateJson);
        var idx = Math.Clamp(inst.CurrentStep - 1, 0, Math.Max(0, steps.Count - 1));
        if (steps.Count > 0)
        {
            steps[idx].DelegatedTo = target;
            steps[idx].Comment = string.IsNullOrWhiteSpace(note) ? $"Ủy quyền từ {inst.CurrentApprover} sang {target}" : note.Trim();
        }

        inst.DelegatedFrom = inst.CurrentApprover;
        inst.DelegatedTo = target;
        inst.CurrentApprover = target;
        inst.DelegationNote = string.IsNullOrWhiteSpace(note) ? $"Ủy quyền bởi {who}" : note.Trim();
        inst.StepsStateJson = JsonSerializer.Serialize(steps, JsonOpts);

        var log = new ApprovalDecisionLog
        {
            InstanceId = inst.Id,
            InstanceCode = inst.InstanceCode,
            StepOrder = inst.CurrentStep,
            StepName = inst.CurrentStepName,
            Decision = "DELEGATE",
            Actor = who,
            TargetActor = target,
            Comment = inst.DelegationNote,
            CreatedAtUtc = now
        };
        db.ApprovalDecisionLogs.Add(log);
        await db.SaveChangesAsync(ct);

        await auditSvc.RecordAuditAsync(new AuditRecordReq(
            "ApprovalInstance",
            inst.InstanceCode,
            inst.DocTitle,
            "DELEGATE",
            who,
            inst.CurrentApproverRole,
            $"Ủy quyền bước {inst.CurrentStep} hồ sơ {inst.InstanceCode} từ {before.CurrentApprover} sang {target}",
            inst.DelegationNote,
            before,
            new { inst.CurrentStep, inst.CurrentApprover, inst.DelegatedFrom, inst.DelegatedTo, inst.DelegationNote }), ct);

        var allLogs = await db.ApprovalDecisionLogs.AsNoTracking()
            .Where(l => l.InstanceId == inst.Id).OrderByDescending(l => l.Id).ToListAsync(ct);

        return (true, $"Đã ủy quyền hồ sơ {inst.InstanceCode} cho {target}.", ToInstanceDto(inst, allLogs, now));
    }

    public async Task<object> EscalateOverdueAsync(string actor, DateTime? asOfUtc = null, CancellationToken ct = default)
    {
        var now = asOfUtc ?? DateTime.UtcNow;
        var who = string.IsNullOrWhiteSpace(actor) ? "sla-escalator" : actor.Trim();

        var overdueList = await db.ApprovalInstances
            .Where(x => (x.Status == "PENDING" || x.Status == "IN_PROGRESS" || x.Status == "ESCALATED") && x.DueAtUtc <= now)
            .ToListAsync(ct);

        var rulesByCode = await db.ApprovalMatrixRules.AsNoTracking()
            .ToDictionaryAsync(r => r.RuleCode, r => r, StringComparer.OrdinalIgnoreCase, ct);

        var escalatedItems = new List<object>();
        foreach (var inst in overdueList)
        {
            var before = new { inst.CurrentApprover, inst.Status, inst.EscalatedCount, inst.DueAtUtc };
            var steps = DeserializeStepStates(inst.StepsStateJson);
            var idx = Math.Clamp(inst.CurrentStep - 1, 0, Math.Max(0, steps.Count - 1));

            string? escalateTo = null;
            var slaHours = 12;
            if (rulesByCode.TryGetValue(inst.RuleCode, out var rule))
            {
                var defs = DeserializeStepDefs(rule.StepsJson);
                var def = defs.FirstOrDefault(d => d.Level == inst.CurrentStep);
                if (def != null)
                {
                    escalateTo = def.EscalateToCode;
                    slaHours = def.SlaHours > 0 ? def.SlaHours : 12;
                }
            }
            if (string.IsNullOrWhiteSpace(escalateTo) || string.Equals(escalateTo, inst.CurrentApprover, StringComparison.OrdinalIgnoreCase))
                escalateTo = string.Equals(inst.CurrentApprover, "cfo", StringComparison.OrdinalIgnoreCase) ? "ceo" : "cfo";

            if (steps.Count > 0)
            {
                steps[idx].Status = "ESCALATED";
                steps[idx].EscalatedTo = escalateTo;
                steps[idx].DueAtUtc = now.AddHours(slaHours);
                steps[idx].Comment = $"Quá hạn SLA, tự động leo thang từ {inst.CurrentApprover} lên {escalateTo}";
            }

            var prevApprover = inst.CurrentApprover;
            inst.CurrentApprover = escalateTo;
            inst.Status = "ESCALATED";
            inst.EscalatedCount += 1;
            inst.LastEscalatedAtUtc = now;
            inst.DueAtUtc = now.AddHours(slaHours);
            inst.StepsStateJson = JsonSerializer.Serialize(steps, JsonOpts);

            db.ApprovalDecisionLogs.Add(new ApprovalDecisionLog
            {
                InstanceId = inst.Id,
                InstanceCode = inst.InstanceCode,
                StepOrder = inst.CurrentStep,
                StepName = inst.CurrentStepName,
                Decision = "ESCALATE",
                Actor = who,
                TargetActor = escalateTo,
                Comment = $"Quá hạn SLA — leo thang từ {prevApprover} lên {escalateTo} (lần #{inst.EscalatedCount})",
                CreatedAtUtc = now
            });

            await db.SaveChangesAsync(ct);

            await auditSvc.RecordAuditAsync(new AuditRecordReq(
                "ApprovalInstance",
                inst.InstanceCode,
                inst.DocTitle,
                "ESCALATE",
                who,
                "System",
                $"Leo thang SLA hồ sơ {inst.InstanceCode} từ {prevApprover} lên {escalateTo}",
                "Quá hạn SLA bước duyệt",
                before,
                new { inst.CurrentApprover, inst.Status, inst.EscalatedCount, inst.DueAtUtc }), ct);

            escalatedItems.Add(new
            {
                inst.Id,
                inst.InstanceCode,
                inst.DocTitle,
                fromApprover = prevApprover,
                toApprover = escalateTo,
                inst.EscalatedCount,
                newDueAtUtc = inst.DueAtUtc
            });
        }

        return new
        {
            ok = true,
            escalatedCount = escalatedItems.Count,
            message = escalatedItems.Count > 0
                ? $"Đã leo thang {escalatedItems.Count} hồ sơ quá hạn SLA."
                : "Không có hồ sơ nào quá hạn SLA cần leo thang.",
            items = escalatedItems
        };
    }

    public async Task<object> GetInboxAsync(string? scope, string? actor, string? docType, int page, int pageSize, CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 15 : pageSize;

        var now = DateTime.UtcNow;
        var normScope = string.IsNullOrWhiteSpace(scope) ? "all" : scope.Trim().ToLowerInvariant();
        var me = string.IsNullOrWhiteSpace(actor) ? null : actor.Trim();

        var allInstances = await db.ApprovalInstances.AsNoTracking()
            .OrderByDescending(x => x.SubmittedAtUtc).ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(docType) && !string.Equals(docType, "ALL", StringComparison.OrdinalIgnoreCase))
            allInstances = allInstances.Where(x => string.Equals(x.DocType, docType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        static bool IsActive(ApprovalInstance x) => x.Status is "PENDING" or "IN_PROGRESS" or "ESCALATED" or "RETURNED";

        var pendingMeCount = allInstances.Count(x => IsActive(x) && (me == null || string.Equals(x.CurrentApprover, me, StringComparison.OrdinalIgnoreCase) || string.Equals(x.DelegatedTo, me, StringComparison.OrdinalIgnoreCase)));
        var delegatedCount = allInstances.Count(x => !string.IsNullOrWhiteSpace(x.DelegatedTo));
        var overdueCount = allInstances.Count(x => IsActive(x) && x.DueAtUtc <= now);
        var allActiveCount = allInstances.Count(IsActive);
        var approvedCount = allInstances.Count(x => x.Status == "APPROVED");
        var rejectedCount = allInstances.Count(x => x.Status == "REJECTED");

        var filtered = normScope switch
        {
            "pending_me" => allInstances.Where(x => IsActive(x) && (me == null || string.Equals(x.CurrentApprover, me, StringComparison.OrdinalIgnoreCase) || string.Equals(x.DelegatedTo, me, StringComparison.OrdinalIgnoreCase))).ToList(),
            "delegated" => allInstances.Where(x => !string.IsNullOrWhiteSpace(x.DelegatedTo)).ToList(),
            "overdue" => allInstances.Where(x => IsActive(x) && x.DueAtUtc <= now).ToList(),
            _ => allInstances
        };

        var totalCount = filtered.Count;
        var pageItems = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var ids = pageItems.Select(x => x.Id).ToList();

        var logsByInst = await db.ApprovalDecisionLogs.AsNoTracking()
            .Where(l => ids.Contains(l.InstanceId))
            .OrderByDescending(l => l.Id)
            .ToListAsync(ct);
        var logLookup = logsByInst.GroupBy(l => l.InstanceId).ToDictionary(g => g.Key, g => g.ToList());

        var dtos = pageItems.Select(inst => ToInstanceDto(inst, logLookup.GetValueOrDefault(inst.Id) ?? [], now)).ToList();

        return new
        {
            scope = normScope,
            actor = me,
            items = dtos,
            totalCount,
            page,
            pageSize,
            summary = new
            {
                pendingMeCount,
                delegatedCount,
                overdueCount,
                allActiveCount,
                approvedCount,
                rejectedCount,
                totalCount = allInstances.Count
            }
        };
    }

    public async Task<object?> GetInstanceDetailAsync(int instanceId, CancellationToken ct = default)
    {
        var inst = await db.ApprovalInstances.AsNoTracking().FirstOrDefaultAsync(x => x.Id == instanceId, ct);
        if (inst == null) return null;
        var logs = await db.ApprovalDecisionLogs.AsNoTracking()
            .Where(l => l.InstanceId == inst.Id)
            .OrderByDescending(l => l.Id)
            .ToListAsync(ct);
        return ToInstanceDto(inst, logs, DateTime.UtcNow);
    }

    public async Task<TableExportRequest> BuildApprovalMatrixExportRequestAsync(CancellationToken ct = default)
    {
        var rules = await db.ApprovalMatrixRules.AsNoTracking().OrderBy(r => r.Priority).ToListAsync(ct);
        var rows = rules.Select(r =>
        {
            var steps = DeserializeStepDefs(r.StepsJson);
            var chain = string.Join(" → ", steps.Select(s => $"{s.Level}.{s.ApproverCode}({s.SlaHours}h)"));
            return new List<object?>
            {
                r.RuleCode,
                r.RuleName,
                r.DocType,
                r.InvCode,
                r.MinThreshold,
                r.MaxThreshold?.ToString() ?? "∞",
                r.StepCount,
                r.DefaultSlaHours,
                chain,
                r.IsActive ? "Hoạt động" : "Tạm ngưng"
            };
        }).ToList();

        return new TableExportRequest(
            "Ma trận Quy tắc Phê duyệt N-cấp (Approval Matrix)",
            $"Tổng số quy tắc: {rules.Count} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            $"MiniTrace-ApprovalMatrix-{DateTime.Now:yyyyMMdd}",
            ["Mã quy tắc", "Tên quy tắc", "Loại chứng từ", "Kho", "Ngưỡng min", "Ngưỡng max", "Số cấp", "Tổng SLA (h)", "Chuỗi phê duyệt", "Trạng thái"],
            rows,
            [15, 28, 16, 10, 11, 11, 8, 11, 32, 12]);
    }
}
