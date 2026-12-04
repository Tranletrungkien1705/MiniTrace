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
        ViewBag.Today = DateTime.Now.ToString("yyyy-MM-dd");
        ViewBag.InvCode = InvConst.DefaultInvCode;
        ViewBag.UserBox = "";
        ViewBag.RawText = "";
        ViewBag.ListDuLieuMayQuet = new List<string>();
        ViewBag.RecentSerials = await db.InvBalanceSerials.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(20).ToListAsync();
        return View(new List<SerialNoPartBoxCanRow>());
    }

    [HttpGet]
    public Task<IActionResult> MapSerialNoPartBoxCan() => SerialNoPartBoxCan();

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

    // 5. Màn thay thế mã thùng / mã hộp KCS (CanBoxReplace.cshtml)
    [HttpGet]
    public async Task<IActionResult> CanBoxReplace(bool isSenVoi = true)
    {
        var vm = new CanBoxReplaceCalcVm
        {
            DTimeImport = DateTime.Now.ToString("yyyyMMdd.HHmmss.fff"),
            IsSenVoi = isSenVoi
        };
        ViewBag.RawText = "";
        ViewBag.RecentLogs = await db.InvCanBoxReplaceLogs.AsNoTracking()
            .OrderByDescending(x => x.Id).Take(15).ToListAsync();
        return View(vm);
    }

    [HttpGet]
    public Task<IActionResult> MapCanBoxReplace(bool isSenVoi = true) => CanBoxReplace(isSenVoi);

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
}
