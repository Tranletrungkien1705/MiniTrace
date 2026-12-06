using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.Web.BrandPositioning/Controllers/piController.cs:
/// - ShowPopupKhuyenmai / Search_GetNotifyForSearch (Thông báo khuyến mãi Mst_NotifyForSearch khi quét tem)
/// - Scripts / PINChecked / ActivePIN (Xác thực PIN &amp; kích hoạt bảo hành điện tử)
/// </summary>
public class piController(ISystemAndGeoService sysSvc, IBrandPinService pinSvc) : Controller
{
    [HttpGet]
    public IActionResult Index(string? qr = null)
        => string.IsNullOrWhiteSpace(qr) ? Redirect("/Trace") : Redirect($"/Trace?code={Uri.EscapeDataString(qr)}");

    /// <summary>Port 1:1 Views/pi/Scripts.cshtml — Trang kiểm tra mã PIN &amp; kích hoạt bảo hành điện tử kèm telemetry IP/UTC/GPS.</summary>
    [HttpGet]
    public async Task<IActionResult> Scripts(string? serial = null)
    {
        ViewBag.Serial = serial ?? "";
        ViewBag.Activations = await pinSvc.ListActivationsAsync();
        return View();
    }

    /// <summary>Kiểm tra tính hợp lệ của Serial và mã PIN bí mật (port 1:1 piController.PINChecked).</summary>
    [HttpPost]
    public async Task<IActionResult> PINChecked(string? serial, string? pinkeyin)
    {
        var res = await pinSvc.CheckPinAsync(serial, pinkeyin);
        return Json(new
        {
            Success = res.Success,
            Message = res.Message,
            warrantydatestart = res.WarrantyDateStart ?? "",
            flagpromotion = res.FlagPromotion,
            serialNoActual = res.SerialNoActual,
            partCode = res.PartCode,
            partName = res.PartName
        });
    }

    /// <summary>Kích hoạt bảo hành điện tử theo mã PIN &amp; lưu tọa độ/IP/khách hàng (port 1:1 piController.ActivePIN).</summary>
    [HttpPost]
    public async Task<IActionResult> ActivePIN([FromForm] ActivatePinReq req)
    {
        var res = await pinSvc.ActivatePinAsync(req);
        return Json(new
        {
            Success = res.Success,
            Detail = res.Message,
            PrizeStampStatus = res.PrizeStampStatus,
            MessagesServer = res.WarrantyResult
        });
    }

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
