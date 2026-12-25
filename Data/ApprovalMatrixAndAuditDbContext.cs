using Microsoft.EntityFrameworkCore;
using MiniTrace.Models;

namespace MiniTrace.Data;

/// <summary>
/// Phần mở rộng <see cref="AppDbContext"/> cho Ma trận Phê duyệt N-cấp và Nhật ký Kiểm toán cấp trường.
/// </summary>
public partial class AppDbContext
{
    public DbSet<ApprovalMatrixRule> ApprovalMatrixRules => Set<ApprovalMatrixRule>();
    public DbSet<ApprovalInstance> ApprovalInstances => Set<ApprovalInstance>();
    public DbSet<ApprovalDecisionLog> ApprovalDecisionLogs => Set<ApprovalDecisionLog>();
    public DbSet<EntityAuditLog> EntityAuditLogs => Set<EntityAuditLog>();
}

public static class ApprovalMatrixAndAuditModelBuilder
{
    public static void Configure(ModelBuilder b, AppDbContext db)
    {
        b.Entity<ApprovalMatrixRule>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.RuleCode }).IsUnique();
            e.HasIndex(x => new { x.OrgId, x.DocType, x.IsActive });
            e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId);
        });
        b.Entity<ApprovalInstance>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.InstanceCode }).IsUnique();
            e.HasIndex(x => new { x.OrgId, x.Status, x.DueAtUtc });
            e.HasIndex(x => new { x.OrgId, x.DocType, x.DocRefId });
            e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId);
        });
        b.Entity<ApprovalDecisionLog>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.InstanceId, x.CreatedAtUtc });
            e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId);
        });
        b.Entity<EntityAuditLog>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.EntityType, x.EntityKey });
            e.HasIndex(x => new { x.OrgId, x.CreatedAtUtc });
            e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId);
        });
    }
}
