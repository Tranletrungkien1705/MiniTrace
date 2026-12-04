using System.Text;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/Mst_PartController.cs:
/// - Index (Danh sách sản phẩm + lọc + phân trang thật)
/// - Create (Thêm mới sản phẩm + upload file/ảnh + guard LOT/Serial)
/// - Update (Cập nhật sản phẩm — partial update giữ cột không sửa)
/// - Detail (Chi tiết sản phẩm read-only)
/// - Delete / Export / ExportTemplate / Import
/// </summary>
public class Mst_PartController(IMasterCatalogService svc, IWebHostEnvironment env) : Controller
{
    private static readonly HashSet<string> AllowedFileExt = new(StringComparer.OrdinalIgnoreCase)
    {
        "doc", "docx", "xls", "xlsx", "ppt", "pps", "ppsx", "pptx", "mdb", "pdf", "psd",
        "gif", "jpg", "jpeg", "png", "bmp", "rar", "zip", "html", "htm", "xml"
    };
    private static readonly HashSet<string> AllowedImageExt = new(StringComparer.OrdinalIgnoreCase)
    {
        "gif", "jpg", "jpeg", "png", "bmp"
    };
    private const long MaxFileUploadSize = 10 * 1024 * 1024;
    private const long MaxImageUploadSize = 5 * 1024 * 1024;

    private async Task LoadLookupsAsync()
    {
        ViewBag.ListPartType = await svc.GetPartTypesAsync();
        ViewBag.ListPartUnit = await svc.GetPartUnitsAsync();
        ViewBag.ListPartMaterialType = await svc.GetPartMaterialTypesAsync();
        ViewBag.ListMstBrand = await svc.GetBrandsAsync();
        ViewBag.ListMstPartWarrantyType = await svc.GetWarrantyTypesAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? partcode = null, string? partname = null, string? parttype = null,
        string? pmtype = null, string? brandcode = null, string? flagactive = null,
        int page = 1, int pageSize = 20)
    {
        var paged = await svc.SearchPartsAsync(partcode, partname, parttype, pmtype, brandcode, flagactive, page, pageSize);
        await LoadLookupsAsync();
        ViewBag.PartCode = partcode ?? "";
        ViewBag.PartName = partname ?? "";
        ViewBag.PartType = parttype ?? "";
        ViewBag.PMType = pmtype ?? "";
        ViewBag.BrandCode = brandcode ?? "";
        ViewBag.FlagActive = flagactive ?? "";
        ViewBag.Page = paged.Page;
        ViewBag.PageSize = paged.PageSize;
        ViewBag.TotalCount = paged.TotalCount;
        ViewBag.TotalPages = paged.TotalPages;
        ViewBag.TotalRow = paged.TotalAll;
        ViewBag.TotalRowActive = paged.TotalActive;
        ViewBag.TotalRowInactive = paged.TotalInactive;
        return View("Index", paged.Items);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadLookupsAsync();
        return View("Create", new MstPart());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MstPartSaveReq model, IFormFile? file, IFormFile? fileImage)
    {
        var (fileErr, filePath, imagePath) = await SaveUploadedFilesAsync(file, fileImage);
        if (fileErr != null)
            return Json(new { Success = false, Messages = new[] { fileErr }, Detail = fileErr });

        if (filePath != null) model.FilePath = filePath;
        if (imagePath != null) model.ImagePath = imagePath;

        var (ok, msg, errCode, entity) = await svc.CreatePartAsync(model, "minitrace");
        return Json(new
        {
            Success = ok,
            Messages = new[] { msg },
            Title = msg,
            Detail = ok ? msg : $"{errCode}: {msg}",
            errorCode = errCode,
            partCode = entity?.PartCode,
            RedirectUrl = ok ? Url.Action("Index", "Mst_Part") : ""
        });
    }

    [HttpGet]
    public async Task<IActionResult> Update(string? partcode = null)
    {
        await LoadLookupsAsync();
        var item = await svc.GetPartByCodeAsync(partcode);
        ViewBag.NotFoundCode = string.IsNullOrWhiteSpace(partcode) || item != null ? null : partcode;
        return View("Update", item ?? new MstPart { PartCode = partcode ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(MstPartSaveReq model, IFormFile? file, IFormFile? fileImage)
    {
        var (fileErr, filePath, imagePath) = await SaveUploadedFilesAsync(file, fileImage);
        if (fileErr != null)
            return Json(new { Success = false, Messages = new[] { fileErr }, Detail = fileErr });

        if (filePath != null) model.FilePath = filePath;
        if (imagePath != null) model.ImagePath = imagePath;

        var (ok, msg, errCode, entity) = await svc.PartialUpdatePartAsync(model.PartCode ?? "", model, "minitrace");
        return Json(new
        {
            Success = ok,
            Messages = new[] { msg },
            Title = msg,
            Detail = ok ? msg : $"{errCode}: {msg}",
            errorCode = errCode,
            partCode = entity?.PartCode,
            RedirectUrl = ok ? Url.Action("Index", "Mst_Part") : ""
        });
    }

    [HttpGet]
    public async Task<IActionResult> Detail(string? partcode = null)
    {
        await LoadLookupsAsync();
        var item = await svc.GetPartByCodeAsync(partcode);
        ViewBag.NotFoundCode = string.IsNullOrWhiteSpace(partcode) || item != null ? null : partcode;
        return View("Detail", item ?? new MstPart { PartCode = partcode ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? partcode)
    {
        var (ok, msg, errCode) = await svc.DeletePartAsync(partcode, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode });
    }

    [HttpGet]
    public async Task<IActionResult> Export(
        string? partcode = null, string? partname = null, string? parttype = null,
        string? pmtype = null, string? brandcode = null, string? flagactive = null)
    {
        var paged = await svc.SearchPartsAsync(partcode, partname, parttype, pmtype, brandcode, flagactive, 1, 200);
        var csv = svc.BuildCsv(paged.Items,
        [
            ("PartCode", x => x.PartCode),
            ("PartBarCode", x => x.PartBarCode),
            ("PartName", x => x.PartName),
            ("PartNameFS", x => x.PartNameFS),
            ("PartType", x => x.PartType),
            ("PMType", x => x.PMType),
            ("BrandCode", x => x.BrandCode),
            ("WarrantyType", x => x.WarrantyType),
            ("PartUnitCodeStd", x => x.PartUnitCodeStd),
            ("PartUnitCodeDefault", x => x.PartUnitCodeDefault),
            ("QtyMinSt", x => x.QtyMinSt),
            ("QtyEffSt", x => x.QtyEffSt),
            ("QtyMaxSt", x => x.QtyMaxSt),
            ("UPIn", x => x.UPIn),
            ("UPOut", x => x.UPOut),
            ("FilePath", x => x.FilePath),
            ("ImagePath", x => x.ImagePath),
            ("FlagBOM", x => x.FlagBOM),
            ("FlagVirtual", x => x.FlagVirtual),
            ("FlagInputLot", x => x.FlagInputLot),
            ("FlagInputSerial", x => x.FlagInputSerial),
            ("QtyEffMonth", x => x.QtyEffMonth),
            ("RemarkForEffUsed", x => x.RemarkForEffUsed),
            ("PartOrigin", x => x.PartOrigin),
            ("PartDesc", x => x.PartDesc),
            ("PartComponents", x => x.PartComponents),
            ("InstructionForUse", x => x.InstructionForUse),
            ("PartStorage", x => x.PartStorage),
            ("UrlMnfSequence", x => x.UrlMnfSequence),
            ("PartIntroduction", x => x.PartIntroduction),
            ("MnfStandard", x => x.MnfStandard),
            ("PartStyle", x => x.PartStyle),
            ("FlagActive", x => x.FlagActive)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"MstPart_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    [HttpGet]
    public IActionResult ExportTemplate()
    {
        var sample = new[]
        {
            new MstPart
            {
                PartCode = "SV-SAMPLE01", PartBarCode = "SV-SAMPLE01", PartName = "Sample Product EN",
                PartNameFS = "Sản phẩm mẫu TV", PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                WarrantyType = "A30", PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO",
                QtyMinSt = 10, QtyEffSt = 50, QtyMaxSt = 200, UPIn = 100000, UPOut = 150000, QtyEffMonth = 24
            }
        };
        var csv = svc.BuildCsv(sample,
        [
            ("PartCode", x => x.PartCode),
            ("PartName", x => x.PartName),
            ("PartNameFS", x => x.PartNameFS),
            ("PartType", x => x.PartType),
            ("PMType", x => x.PMType),
            ("BrandCode", x => x.BrandCode),
            ("PartUnitCodeStd", x => x.PartUnitCodeStd),
            ("PartUnitCodeDefault", x => x.PartUnitCodeDefault),
            ("QtyMinSt", x => x.QtyMinSt),
            ("QtyEffSt", x => x.QtyEffSt),
            ("QtyMaxSt", x => x.QtyMaxSt),
            ("UPIn", x => x.UPIn),
            ("UPOut", x => x.UPOut),
            ("QtyEffMonth", x => x.QtyEffMonth),
            ("WarrantyType", x => x.WarrantyType)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "Template_MstPart.csv");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return Json(new { Success = false, Messages = new[] { "Chưa chọn file CSV import!" } });

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        var content = await reader.ReadToEndAsync();
        var lines = content.TrimStart('\uFEFF').Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
            return Json(new { Success = false, Messages = new[] { "File import không có dữ liệu!" } });

        var headers = ParseCsvRow(lines[0]).Select(h => h.Trim()).ToList();
        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<MstPartSaveReq>();
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = ParseCsvRow(lines[i]);
            if (cols.Count == 0) continue;
            string Col(string name)
            {
                var idx = headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
                return idx >= 0 && idx < cols.Count ? cols[idx].Trim() : "";
            }
            double Num(string name) => double.TryParse(Col(name), out var v) ? v : 0;

            var code = Col("PartCode");
            if (string.IsNullOrEmpty(code))
                return Json(new { Success = false, Messages = new[] { $"Dòng {i + 1}: Mã sản phẩm không được trống!" } });
            if (!seenCodes.Add(code))
                return Json(new { Success = false, Messages = new[] { $"Mã sản phẩm '{code}' bị lặp trong file!" } });

            rows.Add(new MstPartSaveReq
            {
                PartCode = code,
                PartBarCode = Col("PartBarCode"),
                PartName = Col("PartName"),
                PartNameFS = Col("PartNameFS"),
                PartType = Col("PartType"),
                PMType = Col("PMType"),
                BrandCode = Col("BrandCode"),
                WarrantyType = Col("WarrantyType"),
                PartUnitCodeStd = Col("PartUnitCodeStd"),
                PartUnitCodeDefault = Col("PartUnitCodeDefault"),
                QtyMinSt = Num("QtyMinSt"),
                QtyEffSt = Num("QtyEffSt"),
                QtyMaxSt = Num("QtyMaxSt"),
                UPIn = Num("UPIn"),
                UPOut = Num("UPOut"),
                QtyEffMonth = Num("QtyEffMonth"),
                FlagBOM = "1",
                FlagVirtual = "1",
                FlagInputLot = "0",
                FlagInputSerial = "1",
                FlagActive = "1"
            });
        }

        var added = 0;
        foreach (var r in rows)
        {
            var (ok, msg, _, _) = await svc.CreatePartAsync(r, "import");
            if (!ok)
                return Json(new { Success = false, Messages = new[] { msg } });
            added++;
        }
        return Json(new { Success = true, Messages = new[] { $"Đã nhập dữ liệu thành công! ({added} sản phẩm)" } });
    }

    private async Task<(string? Error, string? FilePath, string? ImagePath)> SaveUploadedFilesAsync(IFormFile? file, IFormFile? fileImage)
    {
        string? filePath = null;
        string? imagePath = null;
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
        var webRoot = string.IsNullOrWhiteSpace(env.WebRootPath) ? Path.Combine(env.ContentRootPath, "wwwroot") : env.WebRootPath;

        if (file != null && file.Length > 0)
        {
            var ext = Path.GetExtension(file.FileName)?.TrimStart('.').ToLowerInvariant() ?? "";
            if (!AllowedFileExt.Contains(ext))
                return ("File đính kèm không thuộc các định dạng cho phép!", null, null);
            if (file.Length > MaxFileUploadSize)
                return ("File đính kèm có dung lượng vượt quá 10MB!", null, null);
            var safeName = Path.GetFileName(file.FileName);
            var relDir = $"/uploads/MstPart/{stamp}-f";
            var absDir = Path.Combine(webRoot, "uploads", "MstPart", $"{stamp}-f");
            Directory.CreateDirectory(absDir);
            await using var fs = System.IO.File.Create(Path.Combine(absDir, safeName));
            await file.CopyToAsync(fs);
            filePath = $"{relDir}/{safeName}";
        }
        if (fileImage != null && fileImage.Length > 0)
        {
            var ext = Path.GetExtension(fileImage.FileName)?.TrimStart('.').ToLowerInvariant() ?? "";
            if (!AllowedImageExt.Contains(ext))
                return ("File ảnh đại diện không thuộc các định dạng: gif | jpg | jpeg | png | bmp", null, null);
            if (fileImage.Length > MaxImageUploadSize)
                return ("File ảnh đại diện có dung lượng vượt quá 5MB!", null, null);
            var safeName = Path.GetFileName(fileImage.FileName);
            var relDir = $"/uploads/MstPart/{stamp}-i";
            var absDir = Path.Combine(webRoot, "uploads", "MstPart", $"{stamp}-i");
            Directory.CreateDirectory(absDir);
            await using var fs = System.IO.File.Create(Path.Combine(absDir, safeName));
            await fileImage.CopyToAsync(fs);
            imagePath = $"{relDir}/{safeName}";
        }
        return (null, filePath, imagePath);
    }

    private static List<string> ParseCsvRow(string line)
    {
        var result = new List<string>();
        var cur = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else cur.Append(c);
            }
            else
            {
                if (c == '"') inQuotes = true;
                else if (c == ',') { result.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
        }
        result.Add(cur.ToString());
        return result;
    }
}
