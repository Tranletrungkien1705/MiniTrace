using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/InvF_InventoryOutFGController.cs:
/// - Approve (Duyệt phiếu xuất kho không mã vạch)
/// </summary>
public class InvF_InventoryOutFGController(IInventoryReportAndSerialService svc) : Controller
{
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
        return View(vm);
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
}
