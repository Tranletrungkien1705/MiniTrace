using Microsoft.AspNetCore.Mvc;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

[ApiController]
[Route("api/v1/export")]
public class ExportController(ITraceExportService svc) : ControllerBase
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

    private static string EnsureExt(string name, string ext)
        => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? name : name + ext;
}
