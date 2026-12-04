using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/InvF_InventoryInFGController.cs:
/// - Index (Quản lý kho thành phẩm — danh sách, lọc 5 tiêu chí, duyệt, xóa, xuất CSV)
/// - Create (Tạo phiếu nhập kho thành phẩm + Xuất mẫu CSV / Nhập CSV)
/// - Update / Edit (Sửa phiếu nhập kho thành phẩm — không wipe cột chưa sửa + Xuất CSV)
/// - ImportExcel (Nhập Excel / CSV chi tiết phiếu nhập kho thành phẩm)
/// </summary>
public class InvF_InventoryInFGController(IInventoryReportAndSerialService svc, ISystemAndGeoService sysSvc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? ifinvinfgno = null, string? partcode = null,
        string? fromdate = null, string? todate = null, string? tt = null,
        int page = 1, int pageSize = 20)
    {
        var paged = await svc.SearchInvInFGsPagedAsync(ifinvinfgno, partcode, fromdate, todate, tt, page, pageSize);
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.IF_InvInFGNo = ifinvinfgno ?? "";
        ViewBag.PartCode = partcode ?? "";
        ViewBag.FromDate = fromdate ?? "";
        ViewBag.ToDate = todate ?? "";
        ViewBag.IF_InvInFGStatus = tt ?? "";
        ViewBag.Page = paged.Page;
        ViewBag.PageSize = paged.PageSize;
        ViewBag.TotalCount = paged.TotalCount;
        ViewBag.TotalPages = paged.TotalPages;
        return View("Index", paged.Items);
    }

    [HttpGet]
    public async Task<IActionResult> DetailJson(string? ifinvinfgno)
    {
        var vm = await svc.GetInvInFGAsync(ifinvinfgno);
        if (vm == null) return NotFound(new { Success = false, Title = "Không tìm thấy phiếu nhập." });
        return Json(new { Success = true, header = vm.Header, details = vm.Details });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.IF_InvInFGNo = await svc.GenerateNextInvInFGNoAsync();
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.RecentDocs = await svc.ListInvInFGsAsync();
        return View("Create", new InvFInventoryInFGVm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? model)
    {
        var payload = DeserializePayload(model);
        if (payload == null)
            return Json(new { Success = false, Title = "Phiếu nhập kho thành phẩm không hợp lệ!", Detail = "Payload trống hoặc sai định dạng JSON." });

        var (ok, msg, errCode, doc) = await svc.SaveInvInFGAsync(
            payload.IF_InvInFGNo, payload.InvCode, payload.PMType, InvConst.FormInType.Manual,
            payload.Remark, payload.Details, isUpdate: false, actor: "minitrace");

        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, docNo = doc?.IF_InvInFGNo });
    }

    [HttpGet]
    public async Task<IActionResult> Update(string? ifinvinfgno = null)
    {
        var list = await svc.ListInvInFGsAsync();
        ViewBag.DocList = list;
        var targetNo = string.IsNullOrWhiteSpace(ifinvinfgno)
            ? (list.FirstOrDefault(x => x.IF_InvInFGStatus == InvConst.DocStatus.Pending)?.IF_InvInFGNo ?? list.FirstOrDefault()?.IF_InvInFGNo)
            : ifinvinfgno.Trim();

        var vm = await svc.GetInvInFGAsync(targetNo) ?? new InvFInventoryInFGVm();
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        return View("Update", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string? model)
    {
        var payload = DeserializePayload(model);
        if (payload == null)
            return Json(new { Success = false, Title = "Phiếu nhập kho thành phẩm không hợp lệ!", Detail = "Payload trống hoặc sai định dạng JSON." });

        var (ok, msg, errCode, doc) = await svc.SaveInvInFGAsync(
            payload.IF_InvInFGNo, payload.InvCode, payload.PMType, null,
            payload.Remark, payload.Details, isUpdate: true, actor: "minitrace");

        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, docNo = doc?.IF_InvInFGNo });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(string? ifinvinfgno)
    {
        var (ok, msg, errCode, doc) = await svc.ApproveInvInFGAsync(ifinvinfgno ?? "", "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, docNo = doc?.IF_InvInFGNo });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? ifinvinfgno)
    {
        var (ok, msg, errCode) = await svc.DeleteInvInFGAsync(ifinvinfgno ?? "", "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode });
    }

    [HttpGet]
    public async Task<IActionResult> Export(
        string? ifinvinfgno = null, string? partcode = null,
        string? fromdate = null, string? todate = null, string? tt = null)
    {
        var rows = await svc.SearchInvInFGsAsync(ifinvinfgno, partcode, fromdate, todate, tt);
        var csv = svc.BuildCsv(rows,
        [
            ("Số phiếu nhập", x => x.IF_InvInFGNo),
            ("Kho", x => x.InvCode),
            ("Hình thức", x => x.FormInType),
            ("PMType", x => x.PMType),
            ("Người nhập phiếu", x => x.CreateBy ?? x.CreateBySv),
            ("Ngày tạo phiếu", x => x.CreateDTimeSv),
            ("Trạng thái", x => x.IF_InvInFGStatus),
            ("Diễn giải", x => x.Remark)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"InvF_InventoryInFG_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> ExportDtl(string? ifinvinfgno)
    {
        var vm = await svc.GetInvInFGAsync(ifinvinfgno);
        var rows = vm?.Details ?? [];
        var csv = svc.BuildCsv(rows,
        [
            ("Số phiếu nhập", _ => vm?.Header?.IF_InvInFGNo ?? ""),
            ("Mã sản phẩm", x => x.PartCode),
            ("Tên sản phẩm", x => x.PartName),
            ("Số lượng", x => x.Qty),
            ("Ngày sản xuất", x => x.ProductionDate)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"InvF_InventoryInFGDtl_{(vm?.Header?.IF_InvInFGNo ?? "empty")}.csv");
    }

    [HttpGet]
    public IActionResult ExportTemplate()
    {
        var sample = new[]
        {
            new InvFInventoryInFGDtlRowVm { PartCode = "SU-C108", Qty = 10, ProductionDate = DateTime.Now.ToString("yyyy-MM-dd") }
        };
        var csv = svc.BuildCsv(sample,
        [
            ("PartCode", x => x.PartCode),
            ("Qty", x => x.Qty),
            ("ProductionDate", x => x.ProductionDate)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "Template_InvF_InventoryInFG.csv");
    }

    [HttpGet]
    public async Task<IActionResult> ImportExcel(string? ifinvinfgno = null, string? disabled = null, string? isEdit = null, bool partial = false)
    {
        ViewBag.Disabled = disabled ?? "";
        ViewBag.IsEdit = isEdit ?? "";
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.IsPartial = partial;
        if (!string.IsNullOrWhiteSpace(ifinvinfgno))
        {
            var vm = await svc.GetInvInFGAsync(ifinvinfgno);
            if (vm != null)
            {
                var rows = vm.Details.Select((d, idx) => new InvInFGImportRowVm
                {
                    Idx = idx, PartCode = d.PartCode, PartName = d.PartName, Qty = d.Qty, ProductionDate = d.ProductionDate, IsValid = true
                }).ToList();
                ViewBag.IF_InvInFGNo = vm.Header.IF_InvInFGNo;
                return partial ? PartialView("ImportExcel", rows) : View("ImportExcel", rows);
            }
        }
        return partial ? PartialView("ImportExcel", new List<InvInFGImportRowVm>()) : View("ImportExcel", new List<InvInFGImportRowVm>());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportExcel(IFormFile? file, string? rawCsv, string? disabled = null, string? isEdit = null)
    {
        Stream? stream = file != null && file.Length > 0 ? file.OpenReadStream() : null;
        var (ok, msg, errCode, rows) = await sysSvc.ParseInvInFGImportAsync(stream, file?.FileName, rawCsv);
        if (stream != null) await stream.DisposeAsync();
        ViewBag.Disabled = disabled ?? "";
        ViewBag.IsEdit = isEdit ?? "";
        ViewBag.RawCsv = rawCsv ?? "";
        ViewBag.ImportSuccess = ok;
        ViewBag.ImportMessage = msg;
        ViewBag.ImportErrorCode = errCode ?? "";
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.IsPartial = false;
        return View("ImportExcel", rows);
    }

    private static InvInFGFormPayload? DeserializePayload(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return null;
        return JsonSerializer.Deserialize<InvInFGFormPayload>(model, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    private sealed class InvInFGFormPayload
    {
        public string? IF_InvInFGNo { get; set; }
        public string? InvCode { get; set; }
        public string? PMType { get; set; }
        public string? Remark { get; set; }
        public List<InvFInventoryInFGDtlRowVm> Details { get; set; } = [];
    }
}
