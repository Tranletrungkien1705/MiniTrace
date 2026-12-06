using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public record TraceDash(int Products, int Units, int Events, int Completed, List<(EventType Stage, int Count)> ByStage);

public record UnifiedTraceEventDto(int Stage, string StageText, string Css, string Location, string Actor, DateTime OccurredAt, string? Note);
public record UnifiedPromoDto(string NotiFSNo, string NotifyDesc, string? EffDateStart, string? EffDateEnd, string? Remark);
public record UnifiedSampleDto(string Code, string Label, string SubLabel, string SourceType, bool IsRecall);

public class UnifiedTraceResult
{
    public string SourceType { get; set; } = "TraceUnit"; // TraceUnit | Serial | Box | Can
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
}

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
}

public class TraceService(AppDbContext db, IHttpClientFactory httpFactory) : ITraceService
{
    public Task<List<Product>> ProductsAsync() => db.Products.OrderBy(p => p.Code).ToListAsync();

    // Đồng bộ danh mục chuẩn từ MiniPIM (nguồn master data) — upsert theo Code.
    public async Task<(int added, int updated, int total)> ImportFromPimAsync()
    {
        var pimUrl = (Environment.GetEnvironmentVariable("PIM_URL") ?? "https://minipim.onrender.com").TrimEnd('/');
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
        var list = await query.ToListAsync();
        return list.OrderByDescending(u => u.CreatedAt).Take(500).ToList();
    }

    public Task<TraceUnit?> GetUnitAsync(int id) =>
        db.Units.Include(u => u.Product).Include(u => u.Events).FirstOrDefaultAsync(u => u.Id == id);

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
        db.Units.IgnoreQueryFilters().Include(u => u.Product).Include(u => u.Events)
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

        // 2. Tra cứu song song trong Inv_InventoryBalanceSerial (Serial / QR URL / Box / Can)
        InvInventoryBalanceSerial? serial = await db.InvBalanceSerials.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.SerialNo_Actual.ToUpper() == upper ||
                s.SerialNo.ToUpper() == upper ||
                (s.BoxNo != null && s.BoxNo.ToUpper() == upper) ||
                (s.CanNo != null && s.CanNo.ToUpper() == upper));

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

            return new UnifiedTraceResult
            {
                SourceType = serial != null ? "Serial" : "TraceUnit",
                UnitId = unit.Id,
                SerialId = serial?.Id,
                Code = serial?.SerialNo_Actual ?? unit.Code,
                ProductName = unit.Product?.Name ?? mstPart?.PartName ?? "Sản phẩm GS1",
                GtinCode = unit.Product?.Code ?? mstPart?.PartBarCode,
                PartCode = mstPart?.PartCode ?? serial?.PartCode,
                Origin = unit.Product?.Origin ?? mstPart?.PartOrigin,
                Manufacturer = unit.Product?.Manufacturer ?? "Nhà sản xuất chính hãng",
                LotNo = unit.LotNo,
                SerialNo = serial?.SerialNo_Actual,
                BoxNo = serial?.BoxNo,
                CanNo = serial?.CanNo,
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
                Promotions = promos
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
        var srcType = !string.IsNullOrWhiteSpace(sRow.CanNo) && sRow.CanNo.Equals(code, StringComparison.OrdinalIgnoreCase)
            ? "Can"
            : (!string.IsNullOrWhiteSpace(sRow.BoxNo) && sRow.BoxNo.Equals(code, StringComparison.OrdinalIgnoreCase) ? "Box" : "Serial");

        return new UnifiedTraceResult
        {
            SourceType = srcType,
            SerialId = sRow.Id,
            Code = srcType == "Can" ? (sRow.CanNo ?? sRow.SerialNo_Actual) : srcType == "Box" ? (sRow.BoxNo ?? sRow.SerialNo_Actual) : sRow.SerialNo_Actual,
            ProductName = mstPart?.PartName ?? sRow.PartCode,
            GtinCode = mstPart?.PartBarCode ?? sRow.PartCode,
            PartCode = sRow.PartCode,
            Origin = mstPart?.PartOrigin ?? "Việt Nam",
            Manufacturer = mstPart?.BrandCode ?? "Viglacera",
            LotNo = sRow.PartLotNo ?? sRow.IF_InvInFGNo ?? "—",
            SerialNo = sRow.SerialNo_Actual,
            BoxNo = sRow.BoxNo,
            CanNo = sRow.CanNo,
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
            Promotions = promos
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
        var units = await db.Units.Include(u => u.Events).ToListAsync();
        var byStage = new List<(EventType, int)>();
        foreach (EventType s in Enum.GetValues(typeof(EventType)))
            byStage.Add((s, units.Count(u => u.LastStage == s)));
        return new TraceDash(
            await db.Products.CountAsync(), units.Count, await db.Events.CountAsync(),
            units.Count(u => u.LastStage == EventType.Sold), byStage);
    }

    private static string NewCode() => "89" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
}
