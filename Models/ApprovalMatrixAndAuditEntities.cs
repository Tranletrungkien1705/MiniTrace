using System.ComponentModel.DataAnnotations.Schema;

namespace MiniTrace.Models;

// ═══════════════════════════════════════════════════════════════════════════
// ERP BIZ-DEPTH: Multi-step Approval Matrix & Unified Entity Audit Trail
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Cấu hình 1 cấp phê duyệt trong Ma trận Phê duyệt N-cấp.</summary>
public sealed class ApprovalStepDef
{
    public int Level { get; set; } = 1;
    public string StepName { get; set; } = "Kiểm tra & Duyệt";
    public string ApproverRole { get; set; } = "Checker";
    public string ApproverCode { get; set; } = "checker01";
    public string? BackupApproverCode { get; set; }
    public int SlaHours { get; set; } = 24;
    public string? EscalateToCode { get; set; }
}

/// <summary>Trạng thái thực thi tại runtime của từng cấp phê duyệt trong 1 hồ sơ.</summary>
public sealed class ApprovalStepState
{
    public int Level { get; set; } = 1;
    public string StepName { get; set; } = "";
    public string ApproverRole { get; set; } = "";
    public string ApproverCode { get; set; } = "";
    public string? DelegatedTo { get; set; }
    public string? EscalatedTo { get; set; }
    public int SlaHours { get; set; } = 24;
    public string Status { get; set; } = "PENDING"; // PENDING | CURRENT | APPROVED | REJECTED | RETURNED | ESCALATED | SKIPPED
    public DateTime? DueAtUtc { get; set; }
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? Comment { get; set; }
}

/// <summary>Quy tắc Ma trận Phê duyệt theo ngưỡng giá trị/chênh lệch và loại chứng từ.</summary>
[Table("Inv_ApprovalMatrixRule")]
public class ApprovalMatrixRule : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string RuleCode { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string DocType { get; set; } = "INV_BAL_PERIOD"; // INV_BAL_PERIOD | INV_BAL_LINE | INV_OUT_FG | RECALL_CAMPAIGN | ALL
    public string InvCode { get; set; } = "ALL";
    public double MinThreshold { get; set; }
    public double? MaxThreshold { get; set; }
    public int StepCount { get; set; } = 1;
    public int DefaultSlaHours { get; set; } = 24;
    public string StepsJson { get; set; } = "[]";
    public string? Description { get; set; }
    public int Priority { get; set; } = 10;
    public bool AutoApproveBelowMin { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string UpdatedBy { get; set; } = "admin";
}

/// <summary>Hồ sơ trình duyệt đang chạy theo chuỗi Ma trận Phê duyệt N-cấp.</summary>
[Table("Inv_ApprovalInstance")]
public class ApprovalInstance : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string InstanceCode { get; set; } = "";
    public string DocType { get; set; } = "INV_BAL_PERIOD";
    public string DocRefId { get; set; } = "";
    public string DocTitle { get; set; } = "";
    public string InvCode { get; set; } = "ALL";
    public double AmountOrVariance { get; set; }
    public string RuleCode { get; set; } = "";
    public string RuleName { get; set; } = "";
    public int TotalSteps { get; set; } = 1;
    public int CurrentStep { get; set; } = 1;
    public string CurrentStepName { get; set; } = "";
    public string CurrentApprover { get; set; } = "";
    public string CurrentApproverRole { get; set; } = "";
    public string? DelegatedFrom { get; set; }
    public string? DelegatedTo { get; set; }
    public string? DelegationNote { get; set; }
    public string Status { get; set; } = "PENDING"; // PENDING | IN_PROGRESS | APPROVED | REJECTED | RETURNED | ESCALATED
    public string SubmittedBy { get; set; } = "maker01";
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime DueAtUtc { get; set; } = DateTime.UtcNow.AddHours(24);
    public int EscalatedCount { get; set; }
    public DateTime? LastEscalatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? CompletedBy { get; set; }
    public string StepsStateJson { get; set; } = "[]";
    public string MetadataJson { get; set; } = "{}";
}

/// <summary>Nhật ký quyết định ở từng bước (Approve / Reject / Return / Delegate / Escalate / Submit).</summary>
[Table("Inv_ApprovalDecisionLog")]
public class ApprovalDecisionLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int InstanceId { get; set; }
    public string InstanceCode { get; set; } = "";
    public int StepOrder { get; set; } = 1;
    public string StepName { get; set; } = "";
    public string Decision { get; set; } = "SUBMIT"; // SUBMIT | APPROVE | REJECT | RETURN | DELEGATE | ESCALATE
    public string Actor { get; set; } = "admin";
    public string? TargetActor { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Chi tiết chênh lệch 1 trường dữ liệu (OldValue -> NewValue).</summary>
public sealed record FieldChange(
    string FieldName,
    string FieldLabel,
    string? OldValue,
    string? NewValue,
    string ChangeType);

/// <summary>Đối tượng Audit Diff đầy đủ của 1 bản ghi kiểm toán.</summary>
public sealed record AuditDiff(
    int EntryId,
    string EntityType,
    string EntityKey,
    string EntityLabel,
    string Action,
    string Actor,
    string ActorRole,
    string Summary,
    string? Reason,
    DateTime CreatedAtUtc,
    string BeforeJson,
    string AfterJson,
    List<FieldChange> Changes);

/// <summary>Nhật ký kiểm toán thống nhất cấp trường (Entity Audit Trail + Field-Level Diff).</summary>
[Table("Sys_EntityAuditLog")]
public class EntityAuditLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string TraceId { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string EntityKey { get; set; } = "";
    public string EntityLabel { get; set; } = "";
    public string Action { get; set; } = "UPDATE"; // CREATE | UPDATE | DELETE | APPROVE | REJECT | RETURN | DELEGATE | ESCALATE | LOCK | REOPEN
    public string Actor { get; set; } = "admin";
    public string ActorRole { get; set; } = "Admin";
    public string Summary { get; set; } = "";
    public string? Reason { get; set; }
    public string BeforeJson { get; set; } = "{}";
    public string AfterJson { get; set; } = "{}";
    public string ChangesJson { get; set; } = "[]";
    public int ChangedFieldCount { get; set; }
    public string? ClientIp { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
