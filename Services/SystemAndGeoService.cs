using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public interface ISystemAndGeoService
{
    // SysGroup + GetSysUser + GetSysModule + ShowDetailData
    Task<List<SysGroup>> ListGroupsAsync();
    Task<SysGroup?> GetGroupAsync(string? code);
    Task<(bool Ok, string Message, string? ErrorCode, SysGroup? Entity)> CreateGroupAsync(SysGroupSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, SysGroup? Entity)> PartialUpdateGroupAsync(string code, SysGroupSaveReq req, string actor);
    Task<(bool Ok, string Message, string? ErrorCode)> DeleteGroupAsync(string? code);

    Task<List<SysUser>> GetUsersByGroupAsync(string? groupCode);
    Task<List<SysUser>> GetActiveUsersAsync();
    Task<(bool Ok, string Message, string? ErrorCode, List<SysUserInGroup> Saved)> SaveUsersInGroupAsync(string? groupCode, IEnumerable<string>? userCodes, string actor);

    Task<List<SysModule>> GetAllModulesAsync();
    Task<List<SysAccess>> GetAccessByGroupAsync(string? groupCode);
    Task<(bool Ok, string Message, string? ErrorCode, List<SysAccess> Saved)> SaveModulesInGroupAsync(string? groupCode, IEnumerable<string>? moduleCodes, string actor);

    // Mst_Province & Mst_District (LoadDistrict)
    Task<List<MstProvince>> ListProvincesAsync(bool activeOnly = true);
    Task<List<MstDistrict>> ListDistrictsAsync(string? provinceCode, bool activeOnly = true);
    Task<(bool Ok, string Message, string? ErrorCode, MstDistrict? Entity)> SaveDistrictAsync(MstDistrictSaveReq req, string actor);

    // Mst_NotifyForSearch (ShowPopupKhuyenmai)
    Task<List<MstNotifyForSearch>> ListNotificationsAsync(bool activeOnly = true);
    Task<(bool Ok, string Message, string? ErrorCode, MstNotifyForSearch? Entity)> SaveNotificationAsync(MstNotifyForSearchSaveReq req, string actor);

    // InvF_InventoryInFG/ImportExcel (CSV / TXT / XLSX)
    Task<(bool Ok, string Message, string? ErrorCode, List<InvInFGImportRowVm> Rows)> ParseInvInFGImportAsync(
        Stream? fileStream, string? fileName, string? rawCsv);
}

/// <summary>
/// Dịch vụ Wave 6 Final — port 1:1 từ 2017.A.iNOS.InBrand:
/// - SysGroup (Index, GetSysUser, GetSysModule, ShowDetailData, SaveUserInGroup, SaveModuleInGroup)
/// - Home/LoadDistrict (Mst_Province, Mst_District)
/// - pi/ShowPopupKhuyenmai (Mst_NotifyForSearch)
/// - InvF_InventoryInFG/ImportExcel (validate 3 cột PartCode, Qty, ProductionDate)
/// </summary>
public class SystemAndGeoService(AppDbContext db) : ISystemAndGeoService
{
    private const int MaxRemarkLength = 400; // ParamsClient.RemarkLength
    private static string T(string? s) => (s ?? "").Trim();
    private static string U(string? s) => (s ?? "").Trim().ToUpperInvariant();

    // =========================================================================
    // SysGroup / SysUser / SysModule / SysAccess / SysUserInGroup
    // =========================================================================

    public Task<List<SysGroup>> ListGroupsAsync()
        => db.SysGroups.AsNoTracking().OrderBy(x => x.Code).ToListAsync();

    public async Task<SysGroup?> GetGroupAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var u = U(code);
        return await db.SysGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Code.ToUpper() == u);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, SysGroup? Entity)> CreateGroupAsync(SysGroupSaveReq req, string actor)
    {
        var code = T(req.Code);
        if (string.IsNullOrEmpty(code))
            return (false, "Mã nhóm người dùng không được trống!", "SysGroup_Code_Required", null);

        var dlCode = string.IsNullOrWhiteSpace(req.DLCode) ? InvConst.DefaultDlCode : T(req.DLCode);
        var dlUpper = U(dlCode);
        var dealer = await db.MstDealers.AsNoTracking().FirstOrDefaultAsync(x => x.DLCode.ToUpper() == dlUpper);
        if (dealer == null || dealer.FlagActive != InvConst.Flag.Active)
            return (false, $"Mã đơn vị '{dlCode}' không tồn tại hoặc ngừng hoạt động!", "Mst_Dealer_FlagActiveNotMatch", null);

        var desc = T(req.Description);
        if (string.IsNullOrEmpty(desc))
            return (false, "Mô tả nhóm người dùng không được trống!", "SysGroup_Description_Required", null);
        if (desc.Length > MaxRemarkLength)
            return (false, $"Mô tả nhóm người dùng > {MaxRemarkLength} ký tự!", "SysGroup_Description_MaxLength", null);

        var codeUpper = U(code);
        if (await db.SysGroups.AnyAsync(x => x.Code.ToUpper() == codeUpper))
            return (false, $"Mã nhóm người dùng '{code}' đã tồn tại trong hệ thống!", "SysGroup_Add_CodeExist", null);

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var enable = req.Enable ?? true;

        var entity = new SysGroup
        {
            Code = code,
            DLCode = dealer.DLCode,
            Description = desc,
            Enable = enable,
            FlagActive = string.IsNullOrWhiteSpace(req.FlagActive) ? (enable ? "1" : "0") : (req.FlagActive.Trim() == "1" ? "1" : "0"),
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        };
        db.SysGroups.Add(entity);
        await db.SaveChangesAsync();
        return (true, "Tạo nhóm người dùng thành công!", null, entity);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, SysGroup? Entity)> PartialUpdateGroupAsync(string code, SysGroupSaveReq req, string actor)
    {
        if (string.IsNullOrWhiteSpace(code))
            return (false, "Mã nhóm người dùng trống!", "SysGroup_Code_Required", null);

        var codeUpper = U(code);
        var existing = await db.SysGroups.FirstOrDefaultAsync(x => x.Code.ToUpper() == codeUpper);
        if (existing == null)
            return (false, $"Mã nhóm người dùng '{code}' không có trong hệ thống!", "SysGroup_NotFound", null);

        if (req.Description != null)
        {
            var desc = T(req.Description);
            if (string.IsNullOrEmpty(desc))
                return (false, "Mô tả nhóm người dùng không được trống!", "SysGroup_Description_Required", null);
            if (desc.Length > MaxRemarkLength)
                return (false, $"Mô tả nhóm người dùng > {MaxRemarkLength} ký tự!", "SysGroup_Description_MaxLength", null);
            existing.Description = desc;
        }
        if (req.DLCode != null)
        {
            var dlUpper = U(req.DLCode);
            var dealer = await db.MstDealers.AsNoTracking().FirstOrDefaultAsync(x => x.DLCode.ToUpper() == dlUpper);
            if (dealer == null || dealer.FlagActive != InvConst.Flag.Active)
                return (false, $"Mã đơn vị '{req.DLCode}' không tồn tại hoặc ngừng hoạt động!", "Mst_Dealer_FlagActiveNotMatch", null);
            existing.DLCode = dealer.DLCode;
        }
        if (req.Enable.HasValue)
        {
            existing.Enable = req.Enable.Value;
            if (req.FlagActive == null) existing.FlagActive = req.Enable.Value ? "1" : "0";
        }
        if (req.FlagActive != null)
            existing.FlagActive = req.FlagActive.Trim() == "1" ? "1" : "0";

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        existing.LogLUDTime = nowStr;
        existing.LogLUBy = who;
        existing.UpdateBy = who;

        await db.SaveChangesAsync();
        return (true, "Cập nhật dữ liệu thành công!", null, existing);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode)> DeleteGroupAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return (false, "Nhóm người dùng trống!", "SysGroup_Code_Required");

        var codeUpper = U(code);
        var existing = await db.SysGroups.FirstOrDefaultAsync(x => x.Code.ToUpper() == codeUpper);
        if (existing == null)
            return (false, $"Nhóm người dùng '{code}' không có trong hệ thống!", "SysGroup_NotFound");

        var accesses = await db.SysAccesses.Where(x => x.GroupCode.ToUpper() == codeUpper).ToListAsync();
        var members = await db.SysUserInGroups.Where(x => x.GroupCode.ToUpper() == codeUpper).ToListAsync();
        db.SysAccesses.RemoveRange(accesses);
        db.SysUserInGroups.RemoveRange(members);
        db.SysGroups.Remove(existing);
        await db.SaveChangesAsync();
        return (true, $"Xóa nhóm người dùng '{existing.Code}' thành công!", null);
    }

    public async Task<List<SysUser>> GetUsersByGroupAsync(string? groupCode)
    {
        if (string.IsNullOrWhiteSpace(groupCode)) return [];
        var grpUpper = U(groupCode);
        var userCodes = await db.SysUserInGroups.AsNoTracking()
            .Where(x => x.GroupCode.ToUpper() == grpUpper)
            .Select(x => x.UserCode.ToUpper())
            .ToListAsync();
        if (userCodes.Count == 0) return [];
        var codeSet = userCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allUsers = await db.SysUsers.AsNoTracking().OrderBy(x => x.Code).ToListAsync();
        return allUsers.Where(u => codeSet.Contains(u.Code)).ToList();
    }

    public Task<List<SysUser>> GetActiveUsersAsync()
        => db.SysUsers.AsNoTracking().Where(x => x.Enable).OrderBy(x => x.Code).ToListAsync();

    public async Task<(bool Ok, string Message, string? ErrorCode, List<SysUserInGroup> Saved)> SaveUsersInGroupAsync(
        string? groupCode, IEnumerable<string>? userCodes, string actor)
    {
        if (string.IsNullOrWhiteSpace(groupCode))
            return (false, "Mã nhóm người dùng trống!", "SysGroup_Code_Required", []);

        var grpUpper = U(groupCode);
        var group = await db.SysGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Code.ToUpper() == grpUpper);
        if (group == null)
            return (false, $"Nhóm người dùng '{groupCode}' không có trong hệ thống!", "SysGroup_NotFound", []);
        if (!group.Enable)
            return (false, $"Nhóm người dùng '{group.Code}' đang ngừng hoạt động!", "Sys_Group_CheckDB_FlagActiveNotMatched", []);

        var requested = (userCodes ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(T)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existingUsers = await db.SysUsers.AsNoTracking().ToListAsync();
        var userMap = existingUsers.ToDictionary(u => u.Code.ToUpperInvariant(), u => u);
        foreach (var uc in requested)
        {
            if (!userMap.TryGetValue(U(uc), out var user))
                return (false, $"Người dùng '{uc}' không tồn tại trong hệ thống!", "SysUser_NotFound", []);
            if (!user.Enable)
                return (false, $"Người dùng '{user.Code}' đang ngừng hoạt động!", "Sys_User_CheckDB_FlagActiveNotMatched", []);
            if (!string.Equals(group.DLCode, user.DLCode, StringComparison.OrdinalIgnoreCase))
                return (false, $"Người dùng '{user.Code}' ({user.DLCode}) không thuộc đơn vị '{group.DLCode}' của nhóm!", "Sys_UserInGroup_Save_InputTblDtl_InvalidDLCode", []);
        }

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        // Port 1:1 SysUserInGroupProvider.RemoveBySysGroup + insert mới
        var oldRows = await db.SysUserInGroups.Where(x => x.GroupCode.ToUpper() == grpUpper).ToListAsync();
        db.SysUserInGroups.RemoveRange(oldRows);

        var saved = new List<SysUserInGroup>();
        foreach (var uc in requested)
        {
            var canonicalUser = userMap[U(uc)].Code;
            var row = new SysUserInGroup
            {
                GroupCode = group.Code,
                UserCode = canonicalUser,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            };
            saved.Add(row);
            db.SysUserInGroups.Add(row);
        }

        await db.SaveChangesAsync();
        var title = saved.Count == 0
            ? "Xóa người dùng khỏi nhóm thành công!"
            : "Gán người dùng vào nhóm thành công!";
        return (true, title, null, saved);
    }

    public Task<List<SysModule>> GetAllModulesAsync()
        => db.SysModules.AsNoTracking().OrderBy(x => x.Code).ToListAsync();

    public async Task<List<SysAccess>> GetAccessByGroupAsync(string? groupCode)
    {
        if (string.IsNullOrWhiteSpace(groupCode)) return [];
        var grpUpper = U(groupCode);
        return await db.SysAccesses.AsNoTracking()
            .Where(x => x.GroupCode.ToUpper() == grpUpper)
            .OrderBy(x => x.ModuleCode)
            .ToListAsync();
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, List<SysAccess> Saved)> SaveModulesInGroupAsync(
        string? groupCode, IEnumerable<string>? moduleCodes, string actor)
    {
        if (string.IsNullOrWhiteSpace(groupCode))
            return (false, "Mã nhóm người dùng trống!", "SysGroup_Code_Required", []);

        var grpUpper = U(groupCode);
        var group = await db.SysGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Code.ToUpper() == grpUpper);
        if (group == null)
            return (false, $"Nhóm người dùng '{groupCode}' không có trong hệ thống!", "SysGroup_NotFound", []);
        if (!group.Enable)
            return (false, $"Nhóm người dùng '{group.Code}' đang ngừng hoạt động!", "Sys_Group_CheckDB_FlagActiveNotMatched", []);

        var requested = (moduleCodes ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(T)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existingModules = await db.SysModules.AsNoTracking().ToListAsync();
        var modMap = existingModules.ToDictionary(m => m.Code.ToUpperInvariant(), m => m);
        foreach (var mc in requested)
        {
            if (!modMap.ContainsKey(U(mc)))
                return (false, $"Module '{mc}' không tồn tại trong hệ thống!", "SysModule_NotFound", []);
        }

        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        // Port 1:1 SysAccessProvider.RemoveBySysGroup + insert mới
        var oldRows = await db.SysAccesses.Where(x => x.GroupCode.ToUpper() == grpUpper).ToListAsync();
        db.SysAccesses.RemoveRange(oldRows);

        var saved = new List<SysAccess>();
        foreach (var mc in requested)
        {
            var canonicalMod = modMap[U(mc)].Code;
            var row = new SysAccess
            {
                GroupCode = group.Code,
                ModuleCode = canonicalMod,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            };
            saved.Add(row);
            db.SysAccesses.Add(row);
        }

        await db.SaveChangesAsync();
        var title = saved.Count == 0
            ? "Xóa module khỏi nhóm thành công!"
            : "Gán module vào nhóm người dùng thành công!";
        return (true, title, null, saved);
    }

    // =========================================================================
    // Mst_Province & Mst_District (Home/LoadDistrict)
    // =========================================================================

    public Task<List<MstProvince>> ListProvincesAsync(bool activeOnly = true)
    {
        var q = db.MstProvinces.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(x => x.FlagActive == InvConst.Flag.Active);
        return q.OrderBy(x => x.ProvinceCode).ToListAsync();
    }

    public async Task<List<MstDistrict>> ListDistrictsAsync(string? provinceCode, bool activeOnly = true)
    {
        if (string.IsNullOrWhiteSpace(provinceCode)) return [];
        var provUpper = U(provinceCode);
        var q = db.MstDistricts.AsNoTracking().Where(x => x.ProvinceCode.ToUpper() == provUpper);
        if (activeOnly) q = q.Where(x => x.FlagActive == InvConst.Flag.Active);
        return await q.OrderBy(x => x.DistrictCode).ToListAsync();
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstDistrict? Entity)> SaveDistrictAsync(MstDistrictSaveReq req, string actor)
    {
        var provCode = T(req.ProvinceCode);
        var distCode = T(req.DistrictCode);
        var distName = T(req.DistrictName);
        if (string.IsNullOrEmpty(provCode))
            return (false, "Mã tỉnh/thành phố không được trống!", "Mst_District_ProvinceCode_Required", null);
        if (string.IsNullOrEmpty(distCode))
            return (false, "Mã quận/huyện không được trống!", "Mst_District_DistrictCode_Required", null);
        if (string.IsNullOrEmpty(distName))
            return (false, "Tên quận/huyện không được trống!", "Mst_District_DistrictName_Required", null);

        var provUpper = U(provCode);
        var prov = await db.MstProvinces.AsNoTracking().FirstOrDefaultAsync(x => x.ProvinceCode.ToUpper() == provUpper);
        if (prov == null || prov.FlagActive != InvConst.Flag.Active)
            return (false, $"Tỉnh/thành phố '{provCode}' không tồn tại hoặc ngừng hoạt động!", "Mst_Province_NotFound", null);

        var distUpper = U(distCode);
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var flagActive = string.IsNullOrWhiteSpace(req.FlagActive) ? InvConst.Flag.Active : (req.FlagActive.Trim() == "1" ? "1" : "0");

        var existing = await db.MstDistricts.FirstOrDefaultAsync(x => x.ProvinceCode.ToUpper() == provUpper && x.DistrictCode.ToUpper() == distUpper);
        if (existing == null)
        {
            existing = new MstDistrict
            {
                ProvinceCode = prov.ProvinceCode,
                DistrictCode = distCode,
                DistrictName = distName,
                FlagActive = flagActive,
                Remark = req.Remark?.Trim(),
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            };
            db.MstDistricts.Add(existing);
        }
        else
        {
            existing.DistrictName = distName;
            if (req.FlagActive != null) existing.FlagActive = flagActive;
            if (req.Remark != null) existing.Remark = req.Remark.Trim();
            existing.LogLUDTime = nowStr;
            existing.LogLUBy = who;
            existing.UpdateBy = who;
        }
        await db.SaveChangesAsync();
        return (true, "Lưu quận/huyện thành công!", null, existing);
    }

    // =========================================================================
    // Mst_NotifyForSearch (pi/ShowPopupKhuyenmai)
    // =========================================================================

    public Task<List<MstNotifyForSearch>> ListNotificationsAsync(bool activeOnly = true)
    {
        var q = db.MstNotifyForSearches.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(x => x.FlagActive == InvConst.Flag.Active);
        return q.OrderByDescending(x => x.Id).ToListAsync();
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, MstNotifyForSearch? Entity)> SaveNotificationAsync(
        MstNotifyForSearchSaveReq req, string actor)
    {
        var notiNo = T(req.NotiFSNo);
        if (string.IsNullOrEmpty(notiNo))
            return (false, "Mã thông báo không được trống!", "Mst_NotifyForSearch_NotiFSNo_Required", null);
        if (string.IsNullOrWhiteSpace(req.NotifyDesc))
            return (false, "Nội dung thông báo không được trống!", "Mst_NotifyForSearch_NotifyDesc_Required", null);

        var noUpper = U(notiNo);
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var existing = await db.MstNotifyForSearches.FirstOrDefaultAsync(x => x.NotiFSNo.ToUpper() == noUpper);
        if (existing == null)
        {
            existing = new MstNotifyForSearch
            {
                NotiFSNo = notiNo,
                NetworkID = string.IsNullOrWhiteSpace(req.NetworkID) ? "VGLA" : T(req.NetworkID),
                OrgID = string.IsNullOrWhiteSpace(req.OrgID) ? "VIGLACERA" : T(req.OrgID),
                NotifyDesc = T(req.NotifyDesc),
                EffDateStart = T(req.EffDateStart),
                EffDateEnd = T(req.EffDateEnd),
                FlagActive = string.IsNullOrWhiteSpace(req.FlagActive) ? InvConst.Flag.Active : (req.FlagActive.Trim() == "1" ? "1" : "0"),
                Remark = req.Remark?.Trim(),
                CreateDTimeUTC = nowStr,
                CreateBy = who,
                LUDTimeUTC = nowStr,
                LUBy = who,
                LogLUDTimeUTC = nowStr,
                LogLUBy = who
            };
            db.MstNotifyForSearches.Add(existing);
        }
        else
        {
            if (req.NetworkID != null) existing.NetworkID = T(req.NetworkID);
            if (req.OrgID != null) existing.OrgID = T(req.OrgID);
            if (req.NotifyDesc != null) existing.NotifyDesc = T(req.NotifyDesc);
            if (req.EffDateStart != null) existing.EffDateStart = T(req.EffDateStart);
            if (req.EffDateEnd != null) existing.EffDateEnd = T(req.EffDateEnd);
            if (req.FlagActive != null) existing.FlagActive = req.FlagActive.Trim() == "1" ? "1" : "0";
            if (req.Remark != null) existing.Remark = req.Remark.Trim();
            existing.LUDTimeUTC = nowStr;
            existing.LUBy = who;
            existing.LogLUDTimeUTC = nowStr;
            existing.LogLUBy = who;
        }
        await db.SaveChangesAsync();
        return (true, "Lưu thông báo khuyến mãi thành công!", null, existing);
    }

    // =========================================================================
    // InvF_InventoryInFG/ImportExcel (CSV / TXT / XLSX — 1:1 InvF_InventoryInFGController.Import)
    // =========================================================================

    public async Task<(bool Ok, string Message, string? ErrorCode, List<InvInFGImportRowVm> Rows)> ParseInvInFGImportAsync(
        Stream? fileStream, string? fileName, string? rawCsv)
    {
        List<string[]> tableRows;
        if (fileStream != null && !string.IsNullOrWhiteSpace(fileName))
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (ext is ".xlsx")
            {
                tableRows = ReadXlsxRows(fileStream);
            }
            else if (ext is ".csv" or ".txt" or ".tsv")
            {
                using var reader = new StreamReader(fileStream);
                var text = await reader.ReadToEndAsync();
                tableRows = ParseDelimitedRows(text);
            }
            else
            {
                return (false, "File excel import không hợp lệ!", "InvF_InventoryInFG_Import_InvalidExtension", []);
            }
        }
        else if (!string.IsNullOrWhiteSpace(rawCsv))
        {
            tableRows = ParseDelimitedRows(rawCsv);
        }
        else
        {
            return (false, "File excel import không có dữ liệu!", "InvF_InventoryInFG_Import_Empty", []);
        }

        if (tableRows.Count == 0)
            return (false, "File excel import không có dữ liệu!", "InvF_InventoryInFG_Import_Empty", []);

        // Bỏ qua dòng tiêu đề nếu là header chuẩn (PartCode,Qty,ProductionDate)
        var startIdx = 0;
        var first = tableRows[0];
        if (first.Length >= 1 && string.Equals(T(first[0]), "PartCode", StringComparison.OrdinalIgnoreCase))
            startIdx = 1;

        var dataRows = tableRows.Skip(startIdx).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (dataRows.Count == 0)
            return (false, "File excel import không có dữ liệu!", "InvF_InventoryInFG_Import_Empty", []);

        var activeParts = await db.MstParts.AsNoTracking()
            .Where(x => x.FlagActive == InvConst.Flag.Active)
            .ToListAsync();
        var partMap = activeParts.ToDictionary(p => p.PartCode.ToUpperInvariant(), p => p);

        var result = new List<InvInFGImportRowVm>();
        var seenPartCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < dataRows.Count; i++)
        {
            var cols = dataRows[i];
            if (cols.Length < 3)
                return (false, "File excel import không hợp lệ! (Yêu cầu 3 cột: PartCode, Qty, ProductionDate)", "InvF_InventoryInFG_Import_InvalidColumns", []);

            var partCode = T(cols[0]);
            var qtyRaw = T(cols[1]);
            var prodDateRaw = T(cols[2]);

            if (string.IsNullOrEmpty(partCode))
                return (false, "Mã sản phẩm không được trống!", "InvF_InventoryInFG_Import_PartCodeRequired", []);

            if (string.IsNullOrEmpty(qtyRaw))
                return (false, "Số lượng không được trống!", "InvF_InventoryInFG_Import_QtyRequired", []);

            if (!int.TryParse(qtyRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var qtyInt) || qtyInt <= 0)
                return (false, "Số lượng là số nguyên dương!", "InvF_InventoryInFG_Import_QtyInvalid", []);

            if (string.IsNullOrEmpty(prodDateRaw))
                return (false, "Ngày sản xuất không được trống!", "InvF_InventoryInFG_Import_ProductionDateRequired", []);

            if (!DateTime.TryParse(prodDateRaw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                return (false, "Ngày sản xuất không hợp lệ!", "InvF_InventoryInFG_Import_ProductionDateInvalid", []);

            if (!seenPartCodes.Add(partCode))
                return (false, $"Mã sản phẩm '{partCode}' bị lặp trong file excel!", "InvF_InventoryInFG_Import_DuplicatePartCode", []);

            partMap.TryGetValue(U(partCode), out var part);
            result.Add(new InvInFGImportRowVm
            {
                Idx = i,
                PartCode = part?.PartCode ?? partCode,
                PartName = part?.PartName ?? "",
                Qty = qtyInt,
                ProductionDate = parsedDate.ToString("yyyy-MM-dd"),
                IsValid = part != null,
                ErrorMessage = part == null ? $"Mã sản phẩm '{partCode}' không tồn tại hoặc ngừng hoạt động." : ""
            });
        }

        return (true, $"Đã đọc hợp lệ {result.Count} dòng.", null, result);
    }

    private static List<string[]> ParseDelimitedRows(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var rows = new List<string[]>();
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimStart('\uFEFF').Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            var sep = line.Contains('\t') ? '\t' : (line.Contains(';') && !line.Contains(',') ? ';' : ',');
            rows.Add(SplitCsvLine(line, sep));
        }
        return rows;
    }

    private static string[] SplitCsvLine(string line, char sep)
    {
        var list = new List<string>();
        var cur = new System.Text.StringBuilder();
        var inQuote = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuote && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                else inQuote = !inQuote;
            }
            else if (ch == sep && !inQuote)
            {
                list.Add(cur.ToString());
                cur.Clear();
            }
            else cur.Append(ch);
        }
        list.Add(cur.ToString());
        return list.ToArray();
    }

    private static List<string[]> ReadXlsxRows(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var sharedStrings = new List<string>();
        var ssEntry = zip.GetEntry("xl/sharedStrings.xml");
        if (ssEntry != null)
        {
            using var ssStream = ssEntry.Open();
            var doc = XDocument.Load(ssStream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            foreach (var si in doc.Descendants(ns + "si"))
                sharedStrings.Add(string.Concat(si.Descendants(ns + "t").Select(t => t.Value)));
        }

        var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml")
            ?? zip.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (sheetEntry == null) return [];

        using var sStream = sheetEntry.Open();
        var sDoc = XDocument.Load(sStream);
        XNamespace sNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var rows = new List<string[]>();

        foreach (var rowEl in sDoc.Descendants(sNs + "row"))
        {
            var cells = new List<string>();
            foreach (var c in rowEl.Elements(sNs + "c"))
            {
                var rAttr = c.Attribute("r")?.Value;
                var colIdx = rAttr != null ? ColumnRefToIndex(rAttr) : cells.Count;
                while (cells.Count < colIdx) cells.Add("");

                var type = c.Attribute("t")?.Value;
                string val;
                if (type == "inlineStr")
                    val = string.Concat(c.Descendants(sNs + "t").Select(t => t.Value));
                else
                {
                    var rawVal = c.Element(sNs + "v")?.Value ?? "";
                    val = type == "s" && int.TryParse(rawVal, out var idx) && idx >= 0 && idx < sharedStrings.Count
                        ? sharedStrings[idx]
                        : rawVal;
                }
                cells.Add(val);
            }
            if (cells.Any(x => !string.IsNullOrWhiteSpace(x)))
                rows.Add(cells.ToArray());
        }
        return rows;
    }

    private static int ColumnRefToIndex(string cellRef)
    {
        var m = Regex.Match(cellRef, @"^[A-Za-z]+");
        if (!m.Success) return 0;
        var col = 0;
        foreach (var ch in m.Value.ToUpperInvariant())
            col = col * 26 + (ch - 'A' + 1);
        return Math.Max(0, col - 1);
    }
}
