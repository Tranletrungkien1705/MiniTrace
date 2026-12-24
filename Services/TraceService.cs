using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public record TraceDash(int Products, int Units, int Events, int Completed, List<(EventType Stage, int Count)> ByStage);

public record UnifiedTraceEventDto(int Stage, string StageText, string Css, string Location, string Actor, DateTime OccurredAt, string? Note);
public record UnifiedPromoDto(string NotiFSNo, string NotifyDesc, string? EffDateStart, string? EffDateEnd, string? Remark);
public record UnifiedSampleDto(string Code, string Label, string SubLabel, string SourceType, bool IsRecall);
public record CustodyStageCheckDto(int StageIndex, string StageCode, string StageName, bool Verified, string? OccurredAt, string? Location, string? Actor, string? Note, string ProofHash);
public record CustodyChainVerificationDto(
    int VerifiedCount,
    int TotalStages,
    double CompletionPct,
    bool IsMonotonic,
    bool HasGap,
    List<string> MissingStages,
    string ChainDigestSha256,
    string IntegrityStatus,
    List<CustodyStageCheckDto> Stages);

public class UnifiedTraceResult
{
    public string SourceType { get; set; } = "TraceUnit"; // TraceUnit | Serial | Box | Can | Pallet
    public int? UnitId { get; set; }
    public int? SerialId { get; set; }
    public string Code { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string? GtinCode { get; set; }
    public string? PartCode { get; set; }
    public string? Origin { get; set; }
    public string? Manufacturer { get; set; }
    public string? LotNo { get; set; }
    public string? SerialNo { get; set; }
    public string? BoxNo { get; set; }
    public string? CanNo { get; set; }
    public string? PalletSSCC { get; set; }
    public string? InvCode { get; set; }
    public string? InvName { get; set; }
    public string? AgentCode { get; set; }
    public string? AgentName { get; set; }
    public string? WarrantyDateStart { get; set; }
    public string? ProductionDate { get; set; }
    public string? PackageDate { get; set; }
    public string? PartStyle { get; set; }
    public string? MnfStandard { get; set; }
    public string? PartComponents { get; set; }
    public string? InstructionForUse { get; set; }
    public string? PartStorage { get; set; }
    public string? WarrantyType { get; set; }
    public string? PartIntroduction { get; set; }
    public string? ImageUrl { get; set; }
    public string FlagRecall { get; set; } = "0";
    public string? RecallReason { get; set; }
    public string? RecalledAt { get; set; }
    public string? RecalledBy { get; set; }
    public int LastStageIndex { get; set; }
    public string LastStageText { get; set; } = "";
    public List<UnifiedTraceEventDto> Events { get; set; } = [];
    public List<UnifiedPromoDto> Promotions { get; set; } = [];
    public CustodyChainVerificationDto? CustodyVerification { get; set; }
}

public record PalletTreeBoxDto(string BoxNo, int SerialCount, List<object> Serials);
public record PalletTreeCartonDto(string CanNo, int BoxCount, int SerialCount, string? AgentCode, List<PalletTreeBoxDto> Boxes);
public record PalletTreeResult(
    InvInventoryPallet Pallet,
    int TotalCartons,
    int TotalBoxes,
    int TotalSerials,
    int RecalledCount,
    int DispatchedCount,
    List<PalletTreeCartonDto> Cartons);

public record RecallOriginBatchDto(string? LotNo, string? ProductionDate, string? OriginalInvCode, string? InvInDocNo, string? PartCode, string? PartName, string? PMType, string? Manufacturer);
public record RecallAffectedAgentDto(string AgentCode, string AgentName, string? ProvinceCode, string? DistrictCode, int SerialCount, int CartonCount, int PalletCount, int RecalledCount);
public record RecallAffectedCustomerDto(string SerialNoActual, string? PartCode, string CustomerName, string MaskedPhone, string? CustomerAddress, string? IPLocation, string ActivatedAt);
public record RecallImpactResult(
    string Query,
    DateTime AnalyzedAt,
    string SeverityTier,
    int MatchedUnitsCount,
    int MatchedSerialsCount,
    int InWarehouseCount,
    int DispatchedCount,
    int ActivatedWarrantyCount,
    int AlreadyRecalledCount,
    int UnrecalledExposureCount,
    int UniquePalletsCount,
    int UniqueCartonsCount,
    int UniqueBoxesCount,
    decimal EstimatedRetailExposure,
    List<string> AffectedPalletSsccs,
    List<string> AffectedCartonNos,
    List<RecallOriginBatchDto> BackwardOrigins,
    List<RecallAffectedAgentDto> ForwardAgents,
    List<RecallAffectedCustomerDto> ActivatedCustomers,
    List<object> ImpactedSerialSamples,
    List<object> ImpactedUnitSamples);

public record TraceabilityBiStageDto(int StageIndex, string StageName, int UnitCount, double SharePct);
public record TraceabilityBiPartDto(string PartCode, string PartName, string PMType, int TotalSerials, int BoxedCount, int CartonedCount, int PalletedCount, int DispatchedCount, int RecalledCount, int NgCount, int WarrantyCount);
public record TraceabilityBiAgentDto(string AgentCode, string AgentName, string ProvinceCode, int SerialCount, int CartonCount, int PalletCount, int RecalledCount);
public record TraceabilityBiReportResult(
    DateTime GeneratedAt,
    int TotalProducts,
    int TotalTraceUnits,
    int TotalEvents,
    int CompletedSoldUnits,
    double EpcisFullChainRatePct,
    int TotalSerials,
    int BoxedSerials,
    int CartonedSerials,
    int PalletedSerials,
    double BoxCoveragePct,
    double CartonCoveragePct,
    double PalletCoveragePct,
    int TotalPallets,
    int DispatchedSerials,
    int RecalledUnits,
    int RecalledSerials,
    int NgSerials,
    int TotalWarrantyActivations,
    List<TraceabilityBiStageDto> StageFunnel,
    List<TraceabilityBiPartDto> TopParts,
    List<TraceabilityBiAgentDto> TopAgents);

public interface ITraceService
{
    Task<List<Product>> ProductsAsync();
    Task<int> CreateProductAsync(Product p);
    Task<(bool ok, string msg)> UpdateProductAsync(int id, Product p);
    Task<(bool ok, string msg)> DeleteProductAsync(int id);
    Task<List<TraceUnit>> UnitsAsync(string? q);
    Task<TraceUnit?> GetUnitAsync(int id);
    Task<int> CreateUnitAsync(int productId, string lotNo);
    Task<(bool ok, string msg)> AddEventAsync(int unitId, EventType type, string location, string actor, string? note);
    Task<(bool ok, string msg, TraceUnit? unit)> SetUnitRecallAsync(int unitId, bool recall, string? reason, string actor);
    Task<(bool ok, string msg, InvInventoryBalanceSerial? serial)> SetSerialRecallAsync(int serialId, bool recall, string? reason, string actor);
    Task<TraceUnit?> PublicLookupAsync(string code);   // xuyên tenant
    Task<UnifiedTraceResult?> PublicUnifiedLookupAsync(string? code); // xuyên tenant + gộp TraceUnits & Inv_InventoryBalanceSerial
    Task<List<UnifiedSampleDto>> GetPublicSamplesAsync();
    Task<TraceDash> DashboardAsync();
    Task<(int added, int updated, int total)> ImportFromPimAsync();   // đồng bộ danh mục từ MiniPIM

    // GS1/EPCIS Pallet SSCC-18 Hierarchy
    Task<List<InvInventoryPallet>> ListPalletsAsync(string? q = null);
    Task<PalletTreeResult?> GetPalletTreeAsync(string sscc);
    Task<(bool ok, string msg, InvInventoryPallet? pallet, int updatedCount)> PackPalletAsync(PackPalletReq req);
    Task<(bool ok, string msg, InvInventoryPallet? pallet, int removedCount)> UnpackPalletAsync(string sscc, UnpackPalletReq req);

    // Recall Simulation & Blast-Radius Impact Trace + 1-Click Cascade Execution
    Task<RecallImpactResult> SimulateRecallImpactAsync(string query);
    Task<(bool ok, string msg, int updatedUnits, int updatedSerials, int updatedPallets)> ExecuteCascadeRecallAsync(CascadeRecallReq req);

    // Supply Chain Traceability BI Report
    Task<TraceabilityBiReportResult> GetTraceabilityBiReportAsync();
}

public class TraceService(AppDbContext db, IHttpClientFactory httpFactory) : ITraceService
{
    public Task<List<Product>> ProductsAsync() => db.Products.AsNoTracking().OrderBy(p => p.Code).ToListAsync();

    // Đồng bộ danh mục chuẩn từ MiniPIM (nguồn master data) — upsert theo Code.
    public async Task<(int added, int updated, int total)> ImportFromPimAsync()
    {
        var pimUrl = (Environment.GetEnvironmentVariable("PIM_URL") ?? "https://minipim-26na.onrender.com").TrimEnd('/');
        var http = httpFactory.CreateClient(); http.Timeout = TimeSpan.FromSeconds(20);
        var items = await http.GetFromJsonAsync<List<PimProduct>>($"{pimUrl}/api/products") ?? [];
        int added = 0, updated = 0;
        foreach (var it in items)
        {
            if (string.IsNullOrWhiteSpace(it.code)) continue;
            var p = await db.Products.FirstOrDefaultAsync(x => x.Code == it.code);
            if (p == null) { p = new Product { Code = it.code.Trim() }; db.Products.Add(p); added++; }
            else updated++;
            p.Name = it.name ?? p.Name;
        }
        await db.SaveChangesAsync();
        return (added, updated, added + updated);
    }
    private sealed record PimProduct(string code, string? name, string? group, string? uom, string? barcode, decimal costPrice, decimal salePrice);

    public async Task<int> CreateProductAsync(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Code)) p.Code = $"893{await db.Products.CountAsync() + 1:D7}";
        db.Products.Add(p); await db.SaveChangesAsync(); return p.Id;
    }

    public async Task<(bool ok, string msg)> UpdateProductAsync(int id, Product p)
    {
        var existing = await db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (existing == null) return (false, "Không tìm thấy sản phẩm.");
        if (!string.IsNullOrWhiteSpace(p.Name)) existing.Name = p.Name.Trim();
        if (!string.IsNullOrWhiteSpace(p.Code)) existing.Code = p.Code.Trim();
        existing.Origin = string.IsNullOrWhiteSpace(p.Origin) ? null : p.Origin.Trim();
        existing.Manufacturer = string.IsNullOrWhiteSpace(p.Manufacturer) ? null : p.Manufacturer.Trim();
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật sản phẩm truy xuất.");
    }

    public async Task<(bool ok, string msg)> DeleteProductAsync(int id)
    {
        var existing = await db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (existing == null) return (false, "Không tìm thấy sản phẩm.");
        if (await db.Units.AnyAsync(u => u.ProductId == id))
            return (false, "Sản phẩm đã có lô/đơn vị truy xuất phát sinh, không thể xóa.");
        db.Products.Remove(existing);
        await db.SaveChangesAsync();
        return (true, "Đã xóa sản phẩm truy xuất.");
    }

    public async Task<List<TraceUnit>> UnitsAsync(string? q)
    {
        var query = db.Units.Include(u => u.Product).Include(u => u.Events).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => EF.Functions.Like(u.Code, $"%{term}%") || EF.Functions.Like(u.LotNo, $"%{term}%") || EF.Functions.Like(u.Product.Name, $"%{term}%"));
        }
        var list = await query.AsNoTracking().ToListAsync();
        return list.OrderByDescending(u => u.CreatedAt).Take(500).ToList();
    }

    public Task<TraceUnit?> GetUnitAsync(int id) =>
        db.Units.AsNoTracking().Include(u => u.Product).Include(u => u.Events).FirstOrDefaultAsync(u => u.Id == id);

    public async Task<int> CreateUnitAsync(int productId, string lotNo)
    {
        var prod = await db.Products.FirstOrDefaultAsync(p => p.Id == productId) ?? throw new InvalidOperationException("SP không tồn tại.");
        var unit = new TraceUnit { ProductId = productId, LotNo = lotNo, Code = NewCode() };
        unit.Events.Add(new TraceEvent { Type = EventType.Produced, Location = prod.Origin ?? "Nhà máy", Actor = prod.Manufacturer ?? "Nhà sản xuất", Note = "Khởi tạo lô sản xuất" });
        db.Units.Add(unit);
        await db.SaveChangesAsync();
        return unit.Id;
    }

    public async Task<(bool ok, string msg)> AddEventAsync(int unitId, EventType type, string location, string actor, string? note)
    {
        if (!Enum.IsDefined(typeof(EventType), type)) return (false, "Loại sự kiện không hợp lệ.");
        var unit = await db.Units.Include(u => u.Events).FirstOrDefaultAsync(u => u.Id == unitId);
        if (unit == null) return (false, "Không tìm thấy đơn vị truy xuất.");
        var last = unit.LastStage;
        if (last != null && (int)type <= (int)last) return (false, $"Sự kiện phải sau '{Ui.Stage(last.Value).text}'.");
        db.Events.Add(new TraceEvent { UnitId = unitId, Type = type, Location = location, Actor = actor, Note = note });
        await db.SaveChangesAsync();
        return (true, $"Đã ghi sự kiện: {Ui.Stage(type).text}.");
    }

    public async Task<(bool ok, string msg, TraceUnit? unit)> SetUnitRecallAsync(int unitId, bool recall, string? reason, string actor)
    {
        var unit = await db.Units.Include(u => u.Product).Include(u => u.Events).FirstOrDefaultAsync(u => u.Id == unitId);
        if (unit == null) return (false, "Không tìm thấy đơn vị truy xuất.", null);
        unit.FlagRecall = recall ? "1" : "0";
        unit.RecallReason = recall ? (string.IsNullOrWhiteSpace(reason) ? "Lô hàng đang được kiểm tra chất lượng / thu hồi." : reason.Trim()) : null;
        unit.RecalledAt = recall ? DateTime.Now : null;
        unit.RecalledBy = recall ? actor : null;
        await db.SaveChangesAsync();
        return (true, recall ? $"Đã bật cảnh báo thu hồi cho mã {unit.Code}." : $"Đã gỡ cảnh báo thu hồi cho mã {unit.Code}.", unit);
    }

    public async Task<(bool ok, string msg, InvInventoryBalanceSerial? serial)> SetSerialRecallAsync(int serialId, bool recall, string? reason, string actor)
    {
        var s = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.Id == serialId);
        if (s == null) return (false, "Không tìm thấy tem Serial trong tồn kho.", null);
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        s.FlagRecall = recall ? "1" : "0";
        s.RecallReason = recall ? (string.IsNullOrWhiteSpace(reason) ? "Tem/Sản phẩm thuộc diện kiểm tra & thu hồi." : reason.Trim()) : null;
        s.RecalledAt = recall ? nowStr : null;
        s.RecalledBy = recall ? actor : null;
        s.BlockStatus = recall ? "S" : "0";
        s.LogLUDTime = nowStr;
        s.LogLUBy = actor;
        s.UpdateBy = actor;
        s.UpdateDTime = DateTime.Now;
        await db.SaveChangesAsync();
        return (true, recall ? $"Đã kích hoạt thu hồi & khóa xuất kho cho Serial {s.SerialNo_Actual}." : $"Đã gỡ thu hồi cho Serial {s.SerialNo_Actual}.", s);
    }

    public Task<TraceUnit?> PublicLookupAsync(string code) =>
        db.Units.IgnoreQueryFilters().AsNoTracking().Include(u => u.Product).Include(u => u.Events)
          .FirstOrDefaultAsync(u => u.Code == code.Trim());

    public async Task<UnifiedTraceResult?> PublicUnifiedLookupAsync(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode)) return null;
        var code = rawCode.Trim();
        var upper = code.ToUpperInvariant();

        // 1. Tra cứu trong TraceUnits (theo Code hoặc LotNo)
        var unit = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Include(u => u.Product)
            .Include(u => u.Events)
            .FirstOrDefaultAsync(u => u.Code.ToUpper() == upper || u.LotNo.ToUpper() == upper);

        // 2. Tra cứu song song trong Inv_InventoryBalanceSerial (Serial / QR URL / Box / Can / Pallet SSCC)
        InvInventoryBalanceSerial? serial = await db.InvBalanceSerials.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.SerialNo_Actual.ToUpper() == upper ||
                s.SerialNo.ToUpper() == upper ||
                (s.BoxNo != null && s.BoxNo.ToUpper() == upper) ||
                (s.CanNo != null && s.CanNo.ToUpper() == upper) ||
                (s.PalletSSCC != null && s.PalletSSCC.ToUpper() == upper));

        if (serial == null && code.Length >= 4)
        {
            serial = await db.InvBalanceSerials.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    EF.Functions.Like(s.SerialNo_Actual, $"%={code}") ||
                    EF.Functions.Like(s.SerialNo_Actual, $"%{code}") ||
                    (s.BoxNo != null && EF.Functions.Like(s.BoxNo, $"%={code}")));
        }

        if (unit == null && serial == null) return null;

        // Nạp khuyến mãi đang hoạt động xuyên tenant
        var promos = await db.MstNotifyForSearches.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.FlagActive == "1")
            .OrderByDescending(n => n.Id)
            .Take(5)
            .Select(n => new UnifiedPromoDto(n.NotiFSNo, n.NotifyDesc ?? "", n.EffDateStart, n.EffDateEnd, n.Remark))
            .ToListAsync();

        // Tìm MstPart tương ứng để lấy thông số kỹ thuật sản phẩm
        MstPart? mstPart = null;
        if (serial != null)
        {
            var pUp = serial.PartCode.ToUpperInvariant();
            mstPart = await db.MstParts.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(p => p.PartCode.ToUpper() == pUp);
        }
        else if (unit?.Product != null)
        {
            var gtin = unit.Product.Code.ToUpperInvariant();
            var name = unit.Product.Name;
            mstPart = await db.MstParts.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(p => p.PartBarCode.ToUpper() == gtin || p.PartCode.ToUpper() == gtin || EF.Functions.Like(p.PartName, $"%{name}%"));
        }

        // Nếu chỉ có serial mà PartLotNo khớp TraceUnit -> hợp nhất
        if (unit == null && serial != null && !string.IsNullOrWhiteSpace(serial.PartLotNo))
        {
            var lotUp = serial.PartLotNo.Trim().ToUpperInvariant();
            unit = await db.Units.IgnoreQueryFilters().AsNoTracking()
                .Include(u => u.Product)
                .Include(u => u.Events)
                .FirstOrDefaultAsync(u => u.LotNo.ToUpper() == lotUp);
        }

        if (unit != null)
        {
            var evs = unit.Events.OrderBy(e => e.OccurredAt)
                .Select(e =>
                {
                    var (txt, css, _) = Ui.Stage(e.Type);
                    return new UnifiedTraceEventDto((int)e.Type, txt, css, e.Location, e.Actor, e.OccurredAt, e.Note);
                }).ToList();
            var last = unit.LastStage ?? EventType.Produced;
            var recallFlag = unit.FlagRecall == "1" || serial?.FlagRecall == "1" ? "1" : "0";
            var recallReason = unit.FlagRecall == "1" ? unit.RecallReason : serial?.RecallReason;
            var recalledAt = unit.FlagRecall == "1" ? unit.RecalledAt?.ToString("dd/MM/yyyy HH:mm") : serial?.RecalledAt;
            var recalledBy = unit.FlagRecall == "1" ? unit.RecalledBy : serial?.RecalledBy;

            var canonicalCode = serial?.SerialNo_Actual ?? unit.Code;
            return new UnifiedTraceResult
            {
                SourceType = serial != null ? "Serial" : "TraceUnit",
                UnitId = unit.Id,
                SerialId = serial?.Id,
                Code = canonicalCode,
                ProductName = unit.Product?.Name ?? mstPart?.PartName ?? "Sản phẩm GS1",
                GtinCode = unit.Product?.Code ?? mstPart?.PartBarCode,
                PartCode = mstPart?.PartCode ?? serial?.PartCode,
                Origin = unit.Product?.Origin ?? mstPart?.PartOrigin,
                Manufacturer = unit.Product?.Manufacturer ?? "Nhà sản xuất chính hãng",
                LotNo = unit.LotNo,
                SerialNo = serial?.SerialNo_Actual,
                BoxNo = serial?.BoxNo,
                CanNo = serial?.CanNo,
                PalletSSCC = serial?.PalletSSCC,
                InvCode = serial?.InvCode,
                AgentCode = serial?.AgentCode,
                WarrantyDateStart = serial?.WarrantyDateStart,
                ProductionDate = serial?.ProductionDate,
                PackageDate = serial?.PackageDate,
                PartStyle = mstPart?.PartStyle,
                MnfStandard = mstPart?.MnfStandard,
                PartComponents = mstPart?.PartComponents,
                InstructionForUse = mstPart?.InstructionForUse,
                PartStorage = mstPart?.PartStorage,
                WarrantyType = mstPart?.WarrantyType,
                PartIntroduction = mstPart?.PartIntroduction,
                ImageUrl = mstPart?.ImagePath,
                FlagRecall = recallFlag,
                RecallReason = recallReason,
                RecalledAt = recalledAt,
                RecalledBy = recalledBy,
                LastStageIndex = (int)last,
                LastStageText = Ui.Stage(last).text,
                Events = evs,
                Promotions = promos,
                CustodyVerification = BuildCustodyVerification(canonicalCode, evs)
            };
        }

        // Trường hợp tìm thấy trực tiếp từ Inv_InventoryBalanceSerial (Serial / Box / Can)
        var sRow = serial!;
        var inv = await db.MstInventories.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(i => i.InvCode == sRow.InvCode);
        var agent = string.IsNullOrWhiteSpace(sRow.AgentCode) ? null :
            await db.MstAgents.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.AgentCode == sRow.AgentCode);

        var timeline = new List<UnifiedTraceEventDto>();
        static DateTime ParseDt(string? s, DateTime fallback)
            => DateTime.TryParse(s, out var dt) ? dt : fallback;

        var baseTime = sRow.CreateDTime;
        timeline.Add(new UnifiedTraceEventDto(0, "Sản xuất", "primary",
            mstPart?.PartOrigin ?? "Nhà máy sản xuất",
            mstPart?.BrandCode ?? "Nhà máy Viglacera",
            ParseDt(sRow.ProductionDate, baseTime.AddDays(-5)),
            $"Lô {sRow.PartLotNo ?? sRow.IF_InvInFGNo ?? "SX-2026"} · Mã SP {sRow.PartCode}"));

        if (!string.IsNullOrWhiteSpace(sRow.UserKCS) || !string.IsNullOrWhiteSpace(sRow.BoxDTime))
        {
            timeline.Add(new UnifiedTraceEventDto(1, "Kiểm định", "info",
                "Phòng KCS Nhà máy",
                sRow.UserKCS ?? "KCS",
                ParseDt(sRow.PackageDate ?? sRow.BoxDTime, baseTime.AddDays(-4)),
                sRow.FlagNG == "1" ? "Ghi nhận lỗi NG" : "Đạt chuẩn xuất xưởng KCS"));
        }
        if (sRow.FlagBox == "1" || !string.IsNullOrWhiteSpace(sRow.BoxNo))
        {
            timeline.Add(new UnifiedTraceEventDto(2, "Đóng gói", "info",
                inv?.InvName ?? sRow.OriginalInvCode ?? sRow.InvCode,
                sRow.UserBox ?? sRow.BoxBy ?? "Tổ đóng gói",
                ParseDt(sRow.BoxDTime, baseTime.AddDays(-3)),
                !string.IsNullOrWhiteSpace(sRow.CanNo) ? $"Hộp {sRow.BoxNo} → Thùng {sRow.CanNo}" : $"Ghép hộp {sRow.BoxNo}"));
        }
        if (!string.IsNullOrWhiteSpace(sRow.IF_InvInFGNo) || !string.IsNullOrWhiteSpace(sRow.InvDTime))
        {
            timeline.Add(new UnifiedTraceEventDto(3, "Nhập kho", "secondary",
                inv?.InvName ?? sRow.InvCode,
                sRow.InvBy ?? "Thủ kho thành phẩm",
                ParseDt(sRow.InvDTime, baseTime.AddDays(-2)),
                !string.IsNullOrWhiteSpace(sRow.IF_InvInFGNo) ? $"Phiếu nhập {sRow.IF_InvInFGNo}" : $"Nhập kho {sRow.InvCode}"));
        }
        if (sRow.FlagSales == "1" || !string.IsNullOrWhiteSpace(sRow.AgentCode))
        {
            timeline.Add(new UnifiedTraceEventDto(4, "Vận chuyển", "warning",
                $"{inv?.InvName ?? sRow.InvCode} → {agent?.AgentName ?? sRow.AgentCode}",
                sRow.OutBy ?? "Logistics",
                ParseDt(sRow.OutDTime, baseTime.AddDays(-1)),
                !string.IsNullOrWhiteSpace(sRow.IF_InvOutFGNo) ? $"Phiếu xuất {sRow.IF_InvOutFGNo}" : "Xuất kho giao đại lý"));
            timeline.Add(new UnifiedTraceEventDto(5, "Đại lý nhận", "secondary",
                agent?.AgentAddress ?? agent?.AgentName ?? sRow.AgentCode ?? "Đại lý ủy quyền",
                agent?.AgentName ?? sRow.AgentCode ?? "Đại lý phân phối",
                ParseDt(sRow.OutDTime, baseTime).AddHours(4),
                "Đại lý tiếp nhận hàng chính hãng"));
        }
        if (!string.IsNullOrWhiteSpace(sRow.WarrantyDateStart))
        {
            timeline.Add(new UnifiedTraceEventDto(7, "Đã bán", "success",
                agent?.AgentName ?? "Người tiêu dùng",
                "Kích hoạt bảo hành PIN",
                ParseDt(sRow.WarrantyDateStart, baseTime),
                $"Đã kích hoạt bảo hành từ {sRow.WarrantyDateStart}"));
        }

        var lastEv = timeline.Last();
        var srcType = !string.IsNullOrWhiteSpace(sRow.PalletSSCC) && sRow.PalletSSCC.Equals(code, StringComparison.OrdinalIgnoreCase)
            ? "Pallet"
            : !string.IsNullOrWhiteSpace(sRow.CanNo) && sRow.CanNo.Equals(code, StringComparison.OrdinalIgnoreCase)
                ? "Can"
                : (!string.IsNullOrWhiteSpace(sRow.BoxNo) && sRow.BoxNo.Equals(code, StringComparison.OrdinalIgnoreCase) ? "Box" : "Serial");

        var resolvedCode = srcType == "Pallet"
            ? (sRow.PalletSSCC ?? sRow.SerialNo_Actual)
            : srcType == "Can"
                ? (sRow.CanNo ?? sRow.SerialNo_Actual)
                : srcType == "Box"
                    ? (sRow.BoxNo ?? sRow.SerialNo_Actual)
                    : sRow.SerialNo_Actual;

        return new UnifiedTraceResult
        {
            SourceType = srcType,
            SerialId = sRow.Id,
            Code = resolvedCode,
            ProductName = mstPart?.PartName ?? sRow.PartCode,
            GtinCode = mstPart?.PartBarCode ?? sRow.PartCode,
            PartCode = sRow.PartCode,
            Origin = mstPart?.PartOrigin ?? "Việt Nam",
            Manufacturer = mstPart?.BrandCode ?? "Viglacera",
            LotNo = sRow.PartLotNo ?? sRow.IF_InvInFGNo ?? "—",
            SerialNo = sRow.SerialNo_Actual,
            BoxNo = sRow.BoxNo,
            CanNo = sRow.CanNo,
            PalletSSCC = sRow.PalletSSCC,
            InvCode = sRow.InvCode,
            InvName = inv?.InvName,
            AgentCode = sRow.AgentCode,
            AgentName = agent?.AgentName,
            WarrantyDateStart = sRow.WarrantyDateStart,
            ProductionDate = sRow.ProductionDate,
            PackageDate = sRow.PackageDate,
            PartStyle = mstPart?.PartStyle,
            MnfStandard = mstPart?.MnfStandard,
            PartComponents = mstPart?.PartComponents,
            InstructionForUse = mstPart?.InstructionForUse,
            PartStorage = mstPart?.PartStorage,
            WarrantyType = mstPart?.WarrantyType,
            PartIntroduction = mstPart?.PartIntroduction,
            ImageUrl = mstPart?.ImagePath,
            FlagRecall = sRow.FlagRecall,
            RecallReason = sRow.RecallReason,
            RecalledAt = sRow.RecalledAt,
            RecalledBy = sRow.RecalledBy,
            LastStageIndex = lastEv.Stage,
            LastStageText = lastEv.StageText,
            Events = timeline,
            Promotions = promos,
            CustodyVerification = BuildCustodyVerification(resolvedCode, timeline)
        };
    }

    public async Task<List<UnifiedSampleDto>> GetPublicSamplesAsync()
    {
        var samples = new List<UnifiedSampleDto>();
        var units = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Include(u => u.Product)
            .Include(u => u.Events)
            .Where(u => !EF.Functions.Like(u.Code, "%DEMO%"))
            .OrderBy(u => u.Code)
            .ToListAsync();

        var preferredCodes = new[] { "89VGC2026001", "89VGC2026003", "89VGC2026006", "89VGC2026007", "89VGC2026016" };
        foreach (var pc in preferredCodes)
        {
            var u = units.FirstOrDefault(x => x.Code == pc);
            if (u != null)
            {
                var st = u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "Khởi tạo";
                samples.Add(new UnifiedSampleDto(u.Code, u.Product?.Name ?? u.Code, u.FlagRecall == "1" ? "Cảnh báo thu hồi" : st, "Lô GS1", u.FlagRecall == "1"));
            }
        }
        if (samples.Count < 3)
        {
            foreach (var u in units.Where(x => samples.All(s => s.Code != x.Code)).Take(4 - samples.Count))
            {
                var st = u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "Khởi tạo";
                samples.Add(new UnifiedSampleDto(u.Code, u.Product?.Name ?? u.Code, st, "Lô GS1", u.FlagRecall == "1"));
            }
        }

        var ser = await db.InvBalanceSerials.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync(s => s.FlagSales == "1");
        if (ser != null)
        {
            samples.Add(new UnifiedSampleDto(ser.SerialNo_Actual, $"Tem Serial · {ser.PartCode}", "Đã xuất đại lý", "Tem Serial", ser.FlagRecall == "1"));
        }

        var canRow = await db.InvBalanceSerials.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync(s => s.FlagSales == "0" && s.CanNo != null && s.CanNo != "");
        if (canRow?.CanNo != null)
        {
            samples.Add(new UnifiedSampleDto(canRow.CanNo, $"Thùng {canRow.CanNo} · {canRow.PartCode}", $"Kho {canRow.InvCode}", "Mã Thùng", canRow.FlagRecall == "1"));
        }

        return samples;
    }

    public async Task<TraceDash> DashboardAsync()
    {
        var units = await db.Units.AsNoTracking().Include(u => u.Events).ToListAsync();
        var byStage = new List<(EventType, int)>();
        foreach (EventType s in Enum.GetValues(typeof(EventType)))
            byStage.Add((s, units.Count(u => u.LastStage == s)));
        return new TraceDash(
            await db.Products.CountAsync(), units.Count, await db.Events.CountAsync(),
            units.Count(u => u.LastStage == EventType.Sold), byStage);
    }

    private static string NewCode() => "89" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private static string Sha256Hex(string raw)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

    private static CustodyChainVerificationDto BuildCustodyVerification(string code, List<UnifiedTraceEventDto> events)
    {
        var evByStage = events
            .GroupBy(e => e.Stage)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.OccurredAt).Last());

        var stageChecks = new List<CustodyStageCheckDto>();
        var missing = new List<string>();
        var prevHash = Sha256Hex($"GENESIS|{code}");
        DateTime? prevTime = null;
        var isMonotonic = true;
        var maxIdx = events.Count > 0 ? events.Max(e => e.Stage) : -1;
        var hasGap = false;

        foreach (EventType et in Enum.GetValues<EventType>())
        {
            var idx = (int)et;
            var label = Ui.Stage(et).text;
            if (evByStage.TryGetValue(idx, out var ev))
            {
                if (prevTime.HasValue && ev.OccurredAt < prevTime.Value) isMonotonic = false;
                prevTime = ev.OccurredAt;
                var payload = $"{prevHash}|{code}|{idx}|{ev.OccurredAt:O}|{ev.Location}|{ev.Actor}";
                var proof = Sha256Hex(payload)[..16];
                prevHash = proof;
                stageChecks.Add(new CustodyStageCheckDto(
                    idx, et.ToString(), label, true,
                    ev.OccurredAt.ToString("yyyy-MM-dd HH:mm"),
                    ev.Location, ev.Actor, ev.Note, proof));
            }
            else
            {
                missing.Add(label);
                if (idx < maxIdx) hasGap = true;
                stageChecks.Add(new CustodyStageCheckDto(
                    idx, et.ToString(), label, false,
                    null, null, null, null, "—"));
            }
        }

        var verifiedCount = stageChecks.Count(s => s.Verified);
        var pct = Math.Round(verifiedCount * 100.0 / 8.0, 1);
        var status = !isMonotonic ? "TIMESTAMP_ANOMALY"
            : verifiedCount == 8 ? "FULL_8_STAGE_VERIFIED"
            : hasGap ? "GAP_DETECTED"
            : "IN_PROGRESS";

        return new CustodyChainVerificationDto(
            verifiedCount, 8, pct, isMonotonic, hasGap, missing, prevHash, status, stageChecks);
    }

    private static string GenerateSscc18(int sequenceHint)
    {
        var body17 = $"008935011{(Math.Abs(sequenceHint) % 100_000_000):D8}";
        var sum = 0;
        for (var i = 0; i < body17.Length; i++)
        {
            var digit = body17[i] - '0';
            sum += (i % 2 == 0) ? digit * 3 : digit;
        }
        var check = (10 - (sum % 10)) % 10;
        return body17 + check.ToString();
    }

    public async Task<List<InvInventoryPallet>> ListPalletsAsync(string? q = null)
    {
        var list = await db.InvPallets.AsNoTracking().OrderByDescending(p => p.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(p =>
                p.PalletSSCC.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.InvCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(p.AgentCode) && p.AgentCode.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                p.Status.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return list;
    }

    public async Task<PalletTreeResult?> GetPalletTreeAsync(string sscc)
    {
        if (string.IsNullOrWhiteSpace(sscc)) return null;
        var key = sscc.Trim().ToUpperInvariant();
        var pallet = await db.InvPallets.AsNoTracking().FirstOrDefaultAsync(p => p.PalletSSCC.ToUpper() == key);
        if (pallet == null) return null;

        var serials = await db.InvBalanceSerials
            .AsNoTracking()
            .Where(s => s.PalletSSCC != null && s.PalletSSCC.ToUpper() == key)
            .OrderBy(s => s.CanNo).ThenBy(s => s.BoxNo).ThenBy(s => s.SerialNo_Actual)
            .ToListAsync();

        var cartons = serials
            .GroupBy(s => string.IsNullOrWhiteSpace(s.CanNo) ? "(Thùng lẻ)" : s.CanNo!)
            .Select(cg =>
            {
                var boxes = cg
                    .GroupBy(s => string.IsNullOrWhiteSpace(s.BoxNo) ? "(Hộp lẻ)" : s.BoxNo!)
                    .Select(bg => new PalletTreeBoxDto(
                        bg.Key,
                        bg.Count(),
                        bg.Select(s => (object)new
                        {
                            s.Id,
                            s.PartCode,
                            s.SerialNo_Actual,
                            s.SecretNo,
                            s.InvCode,
                            s.AgentCode,
                            s.FlagSales,
                            s.FlagRecall,
                            s.FlagNG,
                            s.BlockStatus
                        }).ToList()))
                    .ToList();
                var agent = cg.Select(s => s.AgentCode).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
                return new PalletTreeCartonDto(cg.Key, boxes.Count, cg.Count(), agent, boxes);
            })
            .ToList();

        return new PalletTreeResult(
            pallet,
            cartons.Count(c => !c.CanNo.StartsWith('(')),
            serials.Select(s => s.BoxNo).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct().Count(),
            serials.Count,
            serials.Count(s => s.FlagRecall == "1"),
            serials.Count(s => s.FlagSales == "1"),
            cartons);
    }

    public async Task<(bool ok, string msg, InvInventoryPallet? pallet, int updatedCount)> PackPalletAsync(PackPalletReq req)
    {
        var canKeys = (req.CanNos ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim().ToUpperInvariant()).Distinct().ToHashSet();
        var serKeys = (req.SerialNos ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToUpperInvariant()).Distinct().ToHashSet();
        if (canKeys.Count == 0 && serKeys.Count == 0)
            return (false, "Cần chọn ít nhất 1 Mã thùng (CanNo) hoặc Serial để đóng Pallet SSCC-18.", null, 0);

        var candidates = await db.InvBalanceSerials
            .Where(s => (s.CanNo != null && canKeys.Contains(s.CanNo.ToUpper())) || serKeys.Contains(s.SerialNo_Actual.ToUpper()))
            .ToListAsync();

        if (candidates.Count == 0)
            return (false, "Không tìm thấy tem/thùng phù hợp trong tồn kho để đóng Pallet.", null, 0);

        var recalled = candidates.FirstOrDefault(s => s.FlagRecall == "1" || s.FlagNG == "1" || s.BlockStatus != "0");
        if (recalled != null)
            return (false, $"Serial '{recalled.SerialNo_Actual}' đang bị thu hồi/lỗi NG/khóa, không thể đóng Pallet!", null, 0);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "minitrace" : req.Actor.Trim();

        string sscc;
        if (!string.IsNullOrWhiteSpace(req.PalletSSCC))
        {
            sscc = req.PalletSSCC.Trim().ToUpperInvariant();
        }
        else
        {
            var seq = (await db.InvPallets.CountAsync()) + (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 9000) + 100;
            sscc = GenerateSscc18(seq);
            while (await db.InvPallets.AnyAsync(p => p.PalletSSCC == sscc))
            {
                seq++;
                sscc = GenerateSscc18(seq);
            }
        }

        var pallet = await db.InvPallets.FirstOrDefaultAsync(p => p.PalletSSCC == sscc);
        var invCode = string.IsNullOrWhiteSpace(req.InvCode) ? candidates[0].InvCode : req.InvCode.Trim().ToUpperInvariant();

        foreach (var s in candidates)
        {
            s.FlagPallet = "1";
            s.PalletSSCC = sscc;
            s.PalletDTime = nowStr;
            s.PalletBy = actor;
            s.LUDTime = nowStr;
            s.LUBy = actor;
            s.UpdateDTime = now;
            s.UpdateBy = actor;
        }
        await db.SaveChangesAsync();

        var allPalletSerials = await db.InvBalanceSerials.AsNoTracking().Where(s => s.PalletSSCC == sscc).ToListAsync();
        var cartonCnt = allPalletSerials.Select(s => s.CanNo).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Count();
        var anyRecall = allPalletSerials.Any(s => s.FlagRecall == "1");
        var allDispatched = allPalletSerials.Count > 0 && allPalletSerials.All(s => s.FlagSales == "1");
        var status = anyRecall ? "RECALLED" : allDispatched ? "DISPATCHED" : req.Seal ? "SEALED" : "OPEN";

        if (pallet == null)
        {
            pallet = new InvInventoryPallet
            {
                PalletSSCC = sscc,
                InvCode = invCode,
                DLCode = candidates[0].DLCode,
                AgentCode = req.AgentCode ?? candidates.Select(s => s.AgentCode).FirstOrDefault(a => !string.IsNullOrEmpty(a)),
                CartonCount = cartonCnt,
                SerialCount = allPalletSerials.Count,
                Status = status,
                Location = string.IsNullOrWhiteSpace(req.Location) ? $"Kho {invCode}" : req.Location.Trim(),
                SealedAt = req.Seal ? nowStr : null,
                SealedBy = req.Seal ? actor : null,
                Remark = req.Remark ?? $"Đóng Pallet GS1 SSCC {sscc} ({cartonCnt} thùng · {allPalletSerials.Count} serial)",
                CreatedAt = now,
                UpdatedAt = now
            };
            db.InvPallets.Add(pallet);
        }
        else
        {
            pallet.InvCode = invCode;
            if (!string.IsNullOrWhiteSpace(req.AgentCode)) pallet.AgentCode = req.AgentCode.Trim().ToUpperInvariant();
            pallet.CartonCount = cartonCnt;
            pallet.SerialCount = allPalletSerials.Count;
            pallet.Status = status;
            if (!string.IsNullOrWhiteSpace(req.Location)) pallet.Location = req.Location.Trim();
            if (req.Seal && string.IsNullOrEmpty(pallet.SealedAt)) { pallet.SealedAt = nowStr; pallet.SealedBy = actor; }
            pallet.UpdatedAt = now;
        }

        db.InvSerialMapHistories.Add(new InvSerialMapHistory
        {
            FlowCode = "PalletPack",
            ScreenName = "PalletSSCC",
            DocNo = sscc,
            InvCode = invCode,
            PartCode = candidates[0].PartCode,
            SerialNo_Actual = candidates[0].SerialNo_Actual,
            CanNo = string.Join(",", candidates.Select(c => c.CanNo).Where(c => !string.IsNullOrEmpty(c)).Distinct().Take(3)),
            AgentCode = pallet.AgentCode,
            Actor = actor,
            CreatedAt = now,
            Note = $"Đóng gói GS1 Pallet {sscc}: +{candidates.Count} serial"
        });
        await db.SaveChangesAsync();

        return (true, $"Đã đóng gói {candidates.Count} serial ({cartonCnt} thùng) vào Pallet SSCC {sscc}.", pallet, candidates.Count);
    }

    public async Task<(bool ok, string msg, InvInventoryPallet? pallet, int removedCount)> UnpackPalletAsync(string sscc, UnpackPalletReq req)
    {
        if (string.IsNullOrWhiteSpace(sscc)) return (false, "Thiếu mã Pallet SSCC.", null, 0);
        var key = sscc.Trim().ToUpperInvariant();
        var pallet = await db.InvPallets.FirstOrDefaultAsync(p => p.PalletSSCC.ToUpper() == key);
        if (pallet == null) return (false, $"Không tìm thấy Pallet '{sscc}'.", null, 0);

        var canSet = (req.CanNos ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToUpperInvariant()).ToHashSet();
        var serSet = (req.SerialNos ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToUpperInvariant()).ToHashSet();

        var assigned = await db.InvBalanceSerials.Where(s => s.PalletSSCC != null && s.PalletSSCC.ToUpper() == key).ToListAsync();
        var targets = (canSet.Count == 0 && serSet.Count == 0)
            ? assigned
            : assigned.Where(s => (s.CanNo != null && canSet.Contains(s.CanNo.ToUpperInvariant())) || serSet.Contains(s.SerialNo_Actual.ToUpperInvariant())).ToList();

        if (targets.Count == 0)
            return (false, "Không có thùng/serial nào khớp để tháo khỏi Pallet.", pallet, 0);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "minitrace" : req.Actor.Trim();

        foreach (var s in targets)
        {
            s.FlagPallet = "0";
            s.PalletSSCC = null;
            s.PalletDTime = null;
            s.PalletBy = null;
            s.LUDTime = nowStr;
            s.LUBy = actor;
            s.UpdateDTime = now;
            s.UpdateBy = actor;
        }

        var remaining = assigned.Count - targets.Count;
        var remCartons = assigned.Except(targets).Select(s => s.CanNo).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Count();
        pallet.CartonCount = remCartons;
        pallet.SerialCount = remaining;
        if (remaining == 0) pallet.Status = "OPEN";
        pallet.UpdatedAt = now;

        db.InvSerialMapHistories.Add(new InvSerialMapHistory
        {
            FlowCode = "PalletUnpack",
            ScreenName = "PalletSSCC",
            DocNo = key,
            InvCode = pallet.InvCode,
            PartCode = targets[0].PartCode,
            SerialNo_Actual = targets[0].SerialNo_Actual,
            CanNo = targets[0].CanNo,
            Actor = actor,
            CreatedAt = now,
            Note = $"Tháo {targets.Count} serial khỏi Pallet {key} (còn {remaining})"
        });
        await db.SaveChangesAsync();

        return (true, $"Đã tháo {targets.Count} serial khỏi Pallet {key}. Còn lại {remaining} serial.", pallet, targets.Count);
    }

    private async Task<(List<TraceUnit> Units, List<InvInventoryBalanceSerial> Serials)> FindRecallScopeAsync(string query, bool asNoTracking = false)
    {
        var q = (query ?? "").Trim();
        var up = q.ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(q)) return ([], []);

        var unitsQuery = db.Units.Include(u => u.Product).Include(u => u.Events);
        var allUnits = await (asNoTracking ? unitsQuery.AsNoTracking() : unitsQuery).ToListAsync();
        var allSerials = await (asNoTracking ? db.InvBalanceSerials.AsNoTracking() : db.InvBalanceSerials).ToListAsync();

        var matchedUnits = allUnits.Where(u =>
            u.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            u.LotNo.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            (u.Product != null && (u.Product.Code.Contains(q, StringComparison.OrdinalIgnoreCase) || u.Product.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))).ToList();

        var unitLots = matchedUnits.Select(u => u.LotNo).Where(l => !string.IsNullOrWhiteSpace(l)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var matchedSerials = allSerials.Where(s =>
            s.SerialNo_Actual.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            s.SerialNo.Equals(up, StringComparison.OrdinalIgnoreCase) ||
            s.PartCode.Equals(up, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(s.PartLotNo) && (s.PartLotNo.Contains(q, StringComparison.OrdinalIgnoreCase) || unitLots.Contains(s.PartLotNo))) ||
            (!string.IsNullOrEmpty(s.CanNo) && s.CanNo.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(s.BoxNo) && s.BoxNo.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(s.PalletSSCC) && s.PalletSSCC.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(s.IF_InvInFGNo) && s.IF_InvInFGNo.Equals(up, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(s.IF_InvOutFGNo) && s.IF_InvOutFGNo.Equals(up, StringComparison.OrdinalIgnoreCase))).ToList();

        if (matchedUnits.Count == 0 && matchedSerials.Count > 0)
        {
            var sLots = matchedSerials.Select(s => s.PartLotNo).Where(l => !string.IsNullOrWhiteSpace(l)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            matchedUnits = allUnits.Where(u => sLots.Contains(u.LotNo)).ToList();
        }

        return (matchedUnits, matchedSerials);
    }

    private static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return "—";
        var p = phone.Trim();
        if (p.Length <= 6) return new string('*', p.Length);
        return $"{p[..3]}***{p[^3..]}";
    }

    public async Task<RecallImpactResult> SimulateRecallImpactAsync(string query)
    {
        var (units, serials) = await FindRecallScopeAsync(query, asNoTracking: true);
        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => p.PartCode.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
        var agents = (await db.MstAgents.AsNoTracking().ToListAsync())
            .GroupBy(a => a.AgentCode.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());

        var serActuals = serials.Select(s => s.SerialNo_Actual.ToUpperInvariant()).ToHashSet();
        var activations = serActuals.Count == 0
            ? new List<InvWarrantyActivationLog>()
            : await db.InvWarrantyActivationLogs.AsNoTracking()
                .Where(w => serActuals.Contains(w.SerialNo_Actual.ToUpper()))
                .OrderByDescending(w => w.ActivatedAt)
                .ToListAsync();

        var backwardOrigins = serials
            .GroupBy(s => (Lot: s.PartLotNo ?? "", ProdDate: s.ProductionDate ?? "", OrigInv: s.OriginalInvCode ?? s.InvCode, InDoc: s.IF_InvInFGNo ?? "", PartCode: s.PartCode))
            .Select(g =>
            {
                parts.TryGetValue(g.Key.PartCode.ToUpperInvariant(), out var mp);
                return new RecallOriginBatchDto(
                    string.IsNullOrEmpty(g.Key.Lot) ? null : g.Key.Lot,
                    string.IsNullOrEmpty(g.Key.ProdDate) ? null : g.Key.ProdDate,
                    g.Key.OrigInv,
                    string.IsNullOrEmpty(g.Key.InDoc) ? null : g.Key.InDoc,
                    g.Key.PartCode,
                    mp?.PartName ?? g.Key.PartCode,
                    mp?.PMType,
                    mp?.BrandCode ?? "Viglacera");
            })
            .ToList();

        foreach (var u in units)
        {
            if (backwardOrigins.All(b => !string.Equals(b.LotNo, u.LotNo, StringComparison.OrdinalIgnoreCase)))
            {
                backwardOrigins.Add(new RecallOriginBatchDto(
                    u.LotNo, u.CreatedAt.ToString("yyyy-MM-dd"), u.Product?.Origin, null,
                    u.Product?.Code, u.Product?.Name, null, u.Product?.Manufacturer));
            }
        }

        var forwardAgents = serials
            .Where(s => !string.IsNullOrWhiteSpace(s.AgentCode))
            .GroupBy(s => s.AgentCode!.Trim().ToUpperInvariant())
            .Select(g =>
            {
                agents.TryGetValue(g.Key, out var ag);
                return new RecallAffectedAgentDto(
                    ag?.AgentCode ?? g.Key,
                    ag?.AgentName ?? g.Key,
                    ag?.ProvinceCode,
                    ag?.DistrictCode,
                    g.Count(),
                    g.Select(x => x.CanNo).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Count(),
                    g.Select(x => x.PalletSSCC).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().Count(),
                    g.Count(x => x.FlagRecall == "1"));
            })
            .OrderByDescending(a => a.SerialCount)
            .ToList();

        var customerRows = activations.Select(a => new RecallAffectedCustomerDto(
            a.SerialNo_Actual,
            a.PartCode,
            a.CustomerName,
            MaskPhone(a.CustomerPhoneNo),
            a.CustomerAddress,
            a.IPLocation,
            a.ActivatedAt.ToString("yyyy-MM-dd HH:mm"))).ToList();

        var uniquePallets = serials.Select(s => s.PalletSSCC).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().Cast<string>().OrderBy(x => x).ToList();
        var uniqueCartons = serials.Select(s => s.CanNo).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Cast<string>().OrderBy(x => x).ToList();
        var uniqueBoxes = serials.Select(s => s.BoxNo).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct().ToList();

        var dispatched = serials.Count(s => s.FlagSales == "1");
        var inWarehouse = serials.Count - dispatched;
        var alreadyRecalled = serials.Count(s => s.FlagRecall == "1") + units.Count(u => u.FlagRecall == "1");
        var unrecalled = serials.Count(s => s.FlagRecall != "1") + units.Count(u => u.FlagRecall != "1");
        decimal exposure = 0m;
        foreach (var s in serials)
        {
            if (parts.TryGetValue(s.PartCode.ToUpperInvariant(), out var mp)) exposure += (decimal)mp.UPOut;
        }

        var severity = (customerRows.Count > 0 || dispatched >= 10) ? "CRITICAL"
            : (dispatched > 0 || serials.Count >= 5) ? "HIGH"
            : (serials.Count + units.Count > 0) ? "MEDIUM" : "NONE";

        return new RecallImpactResult(
            query.Trim(),
            DateTime.Now,
            severity,
            units.Count,
            serials.Count,
            inWarehouse,
            dispatched,
            customerRows.Count,
            alreadyRecalled,
            unrecalled,
            uniquePallets.Count,
            uniqueCartons.Count,
            uniqueBoxes.Count,
            exposure,
            uniquePallets,
            uniqueCartons,
            backwardOrigins,
            forwardAgents,
            customerRows,
            serials.Take(100).Select(s => (object)new
            {
                s.Id, s.PartCode, s.PartLotNo, s.SerialNo_Actual, s.BoxNo, s.CanNo, s.PalletSSCC,
                s.InvCode, s.AgentCode, s.FlagSales, s.FlagRecall, s.BlockStatus, s.WarrantyDateStart
            }).ToList(),
            units.Take(50).Select(u => (object)new
            {
                u.Id, u.Code, u.LotNo, product = u.Product?.Name, u.FlagRecall, u.RecallReason,
                lastStage = u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "—"
            }).ToList());
    }

    public async Task<(bool ok, string msg, int updatedUnits, int updatedSerials, int updatedPallets)> ExecuteCascadeRecallAsync(CascadeRecallReq req)
    {
        if (string.IsNullOrWhiteSpace(req.Query))
            return (false, "Cần nhập từ khóa Lô / Mã SP / Serial / Thùng / Pallet SSCC.", 0, 0, 0);

        var (units, serials) = await FindRecallScopeAsync(req.Query);
        if (units.Count == 0 && serials.Count == 0)
            return (false, $"Không tìm thấy đơn vị hoặc tem serial nào khớp '{req.Query}'.", 0, 0, 0);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var actor = string.IsNullOrWhiteSpace(req.Actor) ? "admin" : req.Actor.Trim();
        var reason = req.Recall
            ? (string.IsNullOrWhiteSpace(req.Reason) ? $"Thu hồi dây chuyền theo truy vấn '{req.Query.Trim()}'" : req.Reason.Trim())
            : null;

        foreach (var u in units)
        {
            u.FlagRecall = req.Recall ? "1" : "0";
            u.RecallReason = reason;
            u.RecalledAt = req.Recall ? now : null;
            u.RecalledBy = req.Recall ? actor : null;
        }

        foreach (var s in serials)
        {
            s.FlagRecall = req.Recall ? "1" : "0";
            s.RecallReason = reason;
            s.RecalledAt = req.Recall ? nowStr : null;
            s.RecalledBy = req.Recall ? actor : null;
            s.BlockStatus = req.Recall ? "S" : (s.FlagNG == "1" ? "S" : "0");
            s.LogLUDTime = nowStr;
            s.LogLUBy = actor;
            s.UpdateBy = actor;
            s.UpdateDTime = now;
        }

        var ssccs = serials.Select(s => s.PalletSSCC).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.ToUpperInvariant()).ToHashSet();
        var pallets = ssccs.Count == 0
            ? new List<InvInventoryPallet>()
            : await db.InvPallets.Where(p => ssccs.Contains(p.PalletSSCC.ToUpper())).ToListAsync();

        foreach (var p in pallets)
        {
            p.Status = req.Recall ? "RECALLED" : (p.SerialCount > 0 ? "SEALED" : "OPEN");
            p.UpdatedAt = now;
        }

        await db.SaveChangesAsync();
        var verb = req.Recall ? "kích hoạt THU HỒI DÂY CHUYỀN & khóa xuất kho" : "gỡ bỏ lệnh THU HỒI";
        return (true, $"Đã {verb}: {units.Count} lô GS1, {serials.Count} tem Serial, {pallets.Count} Pallet SSCC.", units.Count, serials.Count, pallets.Count);
    }

    public Task<TraceabilityBiReportResult> GetTraceabilityBiReportAsync() => ComputeTraceabilityBiAsync(db);

    public static async Task<TraceabilityBiReportResult> ComputeTraceabilityBiAsync(AppDbContext db)
    {
        var prodCount = await db.Products.CountAsync();
        var units = await db.Units.Include(u => u.Events).AsNoTracking().ToListAsync();
        var totalEvents = await db.Events.CountAsync();
        var serials = await db.InvBalanceSerials.AsNoTracking().ToListAsync();
        var pallets = await db.InvPallets.AsNoTracking().ToListAsync();
        var parts = await db.MstParts.AsNoTracking().ToListAsync();
        var agents = await db.MstAgents.AsNoTracking().ToListAsync();
        var warranties = await db.InvWarrantyActivationLogs.AsNoTracking().ToListAsync();

        var totalUnits = units.Count;
        var soldUnits = units.Count(u => u.LastStage == EventType.Sold);
        var full8Units = units.Count(u => u.Events.Select(e => e.Type).Distinct().Count() == 8);
        var full8Pct = totalUnits == 0 ? 0.0 : Math.Round(full8Units * 100.0 / totalUnits, 1);

        var stageFunnel = Enum.GetValues<EventType>()
            .Select(st =>
            {
                var reachedCount = units.Count(u => u.Events.Any(e => e.Type == st) || (u.LastStage.HasValue && (int)u.LastStage.Value >= (int)st));
                return new TraceabilityBiStageDto((int)st, Ui.Stage(st).text, reachedCount, totalUnits == 0 ? 0.0 : Math.Round(reachedCount * 100.0 / totalUnits, 1));
            }).ToList();

        var totalSer = serials.Count;
        var boxedSer = serials.Count(s => s.FlagBox == "1" || !string.IsNullOrWhiteSpace(s.BoxNo));
        var cartonedSer = serials.Count(s => s.FlagCan == "1" || !string.IsNullOrWhiteSpace(s.CanNo));
        var palletedSer = serials.Count(s => s.FlagPallet == "1" || !string.IsNullOrWhiteSpace(s.PalletSSCC));

        var partNameMap = parts.GroupBy(p => p.PartCode.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
        var warrantyBySer = warranties.Select(w => w.SerialNo_Actual.ToUpperInvariant()).ToHashSet();

        var topParts = serials
            .GroupBy(s => s.PartCode.ToUpperInvariant())
            .Select(g =>
            {
                partNameMap.TryGetValue(g.Key, out var mp);
                return new TraceabilityBiPartDto(
                    mp?.PartCode ?? g.Key,
                    mp?.PartName ?? g.Key,
                    mp?.PMType ?? g.First().PMType,
                    g.Count(),
                    g.Count(s => s.FlagBox == "1" || !string.IsNullOrWhiteSpace(s.BoxNo)),
                    g.Count(s => s.FlagCan == "1" || !string.IsNullOrWhiteSpace(s.CanNo)),
                    g.Count(s => s.FlagPallet == "1" || !string.IsNullOrWhiteSpace(s.PalletSSCC)),
                    g.Count(s => s.FlagSales == "1"),
                    g.Count(s => s.FlagRecall == "1"),
                    g.Count(s => s.FlagNG == "1"),
                    g.Count(s => !string.IsNullOrWhiteSpace(s.WarrantyDateStart) || warrantyBySer.Contains(s.SerialNo_Actual.ToUpperInvariant())));
            })
            .OrderByDescending(x => x.TotalSerials)
            .ToList();

        var agentMap = agents.GroupBy(a => a.AgentCode.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());
        var topAgents = serials
            .Where(s => !string.IsNullOrWhiteSpace(s.AgentCode))
            .GroupBy(s => s.AgentCode!.Trim().ToUpperInvariant())
            .Select(g =>
            {
                agentMap.TryGetValue(g.Key, out var ag);
                return new TraceabilityBiAgentDto(
                    ag?.AgentCode ?? g.Key,
                    ag?.AgentName ?? g.Key,
                    ag?.ProvinceCode ?? "—",
                    g.Count(),
                    g.Select(s => s.CanNo).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Count(),
                    g.Select(s => s.PalletSSCC).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().Count(),
                    g.Count(s => s.FlagRecall == "1"));
            })
            .OrderByDescending(x => x.SerialCount)
            .ToList();

        return new TraceabilityBiReportResult(
            DateTime.Now,
            prodCount,
            totalUnits,
            totalEvents,
            soldUnits,
            full8Pct,
            totalSer,
            boxedSer,
            cartonedSer,
            palletedSer,
            totalSer == 0 ? 0.0 : Math.Round(boxedSer * 100.0 / totalSer, 1),
            totalSer == 0 ? 0.0 : Math.Round(cartonedSer * 100.0 / totalSer, 1),
            totalSer == 0 ? 0.0 : Math.Round(palletedSer * 100.0 / totalSer, 1),
            pallets.Count,
            serials.Count(s => s.FlagSales == "1"),
            units.Count(u => u.FlagRecall == "1"),
            serials.Count(s => s.FlagRecall == "1"),
            serials.Count(s => s.FlagNG == "1"),
            warranties.Count,
            stageFunnel,
            topParts,
            topAgents);
    }
}
