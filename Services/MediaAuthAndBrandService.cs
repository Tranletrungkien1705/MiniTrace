using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using VinaCore.Core.Media;

namespace MiniTrace.Services;

/// <summary>
/// Giao diện quản lý thư viện ảnh &amp; thư mục đính kèm — port 1:1 NetAdvImageController (Pickup.aspx).
/// </summary>
public interface IMediaLibraryService
{
    /// <summary>Lấy cây/danh sách thư mục đang hoạt động theo mã đơn vị.</summary>
    Task<List<NetAdvMediaFolder>> ListFoldersAsync(string? dlCode = null);
    /// <summary>Tạo thư mục mới dưới thư mục cha (tự sinh mã duy nhất nếu trùng).</summary>
    Task<(bool Ok, string Message, NetAdvMediaFolder? Folder)> CreateFolderAsync(MediaFolderSaveReq req, string actor);
    /// <summary>Đổi tên thư mục (chặn đổi tên thư mục gốc).</summary>
    Task<(bool Ok, string Message, NetAdvMediaFolder? Folder)> RenameFolderAsync(int id, string? newName, string actor);
    /// <summary>Xóa thư mục (chặn xóa thư mục gốc) cùng các tệp bên trong.</summary>
    Task<(bool Ok, string Message)> DeleteFolderAsync(int id);
    /// <summary>Liệt kê các tệp ảnh trong thư mục hoặc tìm kiếm theo tên.</summary>
    Task<List<NetAdvMediaFile>> ListFilesAsync(string? folderCode = null, string? q = null);
    /// <summary>Lưu mới hoặc cập nhật tệp ảnh vào thư viện (kiểm tra phần mở rộng hợp lệ).</summary>
    Task<(bool Ok, string Message, NetAdvMediaFile? File)> SaveFileAsync(MediaFileSaveReq req, string actor);
    /// <summary>Xóa tệp ảnh khỏi thư viện theo Id.</summary>
    Task<(bool Ok, string Message)> DeleteFileAsync(int id);
}

/// <summary>
/// Giao diện tiếp nhận &amp; tra cứu yêu cầu liên hệ hỗ trợ — port 1:1 HomeController.Contact (Contact.cshtml).
/// </summary>
public interface IContactInquiryService
{
    /// <summary>Lấy thông tin liên hệ chính thức của hệ thống và danh sách phiếu hỗ trợ gần nhất.</summary>
    Task<List<HomeContactInquiry>> ListInquiriesAsync(string? q = null);
    /// <summary>Gửi phiếu yêu cầu hỗ trợ / liên hệ mới.</summary>
    Task<(bool Ok, string Message, HomeContactInquiry? Inquiry)> SubmitInquiryAsync(ContactInquiryReq req, string actor);
}

/// <summary>
/// Giao diện xác thực tài khoản nội bộ — port 1:1 AccountController (Login.cshtml).
/// </summary>
public interface IAccountAuthService
{
    /// <summary>Xác thực tên đăng nhập và mật khẩu trên bảng SysUser.</summary>
    Task<(bool Ok, string Message, SysUser? User)> AuthenticateAsync(string? userName, string? password);
    /// <summary>Tra cứu thông tin tài khoản theo mã người dùng đang đăng nhập.</summary>
    Task<SysUser?> GetByCodeAsync(string? userCode);
    /// <summary>Đổi mật khẩu tài khoản theo mã người dùng.</summary>
    Task<(bool Ok, string Message)> ChangePasswordAsync(string? userCode, string? newPassword, string? confirmPassword);
    /// <summary>Đổi mật khẩu tài khoản có xác thực mật khẩu hiện tại.</summary>
    Task<(bool Ok, string Message)> ChangePasswordAsync(string? userCode, string? currentPassword, string? newPassword, string? confirmPassword);
}

/// <summary>
/// Giao diện xác thực mã PIN &amp; kích hoạt bảo hành điện tử — port 1:1 piController + Views/pi/Scripts.cshtml.
/// </summary>
public interface IBrandPinService
{
    /// <summary>Kiểm tra tính hợp lệ của Serial và mã PIN bí mật (PINChecked).</summary>
    Task<(bool Success, string Message, string? WarrantyDateStart, string FlagPromotion, string? SerialNoActual, string? PartCode, string? PartName)> CheckPinAsync(string? serialOrCode, string? pin);
    /// <summary>Kích hoạt bảo hành điện tử và lưu nhật ký GPS/IP/khách hàng (ActivePIN).</summary>
    Task<(bool Success, string Message, string PrizeStampStatus, string WarrantyResult, InvWarrantyActivationLog? Log)> ActivatePinAsync(ActivatePinReq req);
    /// <summary>Danh sách lịch sử kích hoạt bảo hành điện tử.</summary>
    Task<List<InvWarrantyActivationLog>> ListActivationsAsync(string? q = null);
}

/// <summary>
/// Dịch vụ quản lý thư viện ảnh NetAdvImage — port 1:1 Pickup.aspx (Neon Postgres &amp; SQLite safe).
/// </summary>
public class MediaLibraryService(AppDbContext db) : IMediaLibraryService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".gif", ".jpg", ".jpeg", ".png", ".bmp", ".svg", ".webp", ".pdf", ".doc", ".docx", ".xls", ".xlsx"
    };

    /// <inheritdoc />
    public async Task<List<NetAdvMediaFolder>> ListFoldersAsync(string? dlCode = null)
    {
        var query = db.NetAdvMediaFolders.AsNoTracking().Where(f => f.FlagActive == InvConst.Flag.Active);
        if (!string.IsNullOrWhiteSpace(dlCode))
        {
            var upper = dlCode.Trim().ToUpperInvariant();
            query = query.Where(f => f.DLCode == null || f.DLCode == "" || f.DLCode.ToUpper() == upper);
        }
        return await query.AsNoTracking().OrderByDescending(f => f.IsRoot).ThenBy(f => f.FolderName).ToListAsync();
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message, NetAdvMediaFolder? Folder)> CreateFolderAsync(MediaFolderSaveReq req, string actor)
    {
        var baseName = string.IsNullOrWhiteSpace(req.FolderName) ? "New Folder" : req.FolderName.Trim();
        var parentCode = string.IsNullOrWhiteSpace(req.ParentFolderCode) ? "ROOT" : req.ParentFolderCode.Trim().ToUpperInvariant();
        var existingNames = await db.NetAdvMediaFolders.AsNoTracking()
            .Where(f => (f.ParentFolderCode ?? "") == parentCode)
            .Select(f => f.FolderName)
            .ToListAsync();

        var finalName = baseName;
        var counter = 1;
        while (existingNames.Contains(finalName, StringComparer.OrdinalIgnoreCase))
        {
            counter++;
            finalName = $"{baseName} ({counter})";
        }

        var code = $"FLD_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var folder = new NetAdvMediaFolder
        {
            FolderCode = code,
            FolderName = finalName,
            ParentFolderCode = parentCode,
            DLCode = string.IsNullOrWhiteSpace(req.DLCode) ? InvConst.DefaultDlCode : req.DLCode.Trim().ToUpperInvariant(),
            IsRoot = false,
            FlagActive = InvConst.Flag.Active,
            CreateBy = who,
            UpdateBy = who
        };
        db.NetAdvMediaFolders.Add(folder);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo thư mục \"{folder.FolderName}\".", folder);
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message, NetAdvMediaFolder? Folder)> RenameFolderAsync(int id, string? newName, string actor)
    {
        var folder = await db.NetAdvMediaFolders.FirstOrDefaultAsync(f => f.Id == id);
        if (folder == null) return (false, "Không tìm thấy thư mục.", null);
        if (folder.IsRoot) return (false, "Không thể đổi tên thư mục gốc.", null);
        if (string.IsNullOrWhiteSpace(newName)) return (false, "Tên thư mục không được để trống.", null);

        folder.FolderName = newName.Trim();
        folder.UpdateBy = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        await db.SaveChangesAsync();
        return (true, $"Đã đổi tên thư mục thành \"{folder.FolderName}\".", folder);
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message)> DeleteFolderAsync(int id)
    {
        var folder = await db.NetAdvMediaFolders.FirstOrDefaultAsync(f => f.Id == id);
        if (folder == null) return (false, "Không tìm thấy thư mục.");
        if (folder.IsRoot) return (false, "Không thể xóa thư mục gốc.");

        var files = await db.NetAdvMediaFiles.Where(f => f.FolderCode == folder.FolderCode).ToListAsync();
        var children = await db.NetAdvMediaFolders.Where(f => f.ParentFolderCode == folder.FolderCode).ToListAsync();
        db.NetAdvMediaFiles.RemoveRange(files);
        db.NetAdvMediaFolders.RemoveRange(children);
        db.NetAdvMediaFolders.Remove(folder);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa thư mục \"{folder.FolderName}\".");
    }

    /// <inheritdoc />
    public async Task<List<NetAdvMediaFile>> ListFilesAsync(string? folderCode = null, string? q = null)
    {
        var query = db.NetAdvMediaFiles.AsNoTracking().Where(f => f.FlagActive == InvConst.Flag.Active);
        if (!string.IsNullOrWhiteSpace(folderCode))
        {
            var fc = folderCode.Trim().ToUpperInvariant();
            query = query.Where(f => f.FolderCode.ToUpper() == fc);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(f => EF.Functions.Like(f.FileName, pat) || (f.Title != null && EF.Functions.Like(f.Title, pat)));
        }
        return await query.AsNoTracking().OrderByDescending(f => f.Id).Take(200).ToListAsync();
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message, NetAdvMediaFile? File)> SaveFileAsync(MediaFileSaveReq req, string actor)
    {
        var fileName = (req.FileName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(fileName))
        {
            if (!string.IsNullOrWhiteSpace(req.Url))
                fileName = Path.GetFileName(req.Url.Split('?')[0]);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = $"image_{DateTime.Now:yyyyMMddHHmmss}.png";
        }
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) && string.IsNullOrWhiteSpace(req.Url))
            return (false, "Tệp tải lên phải có phần mở rộng hợp lệ (.png, .jpg, .svg, .pdf...).", null);
        if (!string.IsNullOrWhiteSpace(ext) && !AllowedExtensions.Contains(ext))
            return (false, $"Định dạng '{ext}' không nằm trong danh sách cho phép của NetAdvImage.", null);

        var folderCode = string.IsNullOrWhiteSpace(req.FolderCode) ? "ROOT" : req.FolderCode.Trim().ToUpperInvariant();
        if (!await db.NetAdvMediaFolders.AnyAsync(f => f.FolderCode.ToUpper() == folderCode))
            folderCode = "ROOT";

        var url = (req.Url ?? "").Trim();
        var mime = string.IsNullOrWhiteSpace(req.MimeType) ? "image/png" : req.MimeType.Trim();
        var storedB64 = req.DataBase64;

        if (string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(req.DataBase64))
        {
            var rawB64 = req.DataBase64.Trim();
            var comma = rawB64.IndexOf(',');
            if (rawB64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            {
                var headerMime = rawB64[5..comma].Split(';')[0].Trim();
                if (!string.IsNullOrWhiteSpace(headerMime)) mime = headerMime;
                rawB64 = rawB64[(comma + 1)..];
            }
            try
            {
                var decoded = Convert.FromBase64String(rawB64);
                var r2 = await CloudflareR2EdgeUploader.TryUploadAsync(decoded, fileName, mime, "minitrace", folderCode);
                if (r2.Ok && !string.IsNullOrWhiteSpace(r2.Url))
                {
                    url = r2.Url;
                    storedB64 = null; // Đã đẩy lên Cloudflare R2 Free — không lưu blob phình DB
                }
            }
            catch (Exception ex)
            {
                // Giữ nguyên DataBase64 fallback bên dưới
                Console.Error.WriteLine($"[MiniTrace.Media] R2 upload fallback to DataBase64 for '{fileName}': {ex.GetType().Name}: {ex.Message}");
            }
            if (string.IsNullOrWhiteSpace(url))
                url = req.DataBase64.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                    ? req.DataBase64
                    : $"data:{mime};base64,{req.DataBase64}";
        }
        if (string.IsNullOrWhiteSpace(url))
            return (false, "Cần cung cấp URL hình ảnh hoặc nội dung tệp tải lên.", null);

        var file = new NetAdvMediaFile
        {
            FolderCode = folderCode,
            FileName = fileName,
            Title = string.IsNullOrWhiteSpace(req.Title) ? Path.GetFileNameWithoutExtension(fileName) : req.Title.Trim(),
            MimeType = mime,
            SizeBytes = req.SizeBytes > 0 ? req.SizeBytes : url.Length,
            Url = url,
            DataBase64 = storedB64,
            FlagActive = InvConst.Flag.Active,
            CreateBy = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim()
        };
        db.NetAdvMediaFiles.Add(file);
        await db.SaveChangesAsync();
        return (true, $"Đã lưu tệp \"{file.FileName}\" vào thư mục {folderCode}.", file);
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message)> DeleteFileAsync(int id)
    {
        var file = await db.NetAdvMediaFiles.FirstOrDefaultAsync(f => f.Id == id);
        if (file == null) return (false, "Không tìm thấy tệp hình ảnh.");
        if (CloudflareR2EdgeUploader.IsCloudflareR2Url(file.Url))
            await CloudflareR2EdgeUploader.TryDeleteAsync(file.Url);
        db.NetAdvMediaFiles.Remove(file);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa tệp \"{file.FileName}\".");
    }
}

/// <summary>
/// Dịch vụ tiếp nhận liên hệ hỗ trợ doanh nghiệp — port 1:1 Home/Contact.cshtml.
/// </summary>
public class ContactInquiryService(AppDbContext db) : IContactInquiryService
{
    /// <inheritdoc />
    public async Task<List<HomeContactInquiry>> ListInquiriesAsync(string? q = null)
    {
        var query = db.HomeContactInquiries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(x =>
                EF.Functions.Like(x.TicketNo, pat) ||
                EF.Functions.Like(x.FullName, pat) ||
                EF.Functions.Like(x.Subject, pat));
        }
        return await query.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync();
    }

    /// <inheritdoc />
    public async Task<(bool Ok, string Message, HomeContactInquiry? Inquiry)> SubmitInquiryAsync(ContactInquiryReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(req.FullName))
            return (false, "Vui lòng nhập họ và tên người liên hệ.", null);
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
            return (false, "Vui lòng nhập địa chỉ email hợp lệ.", null);
        if (string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.Message))
            return (false, "Vui lòng nhập tiêu đề và nội dung yêu cầu.", null);

        var inquiry = new HomeContactInquiry
        {
            TicketNo = $"CSKH-{DateTime.Now:yyMMddHHmmss}",
            FullName = req.FullName.Trim(),
            Email = req.Email.Trim(),
            PhoneNo = req.PhoneNo?.Trim(),
            Company = req.Company?.Trim(),
            Subject = req.Subject.Trim(),
            Message = req.Message.Trim(),
            Status = "NEW",
            CreateBy = string.IsNullOrWhiteSpace(actor) ? req.Email.Trim() : actor.Trim()
        };
        db.HomeContactInquiries.Add(inquiry);
        await db.SaveChangesAsync();
        return (true, $"Đã tiếp nhận yêu cầu hỗ trợ mã {inquiry.TicketNo}.", inquiry);
    }
}

/// <summary>
/// Dịch vụ xác thực tài khoản nội bộ trên bảng SysUser — port 1:1 AccountController (Login.cshtml).
/// </summary>
public class AccountAuthService(AppDbContext db) : IAccountAuthService
{
    private const string KienGlobalAdminHash = "$vc-pbkdf2$100000$dmt3FRiboRNLqInIf3DoQA==$9iK5MFY5fVp5ijxPSMGfmzbCkmu4T6NnndvYyV2fAsY=";

    private static readonly VinaCore.Core.Security.VinaGlobalAdminRoster GlobalAdmins = new([
        new VinaCore.Core.Security.VinaGlobalAdminSeed("kientlt59@mmail.com", "Kien Global Admin", "Admin", KienGlobalAdminHash),
        new VinaCore.Core.Security.VinaGlobalAdminSeed("kientlt59@gmail.com", "Kien Admin (Gmail)", "Admin", KienGlobalAdminHash),
        new VinaCore.Core.Security.VinaGlobalAdminSeed("tltkien1705@gmail.com", "Kien TLT Global Admin", "Admin", "$vc-pbkdf2$100000$7f+lIswwrlQSOJ29Z4qb1Q==$F2PooihFUYRrc3FhqMsR3CMWtNHMjmro5KoXe/G3vh4="),
        new VinaCore.Core.Security.VinaGlobalAdminSeed("vun75584@gmail.com", "Vu Global Admin", "Admin", "$vc-pbkdf2$100000$aBaMAZw+zARi86K1UDM4Yg==$qLqtZLSSePYqA6TWGAGtUgmIKKTlfmaZwwY4VpR9W2w=")
    ]);

    /// <inheritdoc />
    public async Task<(bool Ok, string Message, SysUser? User)> AuthenticateAsync(string? userName, string? password)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
            return (false, "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu!", null);

        var globalAdmin = GlobalAdmins.Authenticate(userName.Trim(), password.Trim());
        if (globalAdmin is not null)
        {
            var adminUser = new SysUser
            {
                Code = globalAdmin.Email,
                FullName = globalAdmin.FullName,
                Email = globalAdmin.Email,
                UserType = "ADMIN",
                SysAdmin = true,
                Enable = true,
                Lockout = false
            };
            return (true, "Đăng nhập hệ thống thành công!", adminUser);
        }

        var codeUpper = userName.Trim().ToUpperInvariant();
        var user = await db.SysUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Code.ToUpper() == codeUpper);
        if (user == null)
            return (false, "Tên đăng nhập hoặc mật khẩu không hợp lệ!", null);
        if (!user.Enable)
            return (false, $"Tài khoản '{user.Code}' đã ngừng hoạt động.", null);
        if (user.Lockout)
            return (false, $"Tài khoản '{user.Code}' đang bị khóa tạm thời.", null);

        var storedPass = user.Password ?? "";
        var passwordOk = storedPass.StartsWith(VinaCore.Core.Security.VinaPasswordHash.SchemePrefix, StringComparison.Ordinal)
            ? VinaCore.Core.Security.VinaPasswordHash.VerifyPassword(password.Trim(), storedPass)
            : string.Equals(storedPass, password.Trim(), StringComparison.Ordinal);
        if (!passwordOk)
            return (false, "Tên đăng nhập hoặc mật khẩu không hợp lệ!", null);

        return (true, "Đăng nhập hệ thống thành công!", user);
    }

    /// <inheritdoc />
    public async Task<SysUser?> GetByCodeAsync(string? userCode)
    {
        if (string.IsNullOrWhiteSpace(userCode)) return null;
        var codeUpper = userCode.Trim().ToUpperInvariant();
        return await db.SysUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Code.ToUpper() == codeUpper);
    }

    /// <inheritdoc />
    public Task<(bool Ok, string Message)> ChangePasswordAsync(string? userCode, string? newPassword, string? confirmPassword)
        => ChangePasswordCoreAsync(userCode, currentPassword: null, requireCurrentPassword: false, newPassword, confirmPassword);

    /// <inheritdoc />
    public Task<(bool Ok, string Message)> ChangePasswordAsync(string? userCode, string? currentPassword, string? newPassword, string? confirmPassword)
        => ChangePasswordCoreAsync(userCode, currentPassword, requireCurrentPassword: true, newPassword, confirmPassword);

    private async Task<(bool Ok, string Message)> ChangePasswordCoreAsync(
        string? userCode,
        string? currentPassword,
        bool requireCurrentPassword,
        string? newPassword,
        string? confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(userCode))
            return (false, "Chưa xác định tài khoản đang đăng nhập!");
        if (requireCurrentPassword && string.IsNullOrWhiteSpace(currentPassword))
            return (false, "Vui lòng nhập mật khẩu hiện tại!");
        if (string.IsNullOrWhiteSpace(newPassword))
            return (false, "Mật khẩu mới trống!");
        if (string.IsNullOrWhiteSpace(confirmPassword))
            return (false, "Nhập lại mật khẩu mới trống!");
        if (!string.Equals(newPassword.Trim(), confirmPassword.Trim(), StringComparison.Ordinal))
            return (false, "Nhập lại mật khẩu mới không đúng, vui lòng nhập lại!");

        var codeUpper = userCode.Trim().ToUpperInvariant();
        var user = await db.SysUsers.FirstOrDefaultAsync(u => u.Code.ToUpper() == codeUpper);
        if (user == null) return (false, "Không tìm thấy người dùng trong hệ thống!");

        if (requireCurrentPassword)
        {
            var storedPass = user.Password ?? "";
            var currentOk = storedPass.StartsWith(VinaCore.Core.Security.VinaPasswordHash.SchemePrefix, StringComparison.Ordinal)
                ? VinaCore.Core.Security.VinaPasswordHash.VerifyPassword(currentPassword!.Trim(), storedPass)
                : !string.IsNullOrEmpty(storedPass) && string.Equals(storedPass, currentPassword!.Trim(), StringComparison.Ordinal);
            if (!currentOk)
                return (false, "Mật khẩu hiện tại không đúng!");
        }

        user.Password = VinaCore.Core.Security.VinaPasswordHash.HashPassword(newPassword.Trim());
        user.UpdateBy = user.Code;
        user.LogLUBy = user.Code;
        user.LogLUDTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        await db.SaveChangesAsync();
        return (true, "Thay đổi mật khẩu thành công!");
    }
}

/// <summary>
/// Dịch vụ xác thực PIN &amp; kích hoạt bảo hành điện tử — port 1:1 piController + Views/pi/Scripts.cshtml.
/// </summary>
public class BrandPinService(AppDbContext db) : IBrandPinService
{
    private static readonly Regex VnPhoneRegex = new(@"^\+?(?:0|84)\d{8,10}$", RegexOptions.Compiled);

    private async Task<InvInventoryBalanceSerial?> FindSerialAsync(string serialOrCode)
    {
        var raw = serialOrCode.Trim();
        var upper = raw.ToUpperInvariant();
        var direct = await db.InvBalanceSerials.FirstOrDefaultAsync(s =>
            s.SerialNo_Actual.ToUpper() == upper || s.SerialNo.ToUpper() == upper);
        if (direct != null) return direct;

        var withPrefix = (InvConst.PrefixSerial + raw).ToUpperInvariant();
        return await db.InvBalanceSerials.FirstOrDefaultAsync(s => s.SerialNo_Actual.ToUpper() == withPrefix);
    }

    /// <inheritdoc />
    public async Task<(bool Success, string Message, string? WarrantyDateStart, string FlagPromotion, string? SerialNoActual, string? PartCode, string? PartName)> CheckPinAsync(
        string? serialOrCode, string? pin)
    {
        if (string.IsNullOrWhiteSpace(serialOrCode) || string.IsNullOrWhiteSpace(pin))
            return (false, "Vui lòng nhập đầy đủ mã Serial và mã PIN bí mật.", null, "0", null, null, null);

        var serial = await FindSerialAsync(serialOrCode);
        if (serial == null)
            return (false, "Không tìm thấy mã tem Serial trong kho xác thực.", null, "0", null, null, null);

        if (!string.Equals((serial.SecretNo ?? "").Trim(), pin.Trim(), StringComparison.OrdinalIgnoreCase))
            return (false, "Mã PIN bí mật không khớp với tem sản phẩm.", null, "0", serial.SerialNo_Actual, serial.PartCode, null);

        var part = await db.MstParts.AsNoTracking().FirstOrDefaultAsync(p => p.PartCode == serial.PartCode);
        var hasActivePromo = await db.MstNotifyForSearches.AsNoTracking().AnyAsync(n => n.FlagActive == InvConst.Flag.Active);
        var flagPromo = hasActivePromo ? "1" : "0";
        var msg = string.IsNullOrWhiteSpace(serial.WarrantyDateStart)
            ? "Mã PIN hợp lệ! Tem chưa kích hoạt bảo hành lần đầu."
            : $"Mã PIN hợp lệ! Tem đã kích hoạt bảo hành vào ngày {serial.WarrantyDateStart}.";

        return (true, msg, serial.WarrantyDateStart ?? "", flagPromo, serial.SerialNo_Actual, serial.PartCode, part?.PartName);
    }

    /// <inheritdoc />
    public async Task<(bool Success, string Message, string PrizeStampStatus, string WarrantyResult, InvWarrantyActivationLog? Log)> ActivatePinAsync(ActivatePinReq req)
    {
        if (string.IsNullOrWhiteSpace(req.SerialOrCode) || string.IsNullOrWhiteSpace(req.Pin))
            return (false, "Cần nhập mã Serial và mã PIN để kích hoạt bảo hành.", InvConst.ClientPrizeStampStatus.Failed, "", null);
        if (string.IsNullOrWhiteSpace(req.CustomerName))
            return (false, "Vui lòng nhập họ tên khách hàng.", InvConst.ClientPrizeStampStatus.Failed, "", null);
        if (string.IsNullOrWhiteSpace(req.CustomerPhoneNo) || !VnPhoneRegex.IsMatch(req.CustomerPhoneNo.Trim()) || req.CustomerPhoneNo.Trim().Length < 10)
            return (false, "Số điện thoại khách hàng không hợp lệ (định dạng Việt Nam >= 10 số).", InvConst.ClientPrizeStampStatus.Failed, "", null);

        var serial = await FindSerialAsync(req.SerialOrCode);
        if (serial == null || !string.Equals((serial.SecretNo ?? "").Trim(), req.Pin.Trim(), StringComparison.OrdinalIgnoreCase))
            return (false, "Mã Serial hoặc mã PIN bí mật không chính xác.", InvConst.ClientPrizeStampStatus.Failed, "", null);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var firstTime = string.IsNullOrWhiteSpace(serial.WarrantyDateStart);
        if (firstTime)
        {
            serial.WarrantyDateStart = now.ToString("yyyy-MM-dd");
            serial.LUDTime = nowStr;
            serial.LUBy = req.CustomerPhoneNo.Trim();
            serial.LogLUDTime = nowStr;
            serial.LogLUBy = req.Actor ?? "pi-scripts";
            serial.UpdateDTime = now;
        }

        var part = await db.MstParts.AsNoTracking().FirstOrDefaultAsync(p => p.PartCode == serial.PartCode);
        var hasPromo = await db.MstNotifyForSearches.AsNoTracking().AnyAsync(n => n.FlagActive == InvConst.Flag.Active);
        var prizeStatus = firstTime
            ? (hasPromo ? InvConst.ClientPrizeStampStatus.Success : InvConst.ClientPrizeStampStatus.Ok)
            : InvConst.ClientPrizeStampStatus.Zero1;

        var warrantyMonths = part?.QtyEffMonth > 0 ? (int)part.QtyEffMonth : 24;
        var warrantyResult = firstTime
            ? $"Kích hoạt bảo hành thành công sản phẩm {part?.PartName ?? serial.PartCode} (hạn {warrantyMonths} tháng từ {serial.WarrantyDateStart}). Cảm ơn Quý khách {req.CustomerName.Trim()}!"
            : $"Tem {serial.SerialNo_Actual} đã được kích hoạt trước đó vào {serial.WarrantyDateStart}.";

        var log = new InvWarrantyActivationLog
        {
            SerialNo_Actual = serial.SerialNo_Actual,
            SecretNo = req.Pin.Trim(),
            PartCode = serial.PartCode,
            CustomerName = req.CustomerName.Trim(),
            CustomerPhoneNo = req.CustomerPhoneNo.Trim(),
            CustomerAddress = req.CustomerAddress?.Trim(),
            IPAddress = req.IPAddress?.Trim(),
            IPLocation = req.IPLocation?.Trim(),
            MapLatitude = req.MapLatitude?.Trim(),
            MapLongitude = req.MapLongitude?.Trim(),
            UTCOffset = req.UTCOffset?.Trim(),
            PrizeStampStatus = prizeStatus,
            WarrantyResult = warrantyResult,
            ActivatedAt = now,
            CreateBy = string.IsNullOrWhiteSpace(req.Actor) ? "pi-scripts" : req.Actor.Trim()
        };
        db.InvWarrantyActivationLogs.Add(log);
        await db.SaveChangesAsync();
        return (true, warrantyResult, prizeStatus, warrantyResult, log);
    }

    /// <inheritdoc />
    public async Task<List<InvWarrantyActivationLog>> ListActivationsAsync(string? q = null)
    {
        var query = db.InvWarrantyActivationLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(x =>
                EF.Functions.Like(x.SerialNo_Actual, pat) ||
                EF.Functions.Like(x.CustomerName, pat) ||
                EF.Functions.Like(x.CustomerPhoneNo, pat) ||
                (x.PartCode != null && EF.Functions.Like(x.PartCode, pat)));
        }
        return await query.AsNoTracking().OrderByDescending(x => x.ActivatedAt).Take(100).ToListAsync();
    }
}
