using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 từ idn.iNOS.InBrand.V10.web/Controllers/Inv_InventoryBalanceSerialController.cs:
/// - SerialNoPartBoxCan / MapSerialNoPartBoxCan (Ghép thông tin sản phẩm rời Sen vòi)
/// - CanBoxReplace / MapCanBoxReplace (Chỉnh sửa thông tin — thay thế mã thùng / mã hộp)
/// </summary>
public class Inv_InventoryBalanceSerialController(IInventoryReportAndSerialService svc, AppDbContext db) : Controller
{
    // 4. Màn ghép Serial - SP - Hộp - Thùng (SerialNoPartBoxCan.cshtml)
    [HttpGet]
    public async Task<IActionResult> SerialNoPartBoxCan()
    {
        await PrepareSerialNoPartBoxCanViewBagAsync("", "");
        return View("SerialNoPartBoxCan", new List<SerialNoPartBoxCanRow>());
    }

    [HttpGet]
    public async Task<IActionResult> MapSerialNoPartBoxCan()
    {
        await PrepareSerialNoPartBoxCanViewBagAsync("", "");
        return View("MapSerialNoPartBoxCan", new List<SerialNoPartBoxCanRow>());
    }

    private async Task PrepareSerialNoPartBoxCanViewBagAsync(string userBox, string rawText, List<string>? rawLines = null)
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserBox = userBox;
        ViewBag.RawText = rawText;
        ViewBag.ListDuLieuMayQuet = rawLines ?? [];
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSerialNoPartBoxCan(string? rawText, string? userBox, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidatePartBoxCanAsync(rawText, userBox);
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserBox = userBox ?? "";
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View("SerialNoPartBoxCan", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSerialNoPartBoxCan(string? userBox, string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<SerialNoPartBoxCanRow>()
            : (JsonSerializer.Deserialize<List<SerialNoPartBoxCanRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _) = await svc.SaveSerialNoPartBoxCanAsync(selected, userBox ?? "", "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(SerialNoPartBoxCan));
    }

    // 5. Màn thay thế mã thùng / mã hộp KCS (CanBoxReplace.cshtml / MapCanBoxReplace.cshtml)
    [HttpGet]
    public async Task<IActionResult> CanBoxReplace(bool isSenVoi = true)
    {
        var vm = await PrepareCanBoxReplaceVmAsync(isSenVoi);
        return View("CanBoxReplace", vm);
    }

    [HttpGet]
    public async Task<IActionResult> MapCanBoxReplace(bool isSenVoi = true)
    {
        var vm = await PrepareCanBoxReplaceVmAsync(isSenVoi);
        return View("MapCanBoxReplace", vm);
    }

    private async Task<CanBoxReplaceCalcVm> PrepareCanBoxReplaceVmAsync(bool isSenVoi)
    {
        var vm = new CanBoxReplaceCalcVm
        {
            DTimeImport = DateTime.Now.ToString("yyyyMMdd.HHmmss.fff"),
            IsSenVoi = isSenVoi
        };
        ViewBag.RawText = "";
        ViewBag.RecentLogs = await db.InvCanBoxReplaceLogs.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return vm;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCanBoxReplace(string? rawText, bool isSenVoi, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var vm = await svc.ParseAndValidateCanBoxReplaceAsync(rawText, isSenVoi);
        ViewBag.RawText = rawText ?? "";
        ViewBag.RecentLogs = await db.InvCanBoxReplaceLogs.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("CanBoxReplace", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCanBoxReplace(string? vmJson, string? canNoCurr, string? canNoNew, string? boxNoCurr, string? boxNoNew, bool isSenVoi = true)
    {
        CanBoxReplaceCalcVm vm;
        if (!string.IsNullOrWhiteSpace(vmJson))
        {
            vm = JsonSerializer.Deserialize<CanBoxReplaceCalcVm>(vmJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                 ?? new CanBoxReplaceCalcVm { IsSenVoi = isSenVoi };
        }
        else
        {
            vm = new CanBoxReplaceCalcVm
            {
                DTimeImport = DateTime.Now.ToString("yyyyMMdd.HHmmss.fff"),
                IsSenVoi = isSenVoi
            };
            if (!string.IsNullOrWhiteSpace(canNoCurr) && !string.IsNullOrWhiteSpace(canNoNew))
                vm.LstInvInventoryCanReplaces.Add(new CanReplaceItem { Idx = 0, CanNo_Curr = canNoCurr.Trim(), CanNo = canNoNew.Trim(), InputStatus = "1", Status = "1" });
            if (isSenVoi && !string.IsNullOrWhiteSpace(boxNoCurr) && !string.IsNullOrWhiteSpace(boxNoNew))
                vm.LstInvInventoryBoxReplaces.Add(new BoxReplaceItem { Idx = 0, BoxNo_Curr = boxNoCurr.Trim(), BoxNo = boxNoNew.Trim(), InputStatus = "1", Status = "1" });
        }

        var (ok, msg, _) = await svc.SaveCanBoxReplaceAsync(vm, "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(CanBoxReplace), new { isSenVoi = vm.IsSenVoi });
    }

    // =========================================================================
    // WAVE 2 — 4 MÀN HÌNH QUÉT GHÉP HỘP-THÙNG & XUẤT KHO SỨ / SEN VÒI / ĐIỀU CHUYỂN
    // =========================================================================

    // W2-1. Ghép Mã hộp - Mã thùng (BoxNoCanNo.cshtml / MapBoxNoCanNo.cshtml)
    [HttpGet]
    public async Task<IActionResult> BoxNoCanNo()
    {
        await PrepareBoxNoCanNoViewBagAsync();
        return View("BoxNoCanNo", new List<BoxNoCanNoRow>());
    }

    [HttpGet]
    public async Task<IActionResult> MapBoxNoCanNo()
    {
        await PrepareBoxNoCanNoViewBagAsync();
        return View("MapBoxNoCanNo", new List<BoxNoCanNoRow>());
    }

    private async Task PrepareBoxNoCanNoViewBagAsync()
    {
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = "";
        ViewBag.UserKCS = "";
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.PendingBoxes = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagBox == InvConst.Flag.Active && x.FlagCan == InvConst.Flag.No && x.FlagSales == InvConst.Flag.No)
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportBoxNoCanNo(string? rawText, string? userCan, string? userKcs, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateBoxNoCanNoAsync(rawText);
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = userCan ?? "";
        ViewBag.UserKCS = userKcs ?? "";
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.PendingBoxes = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagBox == InvConst.Flag.Active && x.FlagCan == InvConst.Flag.No && x.FlagSales == InvConst.Flag.No)
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View("BoxNoCanNo", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBoxNoCanNo(string? userCan, string? userKcs, string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<BoxNoCanNoRow>()
            : (JsonSerializer.Deserialize<List<BoxNoCanNoRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _) = await svc.SaveBoxNoCanNoAsync(selected, userCan ?? "", userKcs ?? "", "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(BoxNoCanNo));
    }

    // W2-2. Xuất hàng Sứ — Thùng -> Đại lý (CanNoAgentCode.cshtml / MapCanNoAgentCode.cshtml)
    [HttpGet]
    public async Task<IActionResult> CanNoAgentCode()
    {
        await PrepareCanNoAgentCodeViewBagAsync();
        return View("CanNoAgentCode", new List<OutInvRow>());
    }

    [HttpGet]
    public async Task<IActionResult> MapCanNoAgentCode()
    {
        await PrepareCanNoAgentCodeViewBagAsync();
        return View("MapCanNoAgentCode", new List<OutInvRow>());
    }

    private async Task PrepareCanNoAgentCodeViewBagAsync()
    {
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.ListAgent = await svc.GetActiveAgentsAsync();
        ViewBag.ReadyCans = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.Active && x.FlagSales == InvConst.Flag.No && x.CanNo != null && x.CanNo != "")
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCanNoAgentCode(string? rawText, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateOutInvAsync(rawText, allowBox: false);
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.ListAgent = await svc.GetActiveAgentsAsync();
        ViewBag.ReadyCans = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.Active && x.FlagSales == InvConst.Flag.No && x.CanNo != null && x.CanNo != "")
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View("CanNoAgentCode", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCanNoAgentCode(string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<OutInvRow>()
            : (JsonSerializer.Deserialize<List<OutInvRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selectedRows = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();
        var details = selectedRows.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();

        var (ok, msg, _, _, _) = await svc.SaveOutInvAsync(details, "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(CanNoAgentCode));
    }

    // W2-3. Xuất hàng Sen vòi — Thùng/Hộp -> Đại lý (CanNoAgentCodeSV.cshtml / MapCanNoAgentCodeSV.cshtml)
    [HttpGet]
    public async Task<IActionResult> CanNoAgentCodeSV()
    {
        await PrepareCanNoAgentCodeSVViewBagAsync();
        return View("CanNoAgentCodeSV", new List<OutInvRow>());
    }

    [HttpGet]
    public async Task<IActionResult> MapCanNoAgentCodeSV()
    {
        await PrepareCanNoAgentCodeSVViewBagAsync();
        return View("MapCanNoAgentCodeSV", new List<OutInvRow>());
    }

    private async Task PrepareCanNoAgentCodeSVViewBagAsync()
    {
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.ListAgent = await svc.GetActiveAgentsAsync();
        ViewBag.ReadySerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagSales == InvConst.Flag.No && ((x.CanNo != null && x.CanNo != "") || (x.BoxNo != null && x.BoxNo != "")))
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCanNoAgentCodeSV(string? rawText, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateOutInvAsync(rawText, allowBox: true);
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.ListAgent = await svc.GetActiveAgentsAsync();
        ViewBag.ReadySerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagSales == InvConst.Flag.No && ((x.CanNo != null && x.CanNo != "") || (x.BoxNo != null && x.BoxNo != "")))
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View("CanNoAgentCodeSV", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCanNoAgentCodeSV(string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<OutInvRow>()
            : (JsonSerializer.Deserialize<List<OutInvRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selectedRows = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();
        var details = selectedRows.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();

        var (ok, msg, _, _, _) = await svc.SaveOutInvAsync(details, "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(CanNoAgentCodeSV));
    }

    // W2-4. Xuất kho điều chuyển — Thùng -> Kho HUNGYEN (CanNoAgentCodeDC.cshtml / MapCanNoAgentCodeDC.cshtml)
    [HttpGet]
    public async Task<IActionResult> CanNoAgentCodeDC()
    {
        await PrepareCanNoAgentCodeDCViewBagAsync();
        return View("CanNoAgentCodeDC", new List<OutInvRow>());
    }

    [HttpGet]
    public async Task<IActionResult> MapCanNoAgentCodeDC()
    {
        await PrepareCanNoAgentCodeDCViewBagAsync();
        return View("MapCanNoAgentCodeDC", new List<OutInvRow>());
    }

    private async Task PrepareCanNoAgentCodeDCViewBagAsync()
    {
        ViewBag.OriginalInvCode = "THUYNGUYEN";
        ViewBag.DestInvCode = InvConst.InvCodeDC;
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.ReadyMoveSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagSales == InvConst.Flag.No && x.FlagCan == InvConst.Flag.Active && x.InvCode != InvConst.InvCodeDC)
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCanNoAgentCodeDC(string? rawText, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateOutInvMoveAsync(rawText);
        ViewBag.OriginalInvCode = rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.OriginalInvCode))?.OriginalInvCode ?? "THUYNGUYEN";
        ViewBag.DestInvCode = InvConst.InvCodeDC;
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.ReadyMoveSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagSales == InvConst.Flag.No && x.FlagCan == InvConst.Flag.Active && x.InvCode != InvConst.InvCodeDC)
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View("CanNoAgentCodeDC", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCanNoAgentCodeDC(string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<OutInvRow>()
            : (JsonSerializer.Deserialize<List<OutInvRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selectedRows = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();
        var details = selectedRows.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();

        var (ok, msg, _, _, _, _) = await svc.SaveOutInvMoveAsync(details, "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(CanNoAgentCodeDC));
    }

    // =========================================================================
    // WAVE 3 — 2 MÀN HÌNH GHÉP SERIAL - HỘP - SP & SERIAL - THÙNG - SP
    // =========================================================================

    // W3-5. Ghép Serial - Mã hộp - Mã sản phẩm (SerialNoBoxPartCode.cshtml / MapSerialNoBoxPartCode)
    [HttpGet]
    public async Task<IActionResult> SerialNoBoxPartCode()
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserBox = "";
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagBox == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoBoxPartCode", new List<SerialNoBoxPartRow>());
    }

    [HttpGet]
    public Task<IActionResult> MapSerialNoBoxPartCode() => SerialNoBoxPartCode();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSerialNoBoxPartCode(string? rawText, string? userBox, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateSerialBoxPartAsync(rawText, userBox);
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserBox = userBox ?? "";
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagBox == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoBoxPartCode", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSerialNoBoxPartCode(string? userBox, string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<SerialNoBoxPartRow>()
            : (JsonSerializer.Deserialize<List<SerialNoBoxPartRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _, _) = await svc.SaveSerialBoxPartAsync(selected, userBox ?? "", "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(SerialNoBoxPartCode));
    }

    // W3-6. Ghép Serial - Mã thùng - Mã sản phẩm (SerialNoCanNoPartCode.cshtml / MapSerialNoCanNoPartCode)
    [HttpGet]
    public async Task<IActionResult> SerialNoCanNoPartCode()
    {
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = "";
        ViewBag.UserKCS = "";
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoCanNoPartCode", new List<SerialNoCanPartRow>());
    }

    [HttpGet]
    public Task<IActionResult> MapSerialNoCanNoPartCode() => SerialNoCanNoPartCode();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSerialNoCanNoPartCode(string? rawText, string? userCan, string? userKcs, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateSerialCanPartAsync(rawText, userCan, userKcs);
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = userCan ?? "";
        ViewBag.UserKCS = userKcs ?? "";
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoCanNoPartCode", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSerialNoCanNoPartCode(string? userCan, string? userKcs, string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<SerialNoCanPartRow>()
            : (JsonSerializer.Deserialize<List<SerialNoCanPartRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _, _) = await svc.SaveSerialCanPartAsync(selected, userCan ?? "", userKcs ?? "", "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(SerialNoCanNoPartCode));
    }

    // =========================================================================
    // WAVE 4 — 2 MÀN HÌNH GHÉP SERIAL - THÙNG BỘ & SERIAL - SẢN PHẨM BỘ
    // =========================================================================

    // W4-1. Ghép Mã QR (Serial No) - Mã thùng bộ (SerialNoCanNo.cshtml / MapSerialNoCanNo)
    [HttpGet]
    public async Task<IActionResult> SerialNoCanNo()
    {
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = "";
        ViewBag.UserKCS = "";
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.PendingSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.No && x.FlagSales == InvConst.Flag.No)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoCanNo", new List<SerialNoCanNoRow>());
    }

    [HttpGet]
    public Task<IActionResult> MapSerialNoCanNo() => SerialNoCanNo();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSerialNoCanNo(string? rawText, string? userCan, string? userKcs, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateSerialCanNoAsync(rawText, userCan, userKcs);
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserCan = userCan ?? "";
        ViewBag.UserKCS = userKcs ?? "";
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.PendingSerials = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.No && x.FlagSales == InvConst.Flag.No)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoCanNo", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSerialNoCanNo(string? userCan, string? userKcs, string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<SerialNoCanNoRow>()
            : (JsonSerializer.Deserialize<List<SerialNoCanNoRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _) = await svc.SaveSerialNoCanNoAsync(selected, userCan ?? "", userKcs ?? "", "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(SerialNoCanNo));
    }

    // W4-2. Ghép Mã QR (Serial No) - Thông tin SP bộ (SerialNoPartCode.cshtml / MapSerialNoPartCode)
    [HttpGet]
    public async Task<IActionResult> SerialNoPartCode()
    {
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.RecentMapped = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagMap == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoPartCode", new List<SerialNoPartCodeRow>());
    }

    [HttpGet]
    public Task<IActionResult> MapSerialNoPartCode() => SerialNoPartCode();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSerialNoPartCode(string? rawText, IFormFile? txtFile)
    {
        if (txtFile != null && txtFile.Length > 0)
        {
            using var reader = new StreamReader(txtFile.OpenReadStream());
            rawText = await reader.ReadToEndAsync();
        }
        var (rawLines, rows) = await svc.ParseAndValidateSerialPartCodeAsync(rawText);
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.RawText = rawText ?? "";
        ViewBag.ListDuLieuMayQuet = rawLines;
        ViewBag.RecentMapped = await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagMap == InvConst.Flag.Active)
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View("SerialNoPartCode", rows);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSerialNoPartCode(string? rowsJson, int[]? pick)
    {
        var allRows = string.IsNullOrWhiteSpace(rowsJson)
            ? new List<SerialNoPartCodeRow>()
            : (JsonSerializer.Deserialize<List<SerialNoPartCodeRow>>(rowsJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []);

        var pickSet = (pick ?? []).ToHashSet();
        var selected = pickSet.Count > 0
            ? allRows.Where(r => pickSet.Contains(r.Idx) && r.InputStatus == "1").ToList()
            : allRows.Where(r => r.InputStatus == "1").ToList();

        var (ok, msg, _, _) = await svc.SaveSerialNoPartCodeAsync(selected, "minitrace");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(SerialNoPartCode));
    }
}
