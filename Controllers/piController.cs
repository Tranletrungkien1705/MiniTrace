using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.Web.BrandPositioning/Controllers/piController.cs:
/// - ShowPopupKhuyenmai / Search_GetNotifyForSearch (Thông báo khuyến mãi Mst_NotifyForSearch khi quét tem)
/// </summary>
public class piController(ISystemAndGeoService sysSvc) : Controller
{
    [HttpGet]
    public IActionResult Index(string? qr = null)
        => string.IsNullOrWhiteSpace(qr) ? Redirect("/Trace") : Redirect($"/Trace?code={Uri.EscapeDataString(qr)}");

    [HttpGet]
    public async Task<IActionResult> ShowPopupKhuyenmai(
        string? prizeStampStatus = null,
        string? stampResult = null,
        string? winningPrizeMessage = null,
        bool includeInactive = false,
        bool partial = false)
    {
        var list = await sysSvc.ListNotificationsAsync(activeOnly: !includeInactive);
        ViewBag.ListMst_NotifyForSearch = list;
        ViewBag.PrizeStampStatus = prizeStampStatus ?? "";
        ViewBag.StampResult = stampResult ?? "";
        ViewBag.WinningPrizeMessage = winningPrizeMessage ?? "";
        ViewBag.IncludeInactive = includeInactive;
        ViewBag.IsPartial = partial;
        return partial ? PartialView("ShowPopupKhuyenmai", list) : View("ShowPopupKhuyenmai", list);
    }

    [HttpPost]
    public async Task<IActionResult> Search_GetNotifyForSearch(string? prizeStampStatus = null, string? stampResult = null, string? winningPrizeMessage = null)
    {
        var list = await sysSvc.ListNotificationsAsync(activeOnly: true);
        ViewBag.ListMst_NotifyForSearch = list;
        ViewBag.PrizeStampStatus = prizeStampStatus ?? "";
        ViewBag.StampResult = stampResult ?? "";
        ViewBag.WinningPrizeMessage = winningPrizeMessage ?? "";
        ViewBag.IsPartial = true;
        return PartialView("ShowPopupKhuyenmai", list);
    }
}
