using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public interface IMasterCatalogService
{
    // Danh mục tra cứu cho Mst_Part & Mst_Dealer
    Task<List<MstPartType>> GetPartTypesAsync();
    Task<List<MstPartUnit>> GetPartUnitsAsync();
    Task<List<MstPartMaterialType>> GetPartMaterialTypesAsync();
    Task<List<MstBrand>> GetBrandsAsync();
    Task<List<MstPartWarrantyType>> GetWarrantyTypesAsync();
    Task<List<MstInventory>> GetInventoriesAsync();
    Task<List<MstDealer>> GetActiveDealersAsync();

    // Mst_Part (Index / Create / Update / Detail / Delete / Import / Export)
    Task<PagedCatalogResult<MstPart>> SearchPartsAsync(
        string? partCode, string? partName, string? partType, string? pmType,
        string? brandCode, string? flagActive, int page = 1, int pageSize = 20);
    Task<MstPart?> GetPartByCodeAsync(string? partCode);
    Task<(bool Ok, string Message, string? ErrorCode, MstPart? Entity)> CreatePartAsync(MstPartSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, MstPart? Entity)> PartialUpdatePartAsync(string partCode, MstPartSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode)> DeletePartAsync(string? partCode, string actor);

    // Mst_Dealer (Index / Create / Update / Detail / Delete / Import / Export)
    Task<PagedCatalogResult<MstDealer>> SearchDealersAsync(
        string? dlCode, string? dlName, string? invCode, string? pmType,
        string? flagActive, int page = 1, int pageSize = 20);
    Task<MstDealer?> GetDealerByCodeAsync(string? dlCode);
    Task<(bool Ok, string Message, string? ErrorCode, MstDealer? Entity)> CreateDealerAsync(MstDealerSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, MstDealer? Entity)> PartialUpdateDealerAsync(string dlCode, MstDealerSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode)> DeleteDealerAsync(string? dlCode, string actor);

    string BuildCsv<T>(IEnumerable<T> items, (string Header, Func<T, object?> Getter)[] columns);
}

/// <summary>
/// Dịch vụ quản lý danh mục 1:1 từ 2017.A.iNOS.InBrand:
/// - Mst_Part (Index, Create, Update, Detail, Delete)
/// - Mst_Dealer (Index, Create, Update, Detail, Delete)
/// </summary>
public class MasterCatalogService(AppDbContext db) : IMasterCatalogService
{
    private const int MaxRemarkLength = 400;

    private static string U(string? s) => (s ?? "").Trim().ToUpperInvariant();
    private static string T(string? s) => (s ?? "").Trim();
    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
    private static string NormalizeFlag(string? flag, string fallback)
        => string.IsNullOrWhiteSpace(flag) ? fallback : (flag.Trim() == "1" || flag.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) ? "1" : "0");

    public Task<List<MstPartType>> GetPartTypesAsync()
        => db.MstPartTypes.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.PartType).ToListAsync();

    public Task<List<MstPartUnit>> GetPartUnitsAsync()
        => db.MstPartUnits.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.PartUnitCode).ToListAsync();

    public Task<List<MstPartMaterialType>> GetPartMaterialTypesAsync()
        => db.MstPartMaterialTypes.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.PMType).ToListAsync();

    public Task<List<MstBrand>> GetBrandsAsync()
        => db.MstBrands.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.BrandCode).ToListAsync();

    public Task<List<MstPartWarrantyType>> GetWarrantyTypesAsync()
        => db.MstPartWarrantyTypes.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.WarrantyType).ToListAsync();

    public Task<List<MstInventory>> GetInventoriesAsync()
        => db.MstInventories.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.InvCode).ToListAsync();

    public Task<List<MstDealer>> GetActiveDealersAsync()
        => db.MstDealers.AsNoTracking().Where(x => x.FlagActive == InvConst.Flag.Active).OrderBy(x => x.DLCode).ToListAsync();

    // =========================================================================
    // Mst_Part
    // =========================================================================

    public async Task<PagedCatalogResult<MstPart>> SearchPartsAsync(
        string? partCode, string? partName, string? partType, string? pmType,
        string? brandCode, string? flagActive, int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var q = db.MstParts.AsNoTracking().AsQueryable();

        // Mã / ID lọc chính xác bằng ==
        if (!string.IsNullOrWhiteSpace(partCode))
        {
            var code = U(partCode);
            q = q.Where(x => x.PartCode.ToUpper() == code);
        }
        if (!string.IsNullOrWhiteSpace(partType))
        {
            var pt = U(partType);
            q = q.Where(x => x.PartType.ToUpper() == pt);
        }
        if (!string.IsNullOrWhiteSpace(pmType))
        {
            var pm = U(pmType);
            q = q.Where(x => x.PMType.ToUpper() == pm);
        }
        if (!string.IsNullOrWhiteSpace(brandCode))
        {
            var bc = U(brandCode);
            q = q.Where(x => x.BrandCode.ToUpper() == bc);
        }
        if (!string.IsNullOrWhiteSpace(flagActive))
        {
            var fa = flagActive.Trim() == "1" ? "1" : "0";
            q = q.Where(x => x.FlagActive == fa);
        }
        // Tìm kiếm tên / văn bản tự do dùng EF.Functions.Like đã escape ký tự wildcard
        if (!string.IsNullOrWhiteSpace(partName))
        {
            var pattern = $"%{EscapeLike(T(partName))}%";
            q = q.Where(x => EF.Functions.Like(x.PartName, pattern, "\\") || EF.Functions.Like(x.PartNameFS, pattern, "\\"));
        }

        var totalAll = await db.MstParts.AsNoTracking().CountAsync();
        var totalActiveAll = await db.MstParts.AsNoTracking().CountAsync(x => x.FlagActive == InvConst.Flag.Active);
        var totalCount = await q.CountAsync();
        var items = await q.OrderBy(x => x.PartCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedCatalogResult<MstPart>
        {
            Items = items,
            TotalCount = totalCount,
            TotalAll = totalAll,
            TotalActive = totalActiveAll,
            TotalInactive = Math.Max(0, totalAll - totalActiveAll),
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<MstPart?> GetPartByCodeAsync(string? partCode)
    {
        if (string.IsNullOrWhiteSpace(partCode)) return null;
        var code = U(partCode);
        return await db.MstParts.AsNoTracking().FirstOrDefaultAsync(x => x.PartCode.ToUpper() == code);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstPart? Entity)> CreatePartAsync(MstPartSaveReq req, string actor)
    {
        var partCode = T(req.PartCode);
        if (string.IsNullOrEmpty(partCode))
            return (false, "Mã sản phẩm không được trống!", "MstPart_PartCode_Required", null);
        if (string.IsNullOrWhiteSpace(req.PartName))
            return (false, "Tên sản phẩm (TA) không được trống!", "MstPart_PartName_Required", null);
        if (string.IsNullOrWhiteSpace(req.PartNameFS))
            return (false, "Tên sản phẩm (TV) không được trống!", "MstPart_PartNameFS_Required", null);
        if (string.IsNullOrWhiteSpace(req.PartType))
            return (false, "Mã loại sản phẩm không được trống!", "MstPart_PartType_Required", null);
        if (string.IsNullOrWhiteSpace(req.PMType))
            return (false, "Mã nhóm sản phẩm không được trống!", "MstPart_PMType_Required", null);
        if (string.IsNullOrWhiteSpace(req.BrandCode))
            return (false, "Mã brand không được trống!", "MstPart_BrandCode_Required", null);
        if (string.IsNullOrWhiteSpace(req.PartUnitCodeStd))
            return (false, "Đơn vị chuẩn không được trống!", "MstPart_PartUnitCodeStd_Required", null);
        if (string.IsNullOrWhiteSpace(req.PartUnitCodeDefault))
            return (false, "Đơn vị thường dùng không được trống!", "MstPart_PartUnitCodeDefault_Required", null);

        var codeUpper = U(partCode);
        if (await db.MstParts.AnyAsync(x => x.PartCode.ToUpper() == codeUpper))
            return (false, $"Mã sản phẩm '{partCode}' đã tồn tại trong hệ thống!", "MstPart_Add_PartCodeExist", null);

        var qtyMinSt = req.QtyMinSt ?? 0;
        var qtyEffSt = req.QtyEffSt ?? 0;
        var qtyMaxSt = req.QtyMaxSt ?? 0;
        var upIn = req.UPIn ?? 0;
        var upOut = req.UPOut ?? 0;
        var qtyEffMonth = req.QtyEffMonth ?? 0;

        var rangeErr = ValidatePartRanges(qtyMinSt, qtyEffSt, qtyMaxSt, upIn, upOut, qtyEffMonth);
        if (rangeErr != null)
            return (false, rangeErr, "InvalidValue", null);

        // Guard MstPartProvider.cs:22-56: QtyMinSt <= QtyEffSt <= QtyMaxSt
        if (qtyEffSt > qtyMaxSt || qtyMinSt > qtyMaxSt || qtyMinSt > qtyEffSt)
            return (false, $"Số lượng tồn kho không hợp lệ: yêu cầu QtyMinSt ({qtyMinSt}) <= QtyEffSt ({qtyEffSt}) <= QtyMaxSt ({qtyMaxSt})!", "Mst_Part_CheckDBQty_InvalidQty", null);

        // FK active checks (MstPartManager.cs:315-375)
        var fkErr = await ValidatePartForeignKeysAsync(req.PartType, req.PMType, req.BrandCode, req.PartUnitCodeStd, req.PartUnitCodeDefault, req.WarrantyType);
        if (fkErr != null)
            return (false, fkErr.Value.Message, fkErr.Value.ErrorCode, null);

        var flagBom = NormalizeFlag(req.FlagBOM, "1");
        var flagVirtual = NormalizeFlag(req.FlagVirtual, "1");
        var flagLot = NormalizeFlag(req.FlagInputLot, "0");
        var flagSerial = NormalizeFlag(req.FlagInputSerial, "1");
        var flagActive = NormalizeFlag(req.FlagActive, "1");

        // Guard nguồn Mst_PartController.cs:66-72 — chỉ quản lý LOT hoặc Serial
        if (flagLot == "1" && flagSerial == "1")
            return (false, $"Sản phẩm '{partCode}' chỉ quản lý LOT hoặc Serial!", "MstPart_FlagInputLotSerialConflict", null);

        var ptCodeUpper = U(req.PartType);
        var ptLookup = await db.MstPartTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PartType.ToUpper() == ptCodeUpper);
        var partBarCode = string.IsNullOrWhiteSpace(req.PartBarCode) ? partCode : T(req.PartBarCode);
        if (string.IsNullOrWhiteSpace(partBarCode))
            return (false, "PartBarCode Invalid", "PartBarCode Invalid", null);

        // Guard MstPartProvider.cs:95-134: kiểm trùng PartBarCode
        var barUpper = U(partBarCode);
        if (await db.MstParts.AnyAsync(x => x.PartBarCode.ToUpper() == barUpper))
            return (false, $"Mã vạch sản phẩm '{partBarCode}' đã tồn tại ở sản phẩm khác!", "Mst_Part_CheckDBExistPartBarCode_InvalidExistPartBarCode", null);

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var entity = new MstPart
        {
            PartCode = partCode,
            PartBarCode = partBarCode,
            PartName = T(req.PartName),
            PartNameFS = T(req.PartNameFS),
            PartDesc = req.PartDesc?.Trim(),
            PartType = T(req.PartType),
            PartTypeName = !string.IsNullOrWhiteSpace(req.PartTypeName) ? T(req.PartTypeName) : (ptLookup?.PartTypeName ?? T(req.PartType)),
            PMType = T(req.PMType),
            BrandCode = T(req.BrandCode),
            PartUnitCodeStd = T(req.PartUnitCodeStd),
            PartUnitCodeDefault = T(req.PartUnitCodeDefault),
            QtyMaxSt = qtyMaxSt,
            QtyMinSt = qtyMinSt,
            QtyEffSt = qtyEffSt,
            UPIn = upIn,
            UPOut = upOut,
            FilePath = string.IsNullOrWhiteSpace(req.FilePath) ? null : req.FilePath.Trim(),
            ImagePath = string.IsNullOrWhiteSpace(req.ImagePath) ? null : req.ImagePath.Trim(),
            QtyEffMonth = qtyEffMonth,
            PartOrigin = req.PartOrigin?.Trim(),
            PartComponents = req.PartComponents?.Trim(),
            InstructionForUse = req.InstructionForUse?.Trim(),
            PartStorage = req.PartStorage?.Trim(),
            UrlMnfSequence = req.UrlMnfSequence?.Trim(),
            MnfStandard = req.MnfStandard?.Trim(),
            PartStyle = req.PartStyle?.Trim(),
            PartIntroduction = req.PartIntroduction?.Trim(),
            FlagBOM = flagBom,
            FlagVirtual = flagVirtual,
            FlagInputLot = flagLot,
            FlagInputSerial = flagSerial,
            FlagActive = flagActive,
            RemarkForEffUsed = req.RemarkForEffUsed?.Trim(),
            WarrantyType = string.IsNullOrWhiteSpace(req.WarrantyType) ? null : req.WarrantyType.Trim(),
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        };

        db.MstParts.Add(entity);
        await db.SaveChangesAsync();
        return (true, "Tạo sản phẩm thành công!", null, entity);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstPart? Entity)> PartialUpdatePartAsync(string partCode, MstPartSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(partCode))
            return (false, "Sản phẩm trống!", "MstPart_PartCode_Required", null);

        var codeUpper = U(partCode);
        var existing = await db.MstParts.FirstOrDefaultAsync(x => x.PartCode.ToUpper() == codeUpper);
        if (existing == null)
            return (false, $"Sản phẩm '{partCode}' không có trong hệ thống!", "MstPart_NotFound", null);

        var nextQtyMinSt = req.QtyMinSt ?? existing.QtyMinSt;
        var nextQtyEffSt = req.QtyEffSt ?? existing.QtyEffSt;
        var nextQtyMaxSt = req.QtyMaxSt ?? existing.QtyMaxSt;
        var nextUpIn = req.UPIn ?? existing.UPIn;
        var nextUpOut = req.UPOut ?? existing.UPOut;
        var nextQtyEffMonth = req.QtyEffMonth ?? existing.QtyEffMonth;

        var rangeErr = ValidatePartRanges(nextQtyMinSt, nextQtyEffSt, nextQtyMaxSt, nextUpIn, nextUpOut, nextQtyEffMonth);
        if (rangeErr != null)
            return (false, rangeErr, "InvalidValue", null);

        // Guard MstPartProvider.cs:22-56: QtyMinSt <= QtyEffSt <= QtyMaxSt
        if (nextQtyEffSt > nextQtyMaxSt || nextQtyMinSt > nextQtyMaxSt || nextQtyMinSt > nextQtyEffSt)
            return (false, $"Số lượng tồn kho không hợp lệ: yêu cầu QtyMinSt ({nextQtyMinSt}) <= QtyEffSt ({nextQtyEffSt}) <= QtyMaxSt ({nextQtyMaxSt})!", "Mst_Part_CheckDBQty_InvalidQty", null);

        var nextFlagLot = req.FlagInputLot != null ? NormalizeFlag(req.FlagInputLot, existing.FlagInputLot) : existing.FlagInputLot;
        var nextFlagSerial = req.FlagInputSerial != null ? NormalizeFlag(req.FlagInputSerial, existing.FlagInputSerial) : existing.FlagInputSerial;
        if (nextFlagLot == "1" && nextFlagSerial == "1")
            return (false, $"Sản phẩm '{existing.PartCode}' chỉ quản lý LOT hoặc Serial!", "MstPart_FlagInputLotSerialConflict", null);

        if (req.PartName != null && string.IsNullOrWhiteSpace(req.PartName))
            return (false, "Tên sản phẩm (TA) không được trống!", "MstPart_PartName_Required", null);
        if (req.PartNameFS != null && string.IsNullOrWhiteSpace(req.PartNameFS))
            return (false, "Tên sản phẩm (TV) không được trống!", "MstPart_PartNameFS_Required", null);
        if (req.PartBarCode != null && string.IsNullOrWhiteSpace(req.PartBarCode))
            return (false, "PartBarCode Invalid", "PartBarCode Invalid", null);

        // Guard MstPartProvider.cs:95-134: kiểm trùng PartBarCode với bản ghi khác
        if (req.PartBarCode != null)
        {
            var barUpper = U(req.PartBarCode);
            if (await db.MstParts.AnyAsync(x => x.PartBarCode.ToUpper() == barUpper && x.PartCode.ToUpper() != codeUpper))
                return (false, $"Mã vạch sản phẩm '{T(req.PartBarCode)}' đã tồn tại ở sản phẩm khác!", "Mst_Part_CheckDBExistPartBarCode_InvalidExistPartBarCode", null);
        }

        // FK active checks cho các khóa ngoại được truyền khi Update (MstPartManager.cs:656-743)
        var fkErr = await ValidatePartForeignKeysAsync(
            req.PartType,
            req.PMType,
            req.BrandCode,
            req.PartUnitCodeStd,
            req.PartUnitCodeDefault,
            req.WarrantyType,
            requireAll: false);
        if (fkErr != null)
            return (false, fkErr.Value.Message, fkErr.Value.ErrorCode, null);

        // Partial update: trường nào null thì giữ nguyên giá trị cũ (chống wipe cột)
        if (req.PartBarCode != null) existing.PartBarCode = T(req.PartBarCode);
        if (req.PartName != null) existing.PartName = T(req.PartName);
        if (req.PartNameFS != null) existing.PartNameFS = T(req.PartNameFS);
        if (req.PartDesc != null) existing.PartDesc = req.PartDesc.Trim();
        if (!string.IsNullOrWhiteSpace(req.PartType))
        {
            existing.PartType = T(req.PartType);
            var ptCodeUpper = U(req.PartType);
            var ptLookup = await db.MstPartTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PartType.ToUpper() == ptCodeUpper);
            existing.PartTypeName = !string.IsNullOrWhiteSpace(req.PartTypeName) ? T(req.PartTypeName) : (ptLookup?.PartTypeName ?? existing.PartType);
        }
        else if (req.PartTypeName != null)
        {
            existing.PartTypeName = T(req.PartTypeName);
        }
        if (!string.IsNullOrWhiteSpace(req.PMType)) existing.PMType = T(req.PMType);
        if (!string.IsNullOrWhiteSpace(req.BrandCode)) existing.BrandCode = T(req.BrandCode);
        if (!string.IsNullOrWhiteSpace(req.PartUnitCodeStd)) existing.PartUnitCodeStd = T(req.PartUnitCodeStd);
        if (!string.IsNullOrWhiteSpace(req.PartUnitCodeDefault)) existing.PartUnitCodeDefault = T(req.PartUnitCodeDefault);

        existing.QtyMinSt = nextQtyMinSt;
        existing.QtyEffSt = nextQtyEffSt;
        existing.QtyMaxSt = nextQtyMaxSt;
        existing.UPIn = nextUpIn;
        existing.UPOut = nextUpOut;
        existing.QtyEffMonth = nextQtyEffMonth;

        if (req.FilePath != null) existing.FilePath = string.IsNullOrWhiteSpace(req.FilePath) ? existing.FilePath : req.FilePath.Trim();
        if (req.ImagePath != null) existing.ImagePath = string.IsNullOrWhiteSpace(req.ImagePath) ? existing.ImagePath : req.ImagePath.Trim();
        if (req.PartOrigin != null) existing.PartOrigin = req.PartOrigin.Trim();
        if (req.PartComponents != null) existing.PartComponents = req.PartComponents.Trim();
        if (req.InstructionForUse != null) existing.InstructionForUse = req.InstructionForUse.Trim();
        if (req.PartStorage != null) existing.PartStorage = req.PartStorage.Trim();
        if (req.UrlMnfSequence != null) existing.UrlMnfSequence = req.UrlMnfSequence.Trim();
        if (req.MnfStandard != null) existing.MnfStandard = req.MnfStandard.Trim();
        if (req.PartStyle != null) existing.PartStyle = req.PartStyle.Trim();
        if (req.PartIntroduction != null) existing.PartIntroduction = req.PartIntroduction.Trim();
        if (req.RemarkForEffUsed != null) existing.RemarkForEffUsed = req.RemarkForEffUsed.Trim();
        if (req.WarrantyType != null) existing.WarrantyType = string.IsNullOrWhiteSpace(req.WarrantyType) ? null : req.WarrantyType.Trim();

        if (req.FlagBOM != null) existing.FlagBOM = NormalizeFlag(req.FlagBOM, existing.FlagBOM);
        if (req.FlagVirtual != null) existing.FlagVirtual = NormalizeFlag(req.FlagVirtual, existing.FlagVirtual);
        existing.FlagInputLot = nextFlagLot;
        existing.FlagInputSerial = nextFlagSerial;
        if (req.FlagActive != null) existing.FlagActive = NormalizeFlag(req.FlagActive, existing.FlagActive);

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        existing.LogLUDTime = nowStr;
        existing.LogLUBy = who;
        existing.UpdateBy = who;

        await db.SaveChangesAsync();
        return (true, "Cập nhật dữ liệu thành công!", null, existing);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode)> DeletePartAsync(string? partCode, string actor)
    {
        if (string.IsNullOrWhiteSpace(partCode))
            return (false, "Sản phẩm trống!", "MstPart_PartCode_Required");

        var codeUpper = U(partCode);
        var existing = await db.MstParts.FirstOrDefaultAsync(x => x.PartCode.ToUpper() == codeUpper);
        if (existing == null)
            return (false, "Sản phẩm không có trong hệ thống!", "MstPart_NotFound");

        var inUse = await db.InvBalanceSerials.AnyAsync(x => x.PartCode.ToUpper() == codeUpper)
            || await db.InvInFGDtls.AnyAsync(x => x.PartCode.ToUpper() == codeUpper)
            || await db.InvOutFGDtls.AnyAsync(x => x.PartCode.ToUpper() == codeUpper)
            || await db.InvBalances.AnyAsync(x => x.PartCode.ToUpper() == codeUpper);
        if (inUse)
            return (false, $"Không thể xóa sản phẩm '{existing.PartCode}' vì đang có phát sinh tồn kho/serial!", "MstPart_Delete_InUse");

        db.MstParts.Remove(existing);
        await db.SaveChangesAsync();
        return (true, "Xóa sản phẩm thành công!", null);
    }

    private static string? ValidatePartRanges(double qtyMinSt, double qtyEffSt, double qtyMaxSt, double upIn, double upOut, double qtyEffMonth)
    {
        if (qtyMinSt < 0 || qtyEffSt < 0 || qtyMaxSt < 0 || upIn < 0 || upOut < 0 || qtyEffMonth < 0)
            return "InvalidValue: các giá trị số lượng/đơn giá/thời hạn sử dụng phải >= 0.";
        return null;
    }

    private async Task<(string ErrorCode, string Message)?> ValidatePartForeignKeysAsync(
        string? partType, string? pmType, string? brandCode,
        string? unitStd, string? unitDefault, string? warrantyType,
        bool requireAll = true)
    {
        if (requireAll || !string.IsNullOrWhiteSpace(partType))
        {
            var pt = U(partType);
            var row = await db.MstPartTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PartType.ToUpper() == pt);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_PartType_FlagActiveNotMatch", $"Loại sản phẩm '{partType}' không tồn tại hoặc ngừng hoạt động!");
        }
        if (requireAll || !string.IsNullOrWhiteSpace(pmType))
        {
            var pm = U(pmType);
            var row = await db.MstPartMaterialTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PMType.ToUpper() == pm);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_PartMaterialType_FlagActiveNotMatch", $"Nhóm vật liệu '{pmType}' không tồn tại hoặc ngừng hoạt động!");
        }
        if (requireAll || !string.IsNullOrWhiteSpace(brandCode))
        {
            var bc = U(brandCode);
            var row = await db.MstBrands.AsNoTracking().FirstOrDefaultAsync(x => x.BrandCode.ToUpper() == bc);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_Brand_FlagActiveNotMatch", $"Thương hiệu '{brandCode}' không tồn tại hoặc ngừng hoạt động!");
        }
        if (requireAll || !string.IsNullOrWhiteSpace(unitStd))
        {
            var u = U(unitStd);
            var row = await db.MstPartUnits.AsNoTracking().FirstOrDefaultAsync(x => x.PartUnitCode.ToUpper() == u);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_PartUnit_FlagActiveNotMatch", $"Đơn vị chuẩn '{unitStd}' không tồn tại hoặc ngừng hoạt động!");
        }
        if (requireAll || !string.IsNullOrWhiteSpace(unitDefault))
        {
            var u = U(unitDefault);
            var row = await db.MstPartUnits.AsNoTracking().FirstOrDefaultAsync(x => x.PartUnitCode.ToUpper() == u);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_PartUnit_FlagActiveNotMatch", $"Đơn vị thường dùng '{unitDefault}' không tồn tại hoặc ngừng hoạt động!");
        }
        if (!string.IsNullOrWhiteSpace(warrantyType))
        {
            var wt = U(warrantyType);
            var row = await db.MstPartWarrantyTypes.AsNoTracking().FirstOrDefaultAsync(x => x.WarrantyType.ToUpper() == wt);
            if (row == null || row.FlagActive != InvConst.Flag.Active)
                return ("Mst_PartWarrantyType_FlagActiveNotMatch", $"Loại bảo hành '{warrantyType}' không tồn tại hoặc ngừng hoạt động!");
        }
        return null;
    }

    // =========================================================================
    // Mst_Dealer
    // =========================================================================

    public async Task<PagedCatalogResult<MstDealer>> SearchDealersAsync(
        string? dlCode, string? dlName, string? invCode, string? pmType,
        string? flagActive, int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var q = db.MstDealers.AsNoTracking().AsQueryable();

        // Mã / ID lọc chính xác bằng ==
        if (!string.IsNullOrWhiteSpace(dlCode))
        {
            var code = U(dlCode);
            q = q.Where(x => x.DLCode.ToUpper() == code);
        }
        if (!string.IsNullOrWhiteSpace(invCode))
        {
            var inv = U(invCode);
            q = q.Where(x => x.InvCode != null && x.InvCode.ToUpper() == inv);
        }
        if (!string.IsNullOrWhiteSpace(pmType))
        {
            var pm = U(pmType);
            q = q.Where(x => x.PMType != null && x.PMType.ToUpper() == pm);
        }
        if (!string.IsNullOrWhiteSpace(flagActive))
        {
            var fa = flagActive.Trim() == "1" ? "1" : "0";
            q = q.Where(x => x.FlagActive == fa);
        }
        // Tìm kiếm tên / ghi chú tự do bằng EF.Functions.Like đã escape wildcard
        if (!string.IsNullOrWhiteSpace(dlName))
        {
            var pattern = $"%{EscapeLike(T(dlName))}%";
            q = q.Where(x => EF.Functions.Like(x.DLName, pattern, "\\")
                || (x.Remark != null && EF.Functions.Like(x.Remark, pattern, "\\")));
        }

        var totalAll = await db.MstDealers.AsNoTracking().CountAsync();
        var totalActiveAll = await db.MstDealers.AsNoTracking().CountAsync(x => x.FlagActive == InvConst.Flag.Active);
        var totalCount = await q.CountAsync();
        var items = await q.OrderBy(x => x.DLLevel).ThenBy(x => x.DLCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedCatalogResult<MstDealer>
        {
            Items = items,
            TotalCount = totalCount,
            TotalAll = totalAll,
            TotalActive = totalActiveAll,
            TotalInactive = Math.Max(0, totalAll - totalActiveAll),
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<MstDealer?> GetDealerByCodeAsync(string? dlCode)
    {
        if (string.IsNullOrWhiteSpace(dlCode)) return null;
        var code = U(dlCode);
        return await db.MstDealers.AsNoTracking().FirstOrDefaultAsync(x => x.DLCode.ToUpper() == code);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstDealer? Entity)> CreateDealerAsync(MstDealerSaveReq req, string actor)
    {
        var dlCode = T(req.DLCode);
        if (string.IsNullOrEmpty(dlCode))
            return (false, "Mã đơn vị không được trống!", "MstDealer_DLCode_Required", null);
        if (string.IsNullOrWhiteSpace(req.DLName))
            return (false, "Tên đơn vị không được trống!", "MstDealer_DLName_Required", null);
        if (!string.IsNullOrEmpty(req.Remark) && req.Remark.Trim().Length > MaxRemarkLength)
            return (false, $"Ghi chú > {MaxRemarkLength} ký tự!", "MstDealer_Remark_MaxLength", null);

        var codeUpper = U(dlCode);
        if (await db.MstDealers.AnyAsync(x => x.DLCode.ToUpper() == codeUpper))
            return (false, $"Mã đơn vị '{dlCode}' đã tồn tại trong hệ thống!", "MstDealer_Add_DLCodeExist", null);

        var parentCode = T(req.DLCodeParent);
        if (string.Equals(parentCode, dlCode, StringComparison.OrdinalIgnoreCase))
            return (false, "Mã đơn vị cha không được trùng với chính mã đơn vị!", "MstDealer_InvalidParent", null);

        MstDealer? parent = null;
        if (!string.IsNullOrEmpty(parentCode))
        {
            var pUpper = U(parentCode);
            parent = await db.MstDealers.AsNoTracking().FirstOrDefaultAsync(x => x.DLCode.ToUpper() == pUpper);
            if (parent == null)
                return (false, $"Mã đơn vị cha '{parentCode}' không có trong hệ thống!", "MstDealer_ParentNotFound", null);
            if (parent.FlagActive != InvConst.Flag.Active)
                return (false, $"Mã đơn vị cha '{parentCode}' đã ngừng hoạt động!", "MstDealer_ParentInactive", null);
        }

        // FK active checks cho InvCode & PMType + guard 1 InvCode tối đa 1 DLCode (MstDealerProvider.cs:72-135)
        var invCode = string.IsNullOrWhiteSpace(req.InvCode) ? null : T(req.InvCode);
        if (!string.IsNullOrEmpty(invCode))
        {
            var invUpper = U(invCode);
            var inv = await db.MstInventories.AsNoTracking().FirstOrDefaultAsync(x => x.InvCode.ToUpper() == invUpper);
            if (inv == null || inv.FlagActive != InvConst.Flag.Active)
                return (false, $"Kho '{invCode}' không tồn tại hoặc ngừng hoạt động!", "Mst_Inventory_FlagActiveNotMatch", null);

            if (await db.MstDealers.AnyAsync(x => x.InvCode != null && x.InvCode.ToUpper() == invUpper))
                return (false, $"Kho '{invCode}' đã được gán cho đơn vị khác (1 kho tối đa 1 đơn vị)!", "Mst_DealerType_CheckInvCode_OneInvCodeOneDLCode", null);
        }
        var pmType = string.IsNullOrWhiteSpace(req.PMType) ? null : T(req.PMType);
        if (!string.IsNullOrEmpty(pmType))
        {
            var pmUpper = U(pmType);
            var pm = await db.MstPartMaterialTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PMType.ToUpper() == pmUpper);
            if (pm == null || pm.FlagActive != InvConst.Flag.Active)
                return (false, $"Nhóm vật liệu '{pmType}' không tồn tại hoặc ngừng hoạt động!", "Mst_PartMaterialType_FlagActiveNotMatch", null);
        }

        var flagRoot = !string.IsNullOrWhiteSpace(req.FlagRoot)
            ? NormalizeFlag(req.FlagRoot, "0")
            : (string.IsNullOrEmpty(parentCode) ? "1" : "0");

        // UpdBU() chuẩn từ MstDealerProvider.cs:30-71
        var computedBuCode = flagRoot == "1"
            ? "VGLA"
            : (string.IsNullOrWhiteSpace(parent?.DLBUCode) ? dlCode : $"{parent.DLBUCode}.{dlCode}");
        var computedPattern = $"{computedBuCode}%";
        var computedLevel = flagRoot == "1" ? 1 : (parent != null ? parent.DLLevel + 1 : 1);

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var entity = new MstDealer
        {
            DLCode = dlCode,
            DLCodeParent = flagRoot == "1" ? null : (string.IsNullOrEmpty(parentCode) ? null : parentCode),
            DLBUCode = string.IsNullOrWhiteSpace(req.DLBUCode) ? computedBuCode : T(req.DLBUCode),
            DLBUPattern = string.IsNullOrWhiteSpace(req.DLBUPattern) ? computedPattern : T(req.DLBUPattern),
            DLLevel = req.DLLevel ?? computedLevel,
            InvCode = invCode,
            DLName = T(req.DLName),
            PMType = pmType,
            FlagRoot = flagRoot,
            SkycicSiteID = string.IsNullOrWhiteSpace(req.SkycicSiteID) ? null : T(req.SkycicSiteID),
            Remark = req.Remark?.Trim(),
            FlagActive = NormalizeFlag(req.FlagActive, "1"),
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        };

        db.MstDealers.Add(entity);
        await db.SaveChangesAsync();
        await RecomputeDealerHierarchyAsync();
        return (true, "Tạo đơn vị thành công!", null, entity);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstDealer? Entity)> PartialUpdateDealerAsync(string dlCode, MstDealerSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(dlCode))
            return (false, "Mã đơn vị trống!", "MstDealer_DLCode_Required", null);

        var codeUpper = U(dlCode);
        var existing = await db.MstDealers.FirstOrDefaultAsync(x => x.DLCode.ToUpper() == codeUpper);
        if (existing == null)
            return (false, $"Mã đơn vị '{dlCode}' không có trong hệ thống!", "MstDealer_NotFound", null);

        if (req.DLName != null && string.IsNullOrWhiteSpace(req.DLName))
            return (false, "Tên đơn vị không được trống!", "MstDealer_DLName_Required", null);
        if (req.Remark != null && req.Remark.Trim().Length > MaxRemarkLength)
            return (false, $"Ghi chú > {MaxRemarkLength} ký tự!", "MstDealer_Remark_MaxLength", null);
        if (req.DLCodeParent != null && string.Equals(T(req.DLCodeParent), existing.DLCode, StringComparison.OrdinalIgnoreCase))
            return (false, "Mã đơn vị cha không được trùng với chính mã đơn vị!", "MstDealer_InvalidParent", null);

        var parentChanged = false;
        if (req.DLCodeParent != null)
        {
            var nextParent = T(req.DLCodeParent);
            if (!string.IsNullOrEmpty(nextParent))
            {
                var pUpper = U(nextParent);
                var parent = await db.MstDealers.AsNoTracking().FirstOrDefaultAsync(x => x.DLCode.ToUpper() == pUpper);
                if (parent == null)
                    return (false, $"Mã đơn vị cha '{nextParent}' không có trong hệ thống!", "MstDealer_ParentNotFound", null);
                if (parent.FlagActive != InvConst.Flag.Active)
                    return (false, $"Mã đơn vị cha '{nextParent}' đã ngừng hoạt động!", "MstDealer_ParentInactive", null);
            }
            if (!string.Equals(existing.DLCodeParent ?? "", nextParent, StringComparison.OrdinalIgnoreCase))
            {
                existing.DLCodeParent = string.IsNullOrEmpty(nextParent) ? null : nextParent;
                parentChanged = true;
            }
        }

        if (req.InvCode != null)
        {
            var nextInv = T(req.InvCode);
            if (!string.IsNullOrEmpty(nextInv))
            {
                var invUpper = U(nextInv);
                var inv = await db.MstInventories.AsNoTracking().FirstOrDefaultAsync(x => x.InvCode.ToUpper() == invUpper);
                if (inv == null || inv.FlagActive != InvConst.Flag.Active)
                    return (false, $"Kho '{nextInv}' không tồn tại hoặc ngừng hoạt động!", "Mst_Inventory_FlagActiveNotMatch", null);
                if (await db.MstDealers.AnyAsync(x => x.InvCode != null && x.InvCode.ToUpper() == invUpper && x.DLCode.ToUpper() != codeUpper))
                    return (false, $"Kho '{nextInv}' đã được gán cho đơn vị khác (1 kho tối đa 1 đơn vị)!", "Mst_DealerType_CheckInvCode_OneInvCodeOneDLCode", null);
                existing.InvCode = nextInv;
            }
            else
            {
                existing.InvCode = null;
            }
        }

        if (req.PMType != null)
        {
            var nextPm = T(req.PMType);
            if (!string.IsNullOrEmpty(nextPm))
            {
                var pmUpper = U(nextPm);
                var pm = await db.MstPartMaterialTypes.AsNoTracking().FirstOrDefaultAsync(x => x.PMType.ToUpper() == pmUpper);
                if (pm == null || pm.FlagActive != InvConst.Flag.Active)
                    return (false, $"Nhóm vật liệu '{nextPm}' không tồn tại hoặc ngừng hoạt động!", "Mst_PartMaterialType_FlagActiveNotMatch", null);
                existing.PMType = nextPm;
            }
            else
            {
                existing.PMType = null;
            }
        }

        if (req.DLBUCode != null) existing.DLBUCode = T(req.DLBUCode);
        if (req.DLBUPattern != null) existing.DLBUPattern = T(req.DLBUPattern);
        if (req.DLLevel.HasValue) existing.DLLevel = req.DLLevel.Value;
        if (req.DLName != null) existing.DLName = T(req.DLName);
        if (req.FlagRoot != null)
        {
            var nextRoot = NormalizeFlag(req.FlagRoot, existing.FlagRoot);
            if (nextRoot != existing.FlagRoot) parentChanged = true;
            existing.FlagRoot = nextRoot;
        }
        if (req.SkycicSiteID != null) existing.SkycicSiteID = T(req.SkycicSiteID);
        if (req.Remark != null) existing.Remark = req.Remark.Trim();
        if (req.FlagActive != null) existing.FlagActive = NormalizeFlag(req.FlagActive, existing.FlagActive);

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        existing.LogLUDTime = nowStr;
        existing.LogLUBy = who;
        existing.UpdateBy = who;

        await db.SaveChangesAsync();
        if (parentChanged)
            await RecomputeDealerHierarchyAsync();
        return (true, "Cập nhật dữ liệu thành công!", null, existing);
    }

    /// <summary>Port 1:1 UpdBU() từ MstDealerProvider.cs:30-71: tính lại DLBUCode, DLBUPattern, DLLevel toàn cây đơn vị (tối đa 10 cấp).</summary>
    private async Task RecomputeDealerHierarchyAsync()
    {
        var all = await db.MstDealers.ToListAsync();
        if (all.Count == 0) return;

        foreach (var root in all.Where(x => x.FlagRoot == InvConst.Flag.Active))
        {
            root.DLCodeParent = null;
            root.DLBUCode = "VGLA";
            root.DLBUPattern = "VGLA%";
            root.DLLevel = 1;
        }

        var byCode = all.ToDictionary(x => x.DLCode.ToUpperInvariant(), x => x);
        for (var depth = 0; depth < 10; depth++)
        {
            var changed = false;
            foreach (var d in all.Where(x => x.FlagRoot != InvConst.Flag.Active))
            {
                MstDealer? parent = null;
                if (!string.IsNullOrWhiteSpace(d.DLCodeParent))
                    byCode.TryGetValue(d.DLCodeParent.Trim().ToUpperInvariant(), out parent);

                var nextBu = parent != null && !string.IsNullOrWhiteSpace(parent.DLBUCode)
                    ? $"{parent.DLBUCode}.{d.DLCode}"
                    : d.DLCode;
                var nextPat = $"{nextBu}%";
                var nextLvl = parent != null ? parent.DLLevel + 1 : 1;

                if (d.DLBUCode != nextBu || d.DLBUPattern != nextPat || Math.Abs(d.DLLevel - nextLvl) > 0.0001)
                {
                    d.DLBUCode = nextBu;
                    d.DLBUPattern = nextPat;
                    d.DLLevel = nextLvl;
                    changed = true;
                }
            }
            if (!changed) break;
        }

        await db.SaveChangesAsync();
    }

    public async Task<(bool Ok, string Message, string? ErrorCode)> DeleteDealerAsync(string? dlCode, string actor)
    {
        if (string.IsNullOrWhiteSpace(dlCode))
            return (false, "Mã đơn vị trống!", "MstDealer_DLCode_Required");

        var codeUpper = U(dlCode);
        var existing = await db.MstDealers.FirstOrDefaultAsync(x => x.DLCode.ToUpper() == codeUpper);
        if (existing == null)
            return (false, "Mã đơn vị không có trong hệ thống!", "MstDealer_NotFound");

        var hasChildren = await db.MstDealers.AnyAsync(x => x.DLCodeParent != null && x.DLCodeParent.ToUpper() == codeUpper);
        if (hasChildren)
            return (false, $"Không thể xóa đơn vị '{existing.DLCode}' vì đang có đơn vị con!", "MstDealer_Delete_HasChildren");

        var inUse = await db.InvInFGs.AnyAsync(x => x.DLCode.ToUpper() == codeUpper)
            || await db.InvOutFGs.AnyAsync(x => x.DLCode.ToUpper() == codeUpper)
            || await db.InvBalanceSerials.AnyAsync(x => x.DLCode.ToUpper() == codeUpper);
        if (inUse)
            return (false, $"Không thể xóa đơn vị '{existing.DLCode}' vì đang được sử dụng trên phiếu kho/serial!", "MstDealer_Delete_InUse");

        db.MstDealers.Remove(existing);
        await db.SaveChangesAsync();
        return (true, "Xóa đơn vị thành công!", null);
    }

    public string BuildCsv<T>(IEnumerable<T> items, (string Header, Func<T, object?> Getter)[] columns)
    {
        var sb = new StringBuilder();
        sb.Append('\uFEFF');
        sb.AppendLine(string.Join(",", columns.Select(c => CsvEsc(c.Header))));
        foreach (var item in items)
            sb.AppendLine(string.Join(",", columns.Select(c => CsvEsc(c.Getter(item)?.ToString() ?? ""))));
        return sb.ToString();
    }

    private static string CsvEsc(string s)
    {
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }
}
