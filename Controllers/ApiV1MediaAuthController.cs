using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// API JSON bổ sung cho React SPA &amp; 4 màn hình cuối (100% Coverage 2017.A.iNOS.InBrand):
/// - NetAdvImage/Pickup (/api/v1/media/*)
/// - Home/Contact (/api/v1/system/contact)
/// - Account/Login (/api/v1/auth/*)
/// - pi/Scripts (/api/v1/pi/*)
/// </summary>
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1MediaAuthController(
    IMediaLibraryService mediaSvc,
    IContactInquiryService contactSvc,
    IAccountAuthService authSvc,
    IBrandPinService pinSvc) : ControllerBase
{
    /// <summary>Người thực hiện lấy từ phiên đăng nhập; tên tự khai chỉ dùng cho lời gọi máy với máy không có phiên.</summary>
    private string Who(string? declared) => User?.Identity is { IsAuthenticated: true, Name: { Length: > 0 } name } ? name : declared ?? "api";

    private const string UserCookieName = "mt_user";
    private const string DlCookieName = "mt_dlcode";

    // =========================================================================
    // 1. MEDIA LIBRARY (port 1:1 NetAdvImage/Pickup.aspx)
    // =========================================================================

    /// <summary>Lấy danh sách thư mục quản lý tài nguyên ảnh.</summary>
    [HttpGet("media/directories")]
    public async Task<IActionResult> ListMediaDirectories([FromQuery] string? dlCode)
    {
        var folders = await mediaSvc.ListFoldersAsync(dlCode);
        return Ok(folders.Select(f => new
        {
            f.Id, f.FolderCode, f.FolderName, f.ParentFolderCode, f.DLCode, f.IsRoot, f.FlagActive, f.CreateDTime, f.CreateBy, f.UpdateBy
        }));
    }

    /// <summary>Tạo thư mục mới trong thư viện ảnh.</summary>
    [HttpPost("media/directories")]
    public async Task<IActionResult> CreateMediaDirectory([FromBody] MediaFolderSaveReq req)
    {
        var (ok, msg, folder) = await mediaSvc.CreateFolderAsync(req, Who(req.Actor));
        if (!ok || folder == null) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, item = new { folder.Id, folder.FolderCode, folder.FolderName, folder.ParentFolderCode, folder.DLCode, folder.IsRoot, folder.FlagActive, folder.CreateDTime } });
    }

    /// <summary>Đổi tên thư mục ảnh.</summary>
    [HttpPut("media/directories/{id:int}")]
    public async Task<IActionResult> RenameMediaDirectory(int id, [FromBody] MediaFolderSaveReq req)
    {
        var (ok, msg, folder) = await mediaSvc.RenameFolderAsync(id, req.FolderName, Who(req.Actor));
        if (!ok || folder == null) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, item = new { folder.Id, folder.FolderCode, folder.FolderName, folder.ParentFolderCode, folder.DLCode, folder.IsRoot } });
    }

    /// <summary>Xóa thư mục ảnh (chặn xóa thư mục gốc).</summary>
    [HttpDelete("media/directories/{id:int}")]
    public async Task<IActionResult> DeleteMediaDirectory(int id)
    {
        var (ok, msg) = await mediaSvc.DeleteFolderAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    /// <summary>Lấy danh sách tệp ảnh theo thư mục hoặc từ khóa.</summary>
    [HttpGet("media/files")]
    public async Task<IActionResult> ListMediaFiles([FromQuery] string? folderCode, [FromQuery] string? q)
    {
        var files = await mediaSvc.ListFilesAsync(folderCode, q);
        return Ok(files.Select(f => new
        {
            f.Id, f.FolderCode, f.FileName, f.Title, f.MimeType, f.SizeBytes, f.Url, f.FlagActive, f.CreateDTime, f.CreateBy
        }));
    }

    /// <summary>Tải lên / đăng ký tệp ảnh mới vào thư viện.</summary>
    [HttpPost("media/files")]
    public async Task<IActionResult> SaveMediaFile([FromBody] MediaFileSaveReq req)
    {
        var (ok, msg, file) = await mediaSvc.SaveFileAsync(req, Who(req.Actor));
        if (!ok || file == null) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, item = new { file.Id, file.FolderCode, file.FileName, file.Title, file.MimeType, file.SizeBytes, file.Url, file.FlagActive, file.CreateDTime, file.CreateBy } });
    }

    /// <summary>Upload tệp ảnh trực tiếp qua multipart/form-data (NetAdvImage/Index.aspx).</summary>
    [HttpPost("media/upload")]
    public async Task<IActionResult> UploadMediaFile(IFormFile? file, [FromForm] string? folderCode, [FromForm] string? title, [FromForm] string? actor)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { ok = false, error = "Cần chọn tệp ảnh tải lên." });
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        var base64 = Convert.ToBase64String(ms.ToArray());
        var mime = string.IsNullOrWhiteSpace(file.ContentType) ? "image/png" : file.ContentType;
        var req = new MediaFileSaveReq
        {
            FolderCode = string.IsNullOrWhiteSpace(folderCode) ? "ROOT" : folderCode.Trim(),
            FileName = file.FileName,
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
            MimeType = mime,
            SizeBytes = file.Length,
            DataBase64 = $"data:{mime};base64,{base64}",
            Actor = string.IsNullOrWhiteSpace(actor) ? "api" : actor.Trim()
        };
        var (ok, msg, saved) = await mediaSvc.SaveFileAsync(req, req.Actor);
        if (!ok || saved == null) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, item = new { saved.Id, saved.FolderCode, saved.FileName, saved.Title, saved.MimeType, saved.SizeBytes, saved.Url, saved.FlagActive, saved.CreateDTime, saved.CreateBy } });
    }

    /// <summary>Xóa tệp ảnh khỏi thư viện.</summary>
    [HttpDelete("media/files/{id:int}")]
    public async Task<IActionResult> DeleteMediaFile(int id)
    {
        var (ok, msg) = await mediaSvc.DeleteFileAsync(id);
        return ok ? Ok(new { ok, msg }) : NotFound(new { ok, error = msg });
    }

    // =========================================================================
    // 2. CONTACT & SUPPORT (port 1:1 Home/Contact.cshtml)
    // =========================================================================

    /// <summary>Lấy thông tin liên hệ chính thức và danh sách yêu cầu hỗ trợ gần đây.</summary>
    [HttpGet("system/contact")]
    public async Task<IActionResult> GetContactInfo([FromQuery] string? q)
    {
        var inquiries = await contactSvc.ListInquiriesAsync(q);
        return Ok(new
        {
            company = "Công ty Cổ phần Thương mại Viglacera · Nền tảng iNOS InBrand",
            address = "Tầng 16-17 Tòa nhà Viglacera, Số 1 Đại lộ Thăng Long, Nam Từ Liêm, Hà Nội",
            hotline = "1900 6888 · (024) 3553 6666",
            supportEmail = "support@vinacore.vn",
            marketingEmail = "brand@viglacera.vn",
            workingHours = "Thứ 2 - Thứ 7 (08:00 - 17:30)",
            inquiries = inquiries.Select(i => new
            {
                i.Id, i.TicketNo, i.FullName, i.Email, i.PhoneNo, i.Company, i.Subject, i.Message, i.Status, i.CreatedAt
            })
        });
    }

    /// <summary>Gửi phiếu yêu cầu liên hệ hỗ trợ mới.</summary>
    [HttpPost("system/contact")]
    public async Task<IActionResult> SubmitContact([FromBody] ContactInquiryReq req)
    {
        var actor = req.Actor
            ?? (User.Identity?.IsAuthenticated == true
                ? User.FindFirstValue("preferred_username") ?? User.Identity?.Name
                : null)
            ?? "guest";
        var (ok, msg, inquiry) = await contactSvc.SubmitInquiryAsync(req, actor);
        if (!ok || inquiry == null) return BadRequest(new { ok, error = msg });
        return Ok(new
        {
            ok, msg,
            item = new { inquiry.Id, inquiry.TicketNo, inquiry.FullName, inquiry.Email, inquiry.PhoneNo, inquiry.Company, inquiry.Subject, inquiry.Message, inquiry.Status, inquiry.CreatedAt }
        });
    }

    // =========================================================================
    // 3. ACCOUNT LOGIN & SESSION (port 1:1 Account/Login.cshtml)
    // =========================================================================

    /// <summary>Lấy thông tin người dùng hiện tại từ principal đã xác thực (cookie ký số hoặc JWT).</summary>
    [HttpGet("auth/me")]
    public async Task<IActionResult> AuthMe()
    {
        if (User.Identity?.IsAuthenticated != true)
            return Ok(new { authenticated = false, user = (object?)null });

        var code = User.FindFirstValue("preferred_username")
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(code))
            return Ok(new { authenticated = false, user = (object?)null });

        var user = await authSvc.GetByCodeAsync(code);
        if (user == null || !user.Enable || user.Lockout)
            return Ok(new { authenticated = false, user = (object?)null });

        return Ok(new
        {
            authenticated = true,
            user = new { user.Id, user.Code, user.FullName, user.Email, user.PhoneNo, user.DLCode, user.UserType, user.SysAdmin, user.Language }
        });
    }

    /// <summary>Đăng nhập tài khoản nội bộ SysUser và cấp cookie phiên đã ký số.</summary>
    [HttpPost("auth/login")]
    public async Task<IActionResult> AuthLogin([FromBody] AccountLoginReq req)
    {
        // Production: MiniSSO (PKCE) là luồng duy nhất; đăng nhập cục bộ chỉ bật khi ALLOW_LOCAL_LOGIN=true.
        if (!string.Equals(Environment.GetEnvironmentVariable("ALLOW_LOCAL_LOGIN"), "true", StringComparison.OrdinalIgnoreCase))
            return StatusCode(StatusCodes.Status403Forbidden, new { ok = false, error = "Đăng nhập cục bộ đã bị tắt. Vui lòng đăng nhập qua MiniSSO." });

        var (ok, msg, user) = await authSvc.AuthenticateAsync(req.UserName, req.Password);
        if (!ok || user == null) return Unauthorized(new { ok = false, error = msg });

        var opts = new CookieOptions { HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax, Path = "/", Expires = req.RememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8) };
        string[] roles = ["QA/QC"];
        var db = HttpContext?.RequestServices?.GetService<AppDbContext>();
        if (db is not null)
        {
            roles = await TraceActorAuth.ResolveRolesForUserAsync(db, user);
        }
        if (!TraceActorAuth.IssueCookie(Response, user.Code, user.Email, user.FullName, roles, req.RememberMe))
            return Unauthorized(new { ok = false, error = TraceActorAuth.MissingKeyMessage });
        Response.Cookies.Delete(UserCookieName);
        Response.Cookies.Append(DlCookieName, user.DLCode ?? "", opts);

        return Ok(new
        {
            ok = true, msg,
            roles,
            user = new { user.Id, user.Code, user.FullName, user.Email, user.PhoneNo, user.DLCode, user.UserType, user.SysAdmin, user.Language, roles }
        });
    }

    /// <summary>Đăng xuất phiên người dùng hiện tại.</summary>
    [HttpPost("auth/logout")]
    public IActionResult AuthLogout()
    {
        Response.Cookies.Delete(UserCookieName);
        Response.Cookies.Delete(DlCookieName);
        TraceActorAuth.ClearCookie(Response);
        return Ok(new { ok = true, msg = "Đã đăng xuất khỏi phiên làm việc." });
    }

    /// <summary>Đổi mật khẩu tài khoản hiện tại.</summary>
    [Authorize]
    [HttpPost("auth/change-password")]
    public async Task<IActionResult> AuthChangePassword([FromBody] AccountChangePasswordReq req)
    {
        var code = User.FindFirstValue("preferred_username")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.Identity?.Name
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? User.FindFirstValue("email");
        if (string.IsNullOrWhiteSpace(code))
            return Unauthorized(new { ok = false, error = "Chưa xác thực người dùng hợp lệ." });

        var (ok, msg) = await authSvc.ChangePasswordAsync(code, req.CurrentPassword, req.NewPassword, req.ConfirmPassword);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    // =========================================================================
    // 4. BRAND POSITIONING PIN & WARRANTY SCRIPTS (port 1:1 pi/Scripts.cshtml)
    // =========================================================================

    /// <summary>Kiểm tra mã Serial và mã PIN bí mật trước khi kích hoạt bảo hành.</summary>
    [HttpPost("pi/check-pin")]
    public async Task<IActionResult> CheckPin([FromBody] CheckPinReq req)
    {
        var res = await pinSvc.CheckPinAsync(req.SerialOrCode, req.Pin);
        if (!res.Success) return BadRequest(new { ok = false, error = res.Message });
        return Ok(new
        {
            ok = true,
            msg = res.Message,
            warrantydatestart = res.WarrantyDateStart,
            flagpromotion = res.FlagPromotion,
            serialNoActual = res.SerialNoActual,
            partCode = res.PartCode,
            partName = res.PartName
        });
    }

    /// <summary>Kích hoạt bảo hành điện tử theo PIN, lưu telemetry IP/UTC/GPS và trả trạng thái khuyến mãi.</summary>
    [HttpPost("pi/activate-pin")]
    public async Task<IActionResult> ActivatePin([FromBody] ActivatePinReq req)
    {
        var res = await pinSvc.ActivatePinAsync(req);
        if (!res.Success || res.Log == null)
            return BadRequest(new { ok = false, error = res.Message, prizeStampStatus = res.PrizeStampStatus });

        return Ok(new
        {
            ok = true,
            msg = res.Message,
            prizeStampStatus = res.PrizeStampStatus,
            warrantyResult = res.WarrantyResult,
            log = new
            {
                res.Log.Id, res.Log.SerialNo_Actual, res.Log.PartCode, res.Log.CustomerName,
                res.Log.CustomerPhoneNo, res.Log.CustomerAddress, res.Log.IPAddress, res.Log.IPLocation,
                res.Log.MapLatitude, res.Log.MapLongitude, res.Log.UTCOffset, res.Log.PrizeStampStatus,
                res.Log.WarrantyResult, res.Log.ActivatedAt
            }
        });
    }

    /// <summary>Lịch sử các lượt kích hoạt bảo hành điện tử bằng mã PIN.</summary>
    [HttpGet("pi/activations")]
    public async Task<IActionResult> ListPinActivations([FromQuery] string? q)
    {
        var list = await pinSvc.ListActivationsAsync(q);
        return Ok(list.Select(x => new
        {
            x.Id, x.SerialNo_Actual, x.PartCode, x.CustomerName, x.CustomerPhoneNo, x.CustomerAddress,
            x.IPAddress, x.IPLocation, x.MapLatitude, x.MapLongitude, x.UTCOffset,
            x.PrizeStampStatus, x.WarrantyResult, x.ActivatedAt
        }));
    }
}
