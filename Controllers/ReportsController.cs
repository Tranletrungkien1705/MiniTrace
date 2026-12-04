using System.Text;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// Port 1:1 cụm 3 màn báo cáo tồn kho từ idn.iNOS.InBrand.V10.web/Controllers/ReportsController.cs:
/// - RptInvFInventoryOutFGSum (Báo cáo xuất kho)
/// - RptInvInventoryBalanceMonth (Báo cáo xuất - nhập - tồn)
/// - RptInvFInventoryInFGSum (Báo cáo nhập kho)
/// </summary>
public class ReportsController(IInventoryReportAndSerialService svc) : Controller
{
    // 1. Báo cáo xuất kho (RptInvFInventoryOutFGSum.cshtml)
    [HttpGet]
    public async Task<IActionResult> RptInvFInventoryOutFGSum(
        string? partcode = "", string? agentcode = "", string? fromdate = "", string? todate = "", string? init = "search")
    {
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        var defaultFrom = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-dd");
        if (string.IsNullOrWhiteSpace(fromdate)) fromdate = defaultFrom;
        if (string.IsNullOrWhiteSpace(todate)) todate = today;

        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListAgent = await svc.GetActiveAgentsAsync();
        ViewBag.PartCode = partcode ?? "";
        ViewBag.AgentCode = agentcode ?? "";
        ViewBag.FromDate = fromdate;
        ViewBag.ToDate = todate;

        var list = string.Equals(init, "init", StringComparison.OrdinalIgnoreCase)
            ? new List<RptInvFInventoryOutFGSumRow>()
            : await svc.GetRptInvFInventoryOutFGSumAsync(partcode, agentcode, fromdate, todate);

        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ExportRptInvFInventoryOutFGSum(
        string? partcode = "", string? agentcode = "", string? fromdate = "", string? todate = "")
    {
        var list = await svc.GetRptInvFInventoryOutFGSumAsync(partcode, agentcode, fromdate, todate);
        var csv = svc.BuildCsv(list, [
            ("Kho", x => x.InvCode),
            ("Mã đơn vị", x => x.DLCode),
            ("Mã sản phẩm", x => x.PartCode),
            ("Tên sản phẩm", x => x.PartName),
            ("Đại lý", x => x.AgentCode),
            ("Tên đại lý", x => x.AgentName),
            ("Số lượng", x => x.TotalQtyOut),
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"RptInvFInventoryOutFGSum_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    // 2. Báo cáo xuất - nhập - tồn theo tháng (RptInvInventoryBalanceMonth.cshtml)
    [HttpGet]
    public async Task<IActionResult> RptInvInventoryBalanceMonth(
        string? fmonth = "", string? tmonth = "", string? init = "search")
    {
        if (string.IsNullOrWhiteSpace(fmonth))
            fmonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-1).ToString("yyyy-MM");
        if (string.IsNullOrWhiteSpace(tmonth))
            tmonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM");

        ViewBag.FMonth = fmonth;
        ViewBag.TMonth = tmonth;

        var list = string.Equals(init, "init", StringComparison.OrdinalIgnoreCase)
            ? new List<RptInventoryBalanceMonthRow>()
            : await svc.GetRptInvInventoryBalanceMonthAsync(fmonth, tmonth);

        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ExportRptInvInventoryBalanceMonth(string? fmonth = "", string? tmonth = "")
    {
        var list = await svc.GetRptInvInventoryBalanceMonthAsync(fmonth, tmonth);
        var csv = svc.BuildCsv(list, [
            ("Mã kho", x => x.InvCode),
            ("Mã vật tư", x => x.PartCode),
            ("Tên vật tư", x => x.PartName),
            ("Mã loại vật tư", x => x.PartType),
            ("Tên loại vật tư", x => x.PartTypeName),
            ("Tồn đầu", x => x.TotalQtyInvBegin),
            ("Số lượng nhập", x => x.TotalQtyIn),
            ("Số lượng xuất", x => x.TotalQtyOut),
            ("Tồn cuối", x => x.TotalQtyInvEnd),
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"RptInvInventoryBalanceMonth_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    // 3. Báo cáo nhập kho (RptInvFInventoryInFGSum.cshtml)
    [HttpGet]
    public async Task<IActionResult> RptInvFInventoryInFGSum(
        string? partcode = "", string? fromdate = "", string? todate = "", string? init = "search")
    {
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        var defaultFrom = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-dd");
        if (string.IsNullOrWhiteSpace(fromdate)) fromdate = defaultFrom;
        if (string.IsNullOrWhiteSpace(todate)) todate = today;

        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.PartCode = partcode ?? "";
        ViewBag.FromDate = fromdate;
        ViewBag.ToDate = todate;

        var list = string.Equals(init, "init", StringComparison.OrdinalIgnoreCase)
            ? new List<RptInvFInventoryInFGSumRow>()
            : await svc.GetRptInvFInventoryInFGSumAsync(partcode, fromdate, todate);

        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ExportRptInvFInventoryInFGSum(
        string? partcode = "", string? fromdate = "", string? todate = "")
    {
        var list = await svc.GetRptInvFInventoryInFGSumAsync(partcode, fromdate, todate);
        var csv = svc.BuildCsv(list, [
            ("Kho", x => x.InvCode),
            ("Mã đơn vị", x => x.DLCode),
            ("Mã sản phẩm", x => x.PartCode),
            ("Tên sản phẩm", x => x.PartName),
            ("Số lượng nhập", x => x.TotalQtyIn),
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"RptInvFInventoryInFGSum_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    // 4. Báo cáo tồn kho hiện tại (RptInvBalanceSerial.cshtml — port 1:1 ReportsController.cs:263-380)
    [HttpGet]
    public async Task<IActionResult> RptInvBalanceSerial(
        string? partcode = "", string? invcode = "", string? init = "search")
    {
        ViewBag.ListPart = await svc.GetActivePartsAsync();
        ViewBag.ListInventory = await svc.GetActiveInventoriesAsync();
        ViewBag.PartCode = partcode ?? "";
        ViewBag.InvCode = invcode ?? "";

        var list = string.Equals(init, "init", StringComparison.OrdinalIgnoreCase)
            ? new List<RptInvBalanceSerialRow>()
            : await svc.GetRptInvBalanceSerialAsync(partcode, invcode);

        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ExportRptInvBalanceSerial(string? partcode = "", string? invcode = "")
    {
        var list = await svc.GetRptInvBalanceSerialAsync(partcode, invcode);
        var csv = svc.BuildCsv(list, [
            ("Mã kho", x => x.InvCode),
            ("Mã sản phẩm", x => x.PartCode),
            ("Tên sản phẩm", x => x.PartName),
            ("Số lượng tồn", x => x.QtyPlanTotal),
        ]);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"RptInvBalanceSerial_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }
}
