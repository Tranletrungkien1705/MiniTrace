using Microsoft.EntityFrameworkCore;
using MiniTrace.Models;

namespace MiniTrace.Data;

public partial class AppDbContext : DbContext
{
    private readonly Guid _orgId;
    /// <summary>Tổ chức của yêu cầu hiện tại. Bộ lọc ở tệp khác phải đọc qua đây; truyền thẳng Guid thì EF giữ mãi giá trị của lần dựng model đầu tiên.</summary>
    internal Guid CurrentOrgId => _orgId;
    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : base(options) => _orgId = tenant.OrgId;

    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<TraceUnit> Units => Set<TraceUnit>();
    public DbSet<TraceEvent> Events => Set<TraceEvent>();

    // Bảng port 1:1 từ 2017.A.iNOS.InBrand
    public DbSet<MstPart> MstParts => Set<MstPart>();
    public DbSet<MstAgent> MstAgents => Set<MstAgent>();
    public DbSet<InvErrMapInInventory> InvErrMaps => Set<InvErrMapInInventory>();
    public DbSet<InvInventorySecret> InvSecrets => Set<InvInventorySecret>();
    public DbSet<InvInventoryBalanceSerial> InvBalanceSerials => Set<InvInventoryBalanceSerial>();
    public DbSet<InvFInventoryInFG> InvInFGs => Set<InvFInventoryInFG>();
    public DbSet<InvFInventoryInFGDtl> InvInFGDtls => Set<InvFInventoryInFGDtl>();
    public DbSet<InvFInventoryInFGInstSerial> InvInFGInstSerials => Set<InvFInventoryInFGInstSerial>();
    public DbSet<InvFInventoryOutFG> InvOutFGs => Set<InvFInventoryOutFG>();
    public DbSet<InvFInventoryOutFGDtl> InvOutFGDtls => Set<InvFInventoryOutFGDtl>();
    public DbSet<InvFInventoryOutFGInstSerial> InvOutFGInstSerials => Set<InvFInventoryOutFGInstSerial>();
    public DbSet<InvInventoryBalanceMonthDtl> InvBalanceMonthDtls => Set<InvInventoryBalanceMonthDtl>();
    public DbSet<InvCanBoxReplaceLog> InvCanBoxReplaceLogs => Set<InvCanBoxReplaceLog>();
    // Bảng bổ sung Wave 2 — port 1:1 từ 2017.A.iNOS.InBrand
    public DbSet<InvInventoryBalance> InvBalances => Set<InvInventoryBalance>();
    public DbSet<MstInventory> MstInventories => Set<MstInventory>();
    public DbSet<InvInventoryBox> InvBoxes => Set<InvInventoryBox>();
    public DbSet<InvInventoryCanDlc> InvCanDlcs => Set<InvInventoryCanDlc>();
    public DbSet<InvInventoryTransaction> InvTransactions => Set<InvInventoryTransaction>();
    // Bảng bổ sung Wave 5 — port 1:1 danh mục Mst_Dealer & tra cứu Mst_Part
    public DbSet<MstDealer> MstDealers => Set<MstDealer>();
    public DbSet<MstPartType> MstPartTypes => Set<MstPartType>();
    public DbSet<MstPartUnit> MstPartUnits => Set<MstPartUnit>();
    public DbSet<MstPartMaterialType> MstPartMaterialTypes => Set<MstPartMaterialType>();
    public DbSet<MstBrand> MstBrands => Set<MstBrand>();
    public DbSet<MstPartWarrantyType> MstPartWarrantyTypes => Set<MstPartWarrantyType>();
    // Bảng bổ sung Wave 6 Final — port 1:1 SysGroup, SysUser, SysModule, SysAccess, SysUserInGroup, Mst_Province, Mst_District, Mst_NotifyForSearch
    public DbSet<SysGroup> SysGroups => Set<SysGroup>();
    public DbSet<SysUser> SysUsers => Set<SysUser>();
    public DbSet<SysModule> SysModules => Set<SysModule>();
    public DbSet<SysAccess> SysAccesses => Set<SysAccess>();
    public DbSet<SysUserInGroup> SysUserInGroups => Set<SysUserInGroup>();
    public DbSet<MstProvince> MstProvinces => Set<MstProvince>();
    public DbSet<MstDistrict> MstDistricts => Set<MstDistrict>();
    public DbSet<MstNotifyForSearch> MstNotifyForSearches => Set<MstNotifyForSearch>();
    // Bảng bổ sung Wave 7 (100% Coverage) — NetAdvImage/Pickup, Home/Contact, pi/Scripts
    /// <summary>Thư mục quản lý ảnh/tài liệu (Pickup.aspx).</summary>
    public DbSet<NetAdvMediaFolder> NetAdvMediaFolders => Set<NetAdvMediaFolder>();
    /// <summary>Tệp ảnh/tài liệu (Pickup.aspx).</summary>
    public DbSet<NetAdvMediaFile> NetAdvMediaFiles => Set<NetAdvMediaFile>();
    /// <summary>Phiếu liên hệ hỗ trợ (Contact.cshtml).</summary>
    public DbSet<HomeContactInquiry> HomeContactInquiries => Set<HomeContactInquiry>();
    /// <summary>Nhật ký kích hoạt bảo hành điện tử bằng mã PIN (pi/Scripts.cshtml).</summary>
    public DbSet<InvWarrantyActivationLog> InvWarrantyActivationLogs => Set<InvWarrantyActivationLog>();
    /// <summary>Lịch sử quét &amp; ghép nối Serial/Hộp/Thùng/Đại lý.</summary>
    public DbSet<InvSerialMapHistory> InvSerialMapHistories => Set<InvSerialMapHistory>();
    /// <summary>Quản lý đóng gói Pallet chuẩn GS1 SSCC-18 (Serial -> Hộp -> Thùng -> Pallet).</summary>
    public DbSet<InvInventoryPallet> InvPallets => Set<InvInventoryPallet>();
    /// <summary>Cạnh đồ thị phả hệ lô hàng đa chặng (Nguyên liệu -> Lô SX -> Thành phẩm -> Pallet -> Đại lý -> Tem bán lẻ).</summary>
    public DbSet<LotGenealogyEdge> LotGenealogyEdges => Set<LotGenealogyEdge>();
    /// <summary>Chiến dịch mô phỏng thu hồi &amp; khóa cách ly (Mock Recall / Quarantine).</summary>
    public DbSet<RecallCampaign> RecallCampaigns => Set<RecallCampaign>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        if (Database.IsNpgsql()) b.HasDefaultSchema("minitrace");
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<Product>(e => { e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<TraceUnit>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();   // duy nhất toàn cục (tra cứu công khai)
            e.Ignore(x => x.LastStage);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<TraceEvent>(e =>
        {
            e.HasOne(x => x.Unit).WithMany(x => x.Events).HasForeignKey(x => x.UnitId);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<MstPart>(e => { e.HasIndex(x => new { x.OrgId, x.PartCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstAgent>(e => { e.HasIndex(x => new { x.OrgId, x.AgentCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvErrMapInInventory>(e => { e.HasIndex(x => new { x.OrgId, x.ErrMapCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventorySecret>(e => { e.HasIndex(x => new { x.OrgId, x.SerialNo_Actual }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryBalanceSerial>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.InvCode, x.PartCode, x.SerialNo }).IsUnique();
            e.HasIndex(x => new { x.OrgId, x.SerialNo_Actual });
            e.HasIndex(x => new { x.OrgId, x.CanNo });
            e.HasIndex(x => new { x.OrgId, x.BoxNo });
            e.HasIndex(x => new { x.OrgId, x.PalletSSCC });
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<InvFInventoryInFG>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvInFGNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvFInventoryInFGDtl>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvInFGNo, x.PartCode }); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvFInventoryInFGInstSerial>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvInFGNo, x.PartCode, x.SerialNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvFInventoryOutFG>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvOutFGNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvFInventoryOutFGDtl>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvOutFGNo, x.PartCode }); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvFInventoryOutFGInstSerial>(e => { e.HasIndex(x => new { x.OrgId, x.IF_InvOutFGNo, x.PartCode, x.SerialNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryBalanceMonthDtl>(e => { e.HasIndex(x => new { x.OrgId, x.InvBalMonth, x.InvCode, x.PartCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvCanBoxReplaceLog>(e => { e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryBalance>(e => { e.HasIndex(x => new { x.OrgId, x.InvCode, x.PartCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstInventory>(e => { e.HasIndex(x => new { x.OrgId, x.InvCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryBox>(e => { e.HasIndex(x => new { x.OrgId, x.BoxNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryCanDlc>(e => { e.HasIndex(x => new { x.OrgId, x.CanNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryTransaction>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.InvCode, x.PartCode, x.CreateDTimeSv });
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<MstDealer>(e => { e.HasIndex(x => new { x.OrgId, x.DLCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstPartType>(e => { e.HasIndex(x => new { x.OrgId, x.PartType }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstPartUnit>(e => { e.HasIndex(x => new { x.OrgId, x.PartUnitCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstPartMaterialType>(e => { e.HasIndex(x => new { x.OrgId, x.PMType }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstBrand>(e => { e.HasIndex(x => new { x.OrgId, x.BrandCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstPartWarrantyType>(e => { e.HasIndex(x => new { x.OrgId, x.WarrantyType }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<SysGroup>(e => { e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<SysUser>(e => { e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<SysModule>(e => { e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<SysAccess>(e => { e.HasIndex(x => new { x.OrgId, x.GroupCode, x.ModuleCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<SysUserInGroup>(e => { e.HasIndex(x => new { x.OrgId, x.GroupCode, x.UserCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstProvince>(e => { e.HasIndex(x => new { x.OrgId, x.ProvinceCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstDistrict>(e => { e.HasIndex(x => new { x.OrgId, x.ProvinceCode, x.DistrictCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<MstNotifyForSearch>(e => { e.HasIndex(x => new { x.OrgId, x.NotiFSNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<NetAdvMediaFolder>(e => { e.HasIndex(x => new { x.OrgId, x.FolderCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<NetAdvMediaFile>(e => { e.HasIndex(x => new { x.OrgId, x.FolderCode, x.FileName }); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<HomeContactInquiry>(e => { e.HasIndex(x => new { x.OrgId, x.TicketNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvWarrantyActivationLog>(e => { e.HasIndex(x => new { x.OrgId, x.SerialNo_Actual }); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvSerialMapHistory>(e => { e.HasIndex(x => new { x.OrgId, x.FlowCode, x.CreatedAt }); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<InvInventoryPallet>(e => { e.HasIndex(x => new { x.OrgId, x.PalletSSCC }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<LotGenealogyEdge>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.ParentCode, x.ChildCode }).IsUnique();
            e.HasIndex(x => new { x.OrgId, x.ChainCode });
            e.HasIndex(x => new { x.OrgId, x.ChildCode });
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<RecallCampaign>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.OrgId, x.RootLotCode });
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        TraceClosingModelBuilder.Configure(b, this);
        ApprovalMatrixAndAuditModelBuilder.Configure(b, this);

        // Hai người cùng duyệt hay ghi sổ một chứng từ thì chỉ một lượt thắng: UPDATE kèm giá trị cũ, lệch thì DbUpdateConcurrencyException (API trả 409).
        foreach (var p in b.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Where(p => !p.IsPrimaryKey() && (p.Name.EndsWith("Status"))))
            p.IsConcurrencyToken = true;
    }

    public override int SaveChanges() { StampOrg(); return base.SaveChanges(); }
    public override Task<int> SaveChangesAsync(CancellationToken ct = default) { StampOrg(); return base.SaveChangesAsync(ct); }
    /// <summary>Tổ chức luôn lấy từ phiên: không nhận mã tổ chức trong thân yêu cầu khi thêm, không cho đổi tổ chức khi sửa.</summary>
    private void StampOrg()
    {
        foreach (var e in ChangeTracker.Entries<IOrgOwned>())
            if (e.State == EntityState.Added) e.Entity.OrgId = _orgId;
            else if (e.State == EntityState.Modified && e.Property(x => x.OrgId) is { IsModified: true } org)
            {
                org.CurrentValue = org.OriginalValue;
                org.IsModified = false;
            }
    }
}
