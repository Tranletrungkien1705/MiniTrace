using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/InvF_InventoryOutFGController.cs:
/// - Create (Tạo phiếu xuất kho không mã vạch)
/// - Update / Edit (Sửa phiếu xuất kho không mã vạch — chống wipe cột)
/// - Approve / Approved (Duyệt phiếu xuất kho không mã vạch — mô hình 2 lớp tồn kho)
/// </summary>
public class InvF_InventoryOutFGController(IInventoryReportAndSerialService svc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.IF_InvOutFGNo = await svc.GenerateNextInvOutFGNoAsync();
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.RecentDocs = await svc.ListInvOutFGsAsync();
        return View("Create", new InvFInventoryOutFGVm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? model)
    {
        var payload = DeserializePayload(model);
        if (payload == null)
            return Json(new { Success = false, Title = "Phiếu xuất kho không mã vạch không hợp lệ!", Detail = "Payload trống hoặc sai định dạng JSON." });

        var (ok, msg, errCode, doc) = await svc.SaveInvOutFGAsync(
            payload.IF_InvOutFGNo, payload.InvCode, payload.PMType, InvConst.FormOutType.KhongMaVach,
            payload.Remark, payload.Details, isUpdate: false, actor: "minitrace");

        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, docNo = doc?.IF_InvOutFGNo });
    }

    [HttpGet]
    public async Task<IActionResult> Update(string? ifinvoutfgno = null)
    {
        var list = await svc.ListInvOutFGsAsync();
        ViewBag.DocList = list;
        var targetNo = string.IsNullOrWhiteSpace(ifinvoutfgno)
            ? (list.FirstOrDefault(x => x.IF_InvOutFGStatus == InvConst.DocStatus.Pending)?.IF_InvOutFGNo ?? list.FirstOrDefault()?.IF_InvOutFGNo)
            : ifinvoutfgno.Trim();

        var vm = await svc.GetInvOutFGForApproveAsync(targetNo) ?? new InvFInventoryOutFGVm();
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
            return Json(new { Success = false, Title = "Phiếu xuất kho không mã vạch không hợp lệ!", Detail = "Payload trống hoặc sai định dạng JSON." });

        var (ok, msg, errCode, doc) = await svc.SaveInvOutFGAsync(
            payload.IF_InvOutFGNo, payload.InvCode, payload.PMType, InvConst.FormOutType.KhongMaVach,
            payload.Remark, payload.Details, isUpdate: true, actor: "minitrace");

        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, docNo = doc?.IF_InvOutFGNo });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? ifinvoutfgno)
    {
        var (ok, msg, errCode) = await svc.DeleteInvOutFGAsync(ifinvoutfgno ?? "", "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode });
    }

    [HttpGet]
    public async Task<IActionResult> Approve(string? ifinvoutfgno = null)
    {
        var list = await svc.ListInvOutFGsAsync();
        ViewBag.DocList = list;
        var targetNo = string.IsNullOrWhiteSpace(ifinvoutfgno)
            ? (list.FirstOrDefault(x => x.IF_InvOutFGStatus == InvConst.DocStatus.Pending)?.IF_InvOutFGNo ?? list.FirstOrDefault()?.IF_InvOutFGNo)
            : ifinvoutfgno.Trim();

        var vm = await svc.GetInvOutFGForApproveAsync(targetNo) ?? new InvFInventoryOutFGVm();
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        return View("Approve", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approved(string? ifinvoutfgno)
    {
        var (ok, msg, errCode, doc) = await svc.ApproveInvOutFGAsync(ifinvoutfgno ?? "", "minitrace");
        return Json(new
        {
            Success = ok,
            Title = msg,
            Detail = ok ? msg : $"{errCode}: {msg}",
            errorCode = errCode,
            docNo = doc?.IF_InvOutFGNo,
            status = doc?.IF_InvOutFGStatus
        });
    }

    [HttpGet]
    public async Task<IActionResult> ExportDtl(string? ifinvoutfgno)
    {
        var vm = await svc.GetInvOutFGForApproveAsync(ifinvoutfgno);
        var rows = vm?.Details ?? [];
        var csv = svc.BuildCsv(rows,
        [
            ("Số phiếu xuất", _ => vm?.Header?.IF_InvOutFGNo ?? ""),
            ("Mã sản phẩm", x => x.PartCode),
            ("Tên sản phẩm", x => x.PartName),
            ("Số lượng", x => x.Qty),
            ("Trạng thái", x => x.StatusDtl)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"InvF_InventoryOutFGDtl_{(vm?.Header?.IF_InvOutFGNo ?? "empty")}.csv");
    }

    [HttpGet]
    public IActionResult ExportTemplate()
    {
        var sample = new[]
        {
            new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 2 }
        };
        var csv = svc.BuildCsv(sample,
        [
            ("PartCode", x => x.PartCode),
            ("Qty", x => x.Qty)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "Template_InvF_InventoryOutFG.csv");
    }

    private static InvOutFGFormPayload? DeserializePayload(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return null;
        return JsonSerializer.Deserialize<InvOutFGFormPayload>(model, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    private sealed class InvOutFGFormPayload
    {
        public string? IF_InvOutFGNo { get; set; }
        public string? InvCode { get; set; }
        public string? PMType { get; set; }
        public string? Remark { get; set; }
        public List<InvFInventoryOutFGDtlRowVm> Details { get; set; } = [];
    }
}
