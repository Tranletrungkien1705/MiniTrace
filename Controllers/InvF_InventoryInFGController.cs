using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/InvF_InventoryInFGController.cs:
/// - Create (Tạo phiếu nhập kho thành phẩm)
/// - Update / Edit (Sửa phiếu nhập kho thành phẩm — không wipe cột chưa sửa)
/// </summary>
public class InvF_InventoryInFGController(IInventoryReportAndSerialService svc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.IF_InvInFGNo = await svc.GenerateNextInvInFGNoAsync();
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.RecentDocs = await svc.ListInvInFGsAsync();
        return View(new InvFInventoryInFGVm());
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
        return View(vm);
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
