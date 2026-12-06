using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/AccountController.cs:
/// - Login (GET/POST): Xác thực SysUser, thiết lập cookie phiên &amp; DLCodeFolder
/// - LogOff: Đăng xuất phiên làm việc
/// - ChangePassword: Đổi mật khẩu người dùng
/// </summary>
public class AccountController(IAccountAuthService authSvc) : Controller
{
    private const string UserCookieName = "mt_user";
    private const string DlCookieName = "mt_dlcode";

    /// <summary>Hiển thị màn hình đăng nhập hệ thống (port 1:1 Views/Account/Login.cshtml).</summary>
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl;
        ViewBag.CurrentUser = Request.Cookies[UserCookieName];
        return View();
    }

    /// <summary>Xử lý đăng nhập người dùng từ bảng SysUser.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(AccountLoginReq model)
    {
        var (ok, msg, user) = await authSvc.AuthenticateAsync(model.UserName, model.Password);
        if (!ok || user == null)
        {
            TempData["Error"] = msg;
            ViewBag.ReturnUrl = string.IsNullOrWhiteSpace(model.ReturnUrl) ? "/" : model.ReturnUrl;
            return View(model);
        }

        var opts = new CookieOptions { IsEssential = true, Expires = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8) };
        Response.Cookies.Append(UserCookieName, user.Code, opts);
        Response.Cookies.Append(DlCookieName, user.DLCode ?? "", opts);

        var target = !string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl : "/";
        TempData["Success"] = $"Xin chào {user.FullName ?? user.Code}!";
        return Redirect(target);
    }

    /// <summary>Đăng xuất tài khoản khỏi hệ thống.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult LogOff()
    {
        Response.Cookies.Delete(UserCookieName);
        Response.Cookies.Delete(DlCookieName);
        TempData["Success"] = "Đã đăng xuất khỏi hệ thống.";
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Đổi mật khẩu tài khoản nội bộ.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(AccountChangePasswordReq req)
    {
        var userCode = string.IsNullOrWhiteSpace(req.UserCode) ? Request.Cookies[UserCookieName] : req.UserCode;
        var (ok, msg) = await authSvc.ChangePasswordAsync(userCode, req.NewPassword, req.ConfirmPassword);
        return Json(new { Success = ok, Title = msg });
    }
}
