using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/SysGroupController.cs:
/// - Index (Quản lý nhóm người dùng)
/// - ShowDetailData / GetDetailData (Danh sách người dùng trong nhóm)
/// - GetSysUser / SaveUserInGroup (Gán người dùng vào nhóm)
/// - GetSysModule / SaveModuleInGroup (Gán module / menu-button vào nhóm)
/// </summary>
public class SysGroupController(ISystemAndGeoService sysSvc, IMasterCatalogService catSvc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? groupcode = null)
    {
        var groups = await sysSvc.ListGroupsAsync();
        var activeGroupCode = !string.IsNullOrWhiteSpace(groupcode)
            ? groupcode.Trim()
            : (groups.FirstOrDefault()?.Code ?? "");
        var detailUsers = string.IsNullOrWhiteSpace(activeGroupCode)
            ? []
            : await sysSvc.GetUsersByGroupAsync(activeGroupCode);

        ViewBag.SelectedGroupCode = activeGroupCode;
        ViewBag.ListDtl = detailUsers;
        ViewBag.ListDealer = await catSvc.GetActiveDealersAsync();
        return View("Index", groups);
    }

    [HttpGet]
    public async Task<IActionResult> ShowDetailData(string? groupcode = null, bool partial = false)
    {
        var groups = await sysSvc.ListGroupsAsync();
        var targetGroup = !string.IsNullOrWhiteSpace(groupcode)
            ? groupcode.Trim()
            : (groups.FirstOrDefault()?.Code ?? "");
        var list = await sysSvc.GetUsersByGroupAsync(targetGroup);
        ViewBag.GroupCode = targetGroup;
        ViewBag.Groups = groups;
        ViewBag.IsPartial = partial;
        return partial ? PartialView("ShowDetailData", list) : View("ShowDetailData", list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GetDetailData(string? groupcode = null)
    {
        var list = await sysSvc.GetUsersByGroupAsync(groupcode);
        ViewBag.GroupCode = groupcode ?? "";
        ViewBag.IsPartial = true;
        return PartialView("ShowDetailData", list);
    }

    [HttpGet]
    public async Task<IActionResult> GetSysUser(string? groupcode = null, bool partial = false)
    {
        var groups = await sysSvc.ListGroupsAsync();
        var targetGroup = !string.IsNullOrWhiteSpace(groupcode)
            ? groupcode.Trim()
            : (groups.FirstOrDefault()?.Code ?? "");
        var activeUsers = await sysSvc.GetActiveUsersAsync();
        var assignedUsers = await sysSvc.GetUsersByGroupAsync(targetGroup);

        ViewBag.GroupCode = targetGroup;
        ViewBag.Groups = groups;
        ViewBag.ListUserInGroup = assignedUsers.Select(u => new SysUserInGroup { GroupCode = targetGroup, UserCode = u.Code }).ToList();
        ViewBag.IsPartial = partial;
        return partial ? PartialView("GetSysUser", activeUsers) : View("GetSysUser", activeUsers);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> GetSysUser(string? groupcode = null) => GetSysUser(groupcode, partial: true);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveUserInGroup(string? model = null, string? groupCode = null, string[]? userCodes = null)
    {
        var targetGroup = groupCode;
        IEnumerable<string>? targetUsers = userCodes;
        if (!string.IsNullOrWhiteSpace(model))
        {
            var req = JsonSerializer.Deserialize<SysGroupUsersReq>(model, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (req != null)
            {
                targetGroup ??= req.Code;
                if (req.UserCodes != null) targetUsers = req.UserCodes;
                else if (req.LstSysUserInGroup != null) targetUsers = req.LstSysUserInGroup.Select(x => x.UserCode);
            }
        }
        var (ok, msg, errCode, saved) = await sysSvc.SaveUsersInGroupAsync(targetGroup, targetUsers, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, count = saved.Count });
    }

    [HttpGet]
    public async Task<IActionResult> GetSysModule(string? groupcode = null, bool partial = false)
    {
        var groups = await sysSvc.ListGroupsAsync();
        var targetGroup = !string.IsNullOrWhiteSpace(groupcode)
            ? groupcode.Trim()
            : (groups.FirstOrDefault()?.Code ?? "");
        var modules = await sysSvc.GetAllModulesAsync();
        var accesses = await sysSvc.GetAccessByGroupAsync(targetGroup);

        ViewBag.GroupCode = targetGroup;
        ViewBag.Groups = groups;
        ViewBag.ListSysAccess = accesses;
        ViewBag.IsPartial = partial;
        return partial ? PartialView("GetSysModule", modules) : View("GetSysModule", modules);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> GetSysModule(string? groupcode = null) => GetSysModule(groupcode, partial: true);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveModuleInGroup(string? model = null, string? groupCode = null, string[]? moduleCodes = null)
    {
        var targetGroup = groupCode;
        IEnumerable<string>? targetModules = moduleCodes;
        if (!string.IsNullOrWhiteSpace(model))
        {
            var req = JsonSerializer.Deserialize<SysGroupModulesReq>(model, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (req != null)
            {
                targetGroup ??= req.Code;
                if (req.ModuleCodes != null) targetModules = req.ModuleCodes;
                else if (req.LstSysAccess != null) targetModules = req.LstSysAccess.Select(x => x.ModuleCode);
            }
        }
        var (ok, msg, errCode, saved) = await sysSvc.SaveModulesInGroupAsync(targetGroup, targetModules, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, count = saved.Count });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SysGroupSaveReq model)
    {
        var (ok, msg, errCode, entity) = await sysSvc.CreateGroupAsync(model, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, code = entity?.Code });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(SysGroupSaveReq model)
    {
        var (ok, msg, errCode, entity) = await sysSvc.PartialUpdateGroupAsync(model.Code ?? "", model, "minitrace");
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode, code = entity?.Code });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? code)
    {
        var (ok, msg, errCode) = await sysSvc.DeleteGroupAsync(code);
        return Json(new { Success = ok, Title = msg, Detail = ok ? msg : $"{errCode}: {msg}", errorCode = errCode });
    }

    [HttpGet]
    public async Task<IActionResult> Export(IMasterCatalogService cat)
    {
        var list = await sysSvc.ListGroupsAsync();
        var csv = cat.BuildCsv(list,
        [
            ("Code", x => x.Code),
            ("DLCode", x => x.DLCode),
            ("Description", x => x.Description),
            ("Enable", x => x.Enable)
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"SysGroup_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }
}
