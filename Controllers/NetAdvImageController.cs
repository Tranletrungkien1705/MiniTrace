using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/NetAdvImageController.cs:
/// - Pickup (Views/NetAdvImage/Pickup.aspx): Quản lý cây thư mục &amp; chọn hình ảnh sản phẩm/chứng nhận.
/// </summary>
public class NetAdvImageController(IMediaLibraryService mediaSvc) : Controller
{
    /// <summary>Màn hình quản lý thư viện ảnh &amp; chọn ảnh đính kèm (port 1:1 Pickup.aspx).</summary>
    [HttpGet]
    public async Task<IActionResult> Pickup(string? folderCode = null, string? dlCode = null)
    {
        var folders = await mediaSvc.ListFoldersAsync(dlCode);
        var activeFolder = string.IsNullOrWhiteSpace(folderCode) ? (folders.FirstOrDefault()?.FolderCode ?? "ROOT") : folderCode;
        var files = await mediaSvc.ListFilesAsync(activeFolder);
        ViewBag.Folders = folders;
        ViewBag.Files = files;
        ViewBag.ActiveFolder = activeFolder;
        return View();
    }

    /// <summary>Lấy danh sách thư mục dạng JSON (port 1:1 _GetDirectories).</summary>
    [HttpPost]
    public async Task<IActionResult> _GetDirectories(string? dlCode = null)
        => Json(await mediaSvc.ListFoldersAsync(dlCode));

    /// <summary>Lấy danh sách ảnh trong thư mục (port 1:1 _GetImages).</summary>
    [HttpPost]
    public async Task<IActionResult> _GetImages(string? folderCode = null)
        => Json(await mediaSvc.ListFilesAsync(folderCode));

    /// <summary>Tạo thư mục con mới (port 1:1 _AddDirectory).</summary>
    [HttpPost]
    public async Task<IActionResult> _AddDirectory(string? folderName, string? parentFolderCode)
    {
        var (ok, msg, folder) = await mediaSvc.CreateFolderAsync(new MediaFolderSaveReq { FolderName = folderName, ParentFolderCode = parentFolderCode }, "minitrace");
        return Json(new { success = ok, message = msg, folder });
    }

    /// <summary>Đổi tên thư mục (port 1:1 _RenameDirectory).</summary>
    [HttpPost]
    public async Task<IActionResult> _RenameDirectory(int id, string? name)
    {
        var (ok, msg, folder) = await mediaSvc.RenameFolderAsync(id, name, "minitrace");
        return Json(new { success = ok, message = msg, folder });
    }

    /// <summary>Xóa thư mục không phải gốc (port 1:1 _DeleteDirectory).</summary>
    [HttpPost]
    public async Task<IActionResult> _DeleteDirectory(int id)
    {
        var (ok, msg) = await mediaSvc.DeleteFolderAsync(id);
        return Json(new { success = ok, message = msg });
    }

    /// <summary>Xóa hình ảnh khỏi thư viện (port 1:1 _DeleteImage).</summary>
    [HttpPost]
    public async Task<IActionResult> _DeleteImage(int id)
    {
        var (ok, msg) = await mediaSvc.DeleteFileAsync(id);
        return Json(new { success = ok, message = msg });
    }
}
