using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/export")]
public class ExportController(ITraceExportService svc, IInventoryReportAndSerialService invSvc) : ControllerBase
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfMime = "application/pdf";

    [HttpGet("trace.xlsx")]
    public async Task<IActionResult> ExportTraceExcel()
    {
        var bytes = await svc.ExportTraceExcelAsync();
        return File(bytes, XlsxMime, $"MiniTrace-Report-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("trace.pdf")]
    public async Task<IActionResult> ExportTracePdf()
    {
        var bytes = await svc.ExportTracePdfAsync();
        return File(bytes, PdfMime, $"MiniTrace-Report-{DateTime.Now:yyyyMMdd}.pdf");
    }

    [HttpPost("table.xlsx")]
    public IActionResult ExportTableExcel([FromBody] TableExportRequest req)
    {
        if (req.Headers == null || req.Headers.Count == 0)
            return BadRequest(new { error = "Cần danh sách cột Headers." });
        var bytes = svc.ExportTableExcel(req);
        var fname = string.IsNullOrWhiteSpace(req.FileName) ? "minitrace-export.xlsx" : EnsureExt(req.FileName, ".xlsx");
        return File(bytes, XlsxMime, fname);
    }

    [HttpPost("table.pdf")]
    public IActionResult ExportTablePdf([FromBody] TableExportRequest req)
    {
        if (req.Headers == null || req.Headers.Count == 0)
            return BadRequest(new { error = "Cần danh sách cột Headers." });
        var bytes = svc.ExportTablePdf(req);
        var fname = string.IsNullOrWhiteSpace(req.FileName) ? "minitrace-export.pdf" : EnsureExt(req.FileName, ".pdf");
        return File(bytes, PdfMime, fname);
    }

    [HttpGet("/api/v1/reports/inv-balance-serial/export.{ext}")]
    public async Task<IActionResult> ExportRptInvBalanceSerial(string ext, [FromQuery] string? partCode, [FromQuery] string? invCode)
    {
        var rows = await invSvc.GetRptInvBalanceSerialAsync(partCode, invCode);
        var req = new TableExportRequest(
            "Báo cáo Tồn kho Serial hiện tại",
            $"Kho: {(string.IsNullOrWhiteSpace(invCode) ? "Tất cả" : invCode)} | Số dòng: {rows.Count}",
            "RptInvBalanceSerial",
            ["Kho", "Tên kho", "Mã SP", "Tên SP", "Loại", "Tổng OK", "Khả dụng OK", "Tồn kế hoạch"],
            rows.Select(r => new List<object?> { r.InvCode, r.InvName, r.PartCode, r.PartName, r.PartType, r.QtyTotalOK, r.QtyAvailOK, r.QtyPlanTotal }).ToList(),
            null);
        return ReturnExportFile(req, ext);
    }

    [HttpGet("/api/v1/reports/inv-in-fg-sum/export.{ext}")]
    public async Task<IActionResult> ExportRptInvInFGSum(string ext, [FromQuery] string? partCode, [FromQuery] string? fromDate, [FromQuery] string? toDate)
    {
        var rows = await invSvc.GetRptInvFInventoryInFGSumAsync(partCode, fromDate, toDate);
        var req = new TableExportRequest(
            "Báo cáo Nhập kho Thành phẩm Tổng hợp",
            $"Số dòng: {rows.Count} | Tổng SL nhập: {rows.Sum(r => r.TotalQtyIn)}",
            "RptInvFInventoryInFGSum",
            ["Kho", "Đơn vị", "Mã SP", "Tên sản phẩm", "Tổng SL nhập"],
            rows.Select(r => new List<object?> { r.InvCode, r.DLCode, r.PartCode, r.PartName, r.TotalQtyIn }).ToList(),
            null);
        return ReturnExportFile(req, ext);
    }

    [HttpGet("/api/v1/reports/inv-out-fg-sum/export.{ext}")]
    public async Task<IActionResult> ExportRptInvOutFGSum(string ext, [FromQuery] string? partCode, [FromQuery] string? agentCode, [FromQuery] string? fromDate, [FromQuery] string? toDate)
    {
        var rows = await invSvc.GetRptInvFInventoryOutFGSumAsync(partCode, agentCode, fromDate, toDate);
        var req = new TableExportRequest(
            "Báo cáo Xuất kho Thành phẩm Tổng hợp",
            $"Số dòng: {rows.Count} | Tổng SL xuất: {rows.Sum(r => r.TotalQtyOut)}",
            "RptInvFInventoryOutFGSum",
            ["Kho", "Mã ĐL", "Tên đại lý", "Mã SP", "Tên sản phẩm", "Tổng SL xuất"],
            rows.Select(r => new List<object?> { r.InvCode, r.AgentCode, r.AgentName, r.PartCode, r.PartName, r.TotalQtyOut }).ToList(),
            null);
        return ReturnExportFile(req, ext);
    }

    [HttpGet("/api/v1/reports/inv-balance-month/export.{ext}")]
    public async Task<IActionResult> ExportRptInvBalanceMonth(string ext, [FromQuery] string? fmonth, [FromQuery] string? tmonth)
    {
        var rows = await invSvc.GetRptInvInventoryBalanceMonthAsync(fmonth, tmonth);
        var req = new TableExportRequest(
            "Báo cáo Xuất - Nhập - Tồn theo tháng",
            $"Kỳ: {fmonth ?? "hiện tại"} -> {tmonth ?? "hiện tại"} | Số dòng: {rows.Count}",
            "RptInvInventoryBalanceMonth",
            ["Kho", "Mã SP", "Tên vật tư", "Loại", "Tồn đầu", "SL Nhập", "SL Xuất", "Tồn cuối"],
            rows.Select(r => new List<object?> { r.InvCode, r.PartCode, r.PartName, r.PartTypeName, r.TotalQtyInvBegin, r.TotalQtyIn, r.TotalQtyOut, r.TotalQtyInvEnd }).ToList(),
            null);
        return ReturnExportFile(req, ext);
    }

    [HttpGet("/api/v1/reports/traceability-bi/export.{ext}")]
    public async Task<IActionResult> ExportTraceabilityBi(string ext)
    {
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(await svc.ExportTraceabilityBiPdfAsync(), PdfMime, $"MiniTrace-SupplyChain-BI-{DateTime.Now:yyyyMMdd}.pdf");
        return File(await svc.ExportTraceabilityBiExcelAsync(), XlsxMime, $"MiniTrace-SupplyChain-BI-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    private IActionResult ReturnExportFile(TableExportRequest req, string ext)
    {
        if (string.Equals(ext, "pdf", StringComparison.OrdinalIgnoreCase))
            return File(svc.ExportTablePdf(req), PdfMime, EnsureExt(req.FileName ?? "report", ".pdf"));
        return File(svc.ExportTableExcel(req), XlsxMime, EnsureExt(req.FileName ?? "report", ".xlsx"));
    }

    private static string EnsureExt(string name, string ext)
        => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? name : name + ext;
}
