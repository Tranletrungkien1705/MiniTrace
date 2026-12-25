using Microsoft.EntityFrameworkCore;
using MiniTrace.Models;

namespace MiniTrace.Data;

/// <summary>
/// Phần mở rộng <see cref="AppDbContext"/> cho 7 nhóm API InBrand + 2 phân hệ P0 (bizSupplier.web &amp; ApprInvBal.Console).
/// </summary>
public partial class AppDbContext
{
    public DbSet<InvInventoryVerifiedId> InvVerifiedIds => Set<InvInventoryVerifiedId>();
    public DbSet<EltsSyncLog> EltsSyncLogs => Set<EltsSyncLog>();
    public DbSet<QueSyncItem> QueSyncItems => Set<QueSyncItem>();
    public DbSet<MapIdInBox> MapIdInBoxes => Set<MapIdInBox>();
    public DbSet<MapIdInBoxHist> MapIdInBoxHists => Set<MapIdInBoxHist>();
    public DbSet<MstNnt> MstNnts => Set<MstNnt>();
    public DbSet<OsInosPackage> OsInosPackages => Set<OsInosPackage>();
    public DbSet<OsInosOrgLicense> OsInosOrgLicenses => Set<OsInosOrgLicense>();
    public DbSet<OsInosLicOrder> OsInosLicOrders => Set<OsInosLicOrder>();

    public DbSet<MstSupplier> MstSuppliers => Set<MstSupplier>();
    public DbSet<SupplierLotSubmission> SupplierLotSubmissions => Set<SupplierLotSubmission>();
    public DbSet<SupplierAsnShipment> SupplierAsnShipments => Set<SupplierAsnShipment>();
    public DbSet<SupplierRecallResponse> SupplierRecallResponses => Set<SupplierRecallResponse>();

    public DbSet<InvBalanceApprovalPeriod> InvBalanceApprovalPeriods => Set<InvBalanceApprovalPeriod>();
    public DbSet<InvBalanceApprovalLine> InvBalanceApprovalLines => Set<InvBalanceApprovalLine>();
    public DbSet<InvBalanceApprovalLog> InvBalanceApprovalLogs => Set<InvBalanceApprovalLog>();
}

public static class TraceClosingModelBuilder
{
    public static void Configure(ModelBuilder b, AppDbContext db)
    {
        b.Entity<InvInventoryVerifiedId>(e => { e.HasIndex(x => new { x.OrgId, x.IDNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<EltsSyncLog>(e => { e.HasIndex(x => new { x.OrgId, x.SyncBatchNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<QueSyncItem>(e => { e.HasIndex(x => new { x.OrgId, x.QueueNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<MapIdInBox>(e => { e.HasIndex(x => new { x.OrgId, x.BoxNo, x.IDNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<MapIdInBoxHist>(e => { e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<MstNnt>(e => { e.HasIndex(x => new { x.OrgId, x.MST }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<OsInosPackage>(e => { e.HasIndex(x => new { x.OrgId, x.PackageCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<OsInosOrgLicense>(e => { e.HasIndex(x => new { x.OrgId, x.LicenseKey }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<OsInosLicOrder>(e => { e.HasIndex(x => new { x.OrgId, x.OrderNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });

        b.Entity<MstSupplier>(e => { e.HasIndex(x => new { x.OrgId, x.SupCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<SupplierLotSubmission>(e => { e.HasIndex(x => new { x.OrgId, x.SubmissionNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<SupplierAsnShipment>(e => { e.HasIndex(x => new { x.OrgId, x.AsnNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<SupplierRecallResponse>(e => { e.HasIndex(x => new { x.OrgId, x.ResponseNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });

        b.Entity<InvBalanceApprovalPeriod>(e => { e.HasIndex(x => new { x.OrgId, x.PeriodCode, x.InvCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<InvBalanceApprovalLine>(e => { e.HasIndex(x => new { x.OrgId, x.PeriodCode, x.InvCode, x.PartCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
        b.Entity<InvBalanceApprovalLog>(e => { e.HasQueryFilter(x => x.OrgId == db.CurrentOrgId); });
    }
}
