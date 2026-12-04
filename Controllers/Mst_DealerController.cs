using System.Text;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/Mst_DealerController.cs:
/// - Index (Quản lý đơn vị — danh sách, lọc, phân trang thật)
/// - DetailJson / Create / Update / Delete / Export / ExportTemplate / Import
/// </summary>
public class Mst_DealerController(IMasterCatalogService svc) : Controller
{
    private async Task LoadLookupsAsync()
    {
        ViewBag.ListDealer = await svc.GetActiveDealersAsync();
        ViewBag.ListInventory = await svc.GetInventoriesAsync();
        ViewBag.ListPartMaterialType = await svc.GetPartMaterialTypesAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? dlcode = null, string? dlname = null, string? invcode = null,
        string? pmtype = null, string? flagactive = null,
        int page = 1, int pageSize = 20)
    {
        var paged = await svc.SearchDealersAsync(dlcode, dlname, invcode, pmtype, flagactive, page, pageSize);
        await LoadLookupsAsync();
        ViewBag.DLCode = dlcode ?? "";
        ViewBag.DLName = dlname ?? "";
        ViewBag.InvCode = invcode ?? "";
        ViewBag.PMType = pmtype ?? "";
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
    public async Task<IActionResult> DetailJson(string? dlcode)
    {
        var item = await svc.GetDealerByCodeAsync(dlcode);
        if (item == null) return NotFound(new { Success = false, Title = $"Mã đơn vị '{dlcode}' không có trong hệ thống!" });
        return Json(new { Success = true, data = item });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MstDealerSaveReq model)
    {
        var (ok, msg, errCode, entity) = await svc.CreateDealerAsync(model, "minitrace");
        return Json(new
        {
            Success = ok,
            Messages = new[] { msg },
            Title = msg,
            Detail = ok ? msg : $"{errCode}: {msg}",
            errorCode = errCode,
            dlCode = entity?.DLCode,
            RedirectUrl = ok ? Url.Action("Index", "Mst_Dealer") : ""
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(MstDealerSaveReq model)
    {
        var (ok, msg, errCode, entity) = await svc.PartialUpdateDealerAsync(model.DLCode ?? "", model, "minitrace");
        return Json(new
        {
            Success = ok,
            Messages = new[] { msg },
            Title = msg,
            Detail = ok ? msg : $"{errCode}: {msg}",
            errorCode = errCode,
            dlCode = entity?.DLCode,
            RedirectUrl = ok ? Url.Action("Index", "Mst_Dealer") : ""
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? dlcode)
    {
        var (ok, msg, errCode) = await svc.DeleteDealerAsync(dlcode, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode });
    }

    [HttpGet]
    public async Task<IActionResult> Export(
        string? dlcode = null, string? dlname = null, string? invcode = null,
        string? pmtype = null, string? flagactive = null)
    {
        var paged = await svc.SearchDealersAsync(dlcode, dlname, invcode, pmtype, flagactive, 1, 200);
        var csv = svc.BuildCsv(paged.Items,
        [
            ("DLCode", x => x.DLCode),
            ("DLCodeParent", x => x.DLCodeParent),
            ("DLBUCode", x => x.DLBUCode),
            ("DLBUPattern", x => x.DLBUPattern),
            ("DLLevel", x => x.DLLevel),
            ("InvCode", x => x.InvCode),
            ("DLName", x => x.DLName),
            ("PMType", x => x.PMType),
            ("FlagRoot", x => x.FlagRoot),
            ("SkycicSiteID", x => x.SkycicSiteID),
            ("FlagActive", x => x.FlagActive),
            ("Remark", x => x.Remark),
            ("LogLUDTime", x => x.LogLUDTime),
            ("LogLUBy", x => x.LogLUBy),
            ("CreateBy", x => x.CreateBy),
            ("UpdateBy", x => x.UpdateBy)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"MstDealer_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    [HttpGet]
    public IActionResult ExportTemplate()
    {
        var sample = new[]
        {
            new MstDealer { DLCode = "DL-SAMPLE01", DLCodeParent = "HUNGYEN", DLName = "Đơn vị mẫu", InvCode = "HUNGYEN", PMType = "SV", Remark = "Ghi chú mẫu" }
        };
        var csv = svc.BuildCsv(sample,
        [
            ("DLCode", x => x.DLCode),
            ("DLCodeParent", x => x.DLCodeParent),
            ("DLName", x => x.DLName),
            ("InvCode", x => x.InvCode),
            ("PMType", x => x.PMType),
            ("Remark", x => x.Remark)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "Template_MstDealer.csv");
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

        var headers = lines[0].Split(',').Select(h => h.Trim().Trim('"')).ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<MstDealerSaveReq>();
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split(',').Select(c => c.Trim().Trim('"')).ToList();
            string Col(string name)
            {
                var idx = headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
                return idx >= 0 && idx < cols.Count ? cols[idx] : "";
            }
            var code = Col("DLCode");
            if (string.IsNullOrEmpty(code))
                return Json(new { Success = false, Messages = new[] { $"Dòng {i + 1}: Mã đơn vị không được trống!" } });
            if (!seen.Add(code))
                return Json(new { Success = false, Messages = new[] { $"Mã đơn vị '{code}' bị lặp trong file!" } });
            rows.Add(new MstDealerSaveReq
            {
                DLCode = code,
                DLCodeParent = Col("DLCodeParent"),
                DLName = Col("DLName"),
                InvCode = Col("InvCode"),
                PMType = Col("PMType"),
                Remark = Col("Remark"),
                FlagActive = "1"
            });
        }

        var added = 0;
        foreach (var r in rows)
        {
            var (ok, msg, _, _) = await svc.CreateDealerAsync(r, "import");
            if (!ok)
                return Json(new { Success = false, Messages = new[] { msg } });
            added++;
        }
        return Json(new { Success = true, Messages = new[] { $"Đã nhập dữ liệu thành công! ({added} đơn vị)" } });
    }
}
