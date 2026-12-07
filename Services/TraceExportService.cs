using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniTrace.Services;

public sealed record TableExportRequest(
    string? Title,
    string? Subtitle,
    string? FileName,
    List<string>? Headers,
    List<List<object?>>? Rows,
    List<double>? ColumnWidths);

public interface ITraceExportService
{
    Task<byte[]> ExportTraceExcelAsync();
    Task<byte[]> ExportTracePdfAsync();
    byte[] ExportTableExcel(TableExportRequest req);
    byte[] ExportTablePdf(TableExportRequest req);
}

public sealed class TraceExportService(AppDbContext db, ITenantContext tenant) : ITraceExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";

    static TraceExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportTraceExcelAsync()
    {
        var units = await db.Units
            .Include(u => u.Product)
            .Include(u => u.Events)
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        var serials = await db.InvBalanceSerials
            .OrderByDescending(s => s.Id)
            .Take(2000)
            .ToListAsync();

        var events = await db.Events
            .Include(e => e.Unit)
            .ThenInclude(u => u.Product)
            .OrderByDescending(e => e.OccurredAt)
            .Take(2000)
            .ToListAsync();

        using var wb = new XLWorkbook();

        // Sheet 1: Lô / Đơn vị truy xuất
        var wsUnits = wb.Worksheets.Add("Lo_TruyXuat");
        string[] unitHeaders = { "Mã truy xuất", "Mã SP", "Tên sản phẩm", "Số lô (LotNo)", "Chặng hiện tại", "Số sự kiện", "Thu hồi", "Lý do thu hồi", "Ngày tạo" };
        double[] unitWidths = { 22, 16, 30, 18, 18, 12, 12, 26, 18 };
        WriteHeader(wsUnits, unitHeaders, unitWidths);
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            int r = i + 2;
            wsUnits.Cell(r, 1).Value = u.Code;
            wsUnits.Cell(r, 2).Value = u.Product?.Code ?? "";
            wsUnits.Cell(r, 3).Value = u.Product?.Name ?? "—";
            wsUnits.Cell(r, 4).Value = u.LotNo;
            wsUnits.Cell(r, 5).Value = u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "Chưa ghi";
            wsUnits.Cell(r, 6).Value = u.Events.Count;
            wsUnits.Cell(r, 7).Value = u.FlagRecall == "1" ? "Thu hồi" : "Bình thường";
            wsUnits.Cell(r, 8).Value = u.RecallReason ?? "";
            wsUnits.Cell(r, 9).Value = u.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            StyleDataRow(wsUnits, r, unitHeaders.Length, i % 2 == 1);
        }

        // Sheet 2: Tồn kho Serial
        var wsSer = wb.Worksheets.Add("TonKho_Serial");
        string[] serHeaders = { "Kho", "Mã SP", "Số Serial", "Serial thực tế", "Số lô", "Mã hộp", "Mã thùng", "Đại lý", "Đóng hộp", "Đóng thùng", "Đã bán", "Lỗi NG", "Thu hồi", "Ngày SX" };
        double[] serWidths = { 14, 16, 20, 20, 16, 16, 16, 16, 10, 12, 10, 10, 12, 14 };
        WriteHeader(wsSer, serHeaders, serWidths);
        for (int i = 0; i < serials.Count; i++)
        {
            var s = serials[i];
            int r = i + 2;
            wsSer.Cell(r, 1).Value = s.InvCode;
            wsSer.Cell(r, 2).Value = s.PartCode;
            wsSer.Cell(r, 3).Value = s.SerialNo;
            wsSer.Cell(r, 4).Value = s.SerialNo_Actual;
            wsSer.Cell(r, 5).Value = s.PartLotNo ?? "";
            wsSer.Cell(r, 6).Value = s.BoxNo ?? "";
            wsSer.Cell(r, 7).Value = s.CanNo ?? "";
            wsSer.Cell(r, 8).Value = s.AgentCode ?? "";
            wsSer.Cell(r, 9).Value = s.FlagBox == "1" ? "Có" : "Không";
            wsSer.Cell(r, 10).Value = s.FlagCan == "1" ? "Có" : "Không";
            wsSer.Cell(r, 11).Value = s.FlagSales == "1" ? "Đã bán" : "Tồn";
            wsSer.Cell(r, 12).Value = s.FlagNG == "1" ? "NG" : "OK";
            wsSer.Cell(r, 13).Value = s.FlagRecall == "1" ? "Thu hồi" : "Bình thường";
            wsSer.Cell(r, 14).Value = s.ProductionDate ?? "";
            StyleDataRow(wsSer, r, serHeaders.Length, i % 2 == 1);
        }

        // Sheet 3: Nhật ký quét / Sự kiện 8 chặng
        var wsLog = wb.Worksheets.Add("NhatKy_SuKien_Quet");
        string[] logHeaders = { "Mã truy xuất", "Số lô", "Sản phẩm", "Chặng (CTE)", "Địa điểm", "Đơn vị thực hiện", "Thời gian", "Ghi chú" };
        double[] logWidths = { 22, 16, 28, 16, 24, 22, 18, 28 };
        WriteHeader(wsLog, logHeaders, logWidths);
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            int r = i + 2;
            wsLog.Cell(r, 1).Value = e.Unit?.Code ?? $"#{e.UnitId}";
            wsLog.Cell(r, 2).Value = e.Unit?.LotNo ?? "";
            wsLog.Cell(r, 3).Value = e.Unit?.Product?.Name ?? "—";
            wsLog.Cell(r, 4).Value = Ui.Stage(e.Type).text;
            wsLog.Cell(r, 5).Value = e.Location;
            wsLog.Cell(r, 6).Value = e.Actor;
            wsLog.Cell(r, 7).Value = e.OccurredAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            wsLog.Cell(r, 8).Value = e.Note ?? "";
            StyleDataRow(wsLog, r, logHeaders.Length, i % 2 == 1);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportTracePdfAsync()
    {
        var orgName = await ResolveOrgNameAsync();
        var prodCount = await db.Products.CountAsync();
        var units = await db.Units
            .Include(u => u.Product)
            .Include(u => u.Events)
            .OrderByDescending(u => u.CreatedAt)
            .Take(80)
            .ToListAsync();
        var serials = await db.InvBalanceSerials
            .OrderByDescending(s => s.Id)
            .Take(80)
            .ToListAsync();
        var totalSerials = await db.InvBalanceSerials.CountAsync();
        var totalEvents = await db.Events.CountAsync();

        var stageSummary = Enum.GetValues<EventType>()
            .Select(st => new { Stage = Ui.Stage(st).text, Count = units.Count(u => u.LastStage == st) })
            .ToList();

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(22);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#1E293B"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BÁO CÁO TRUY XUẤT NGUỒN GỐC 8 CHẶNG & TỒN SERIAL").FontSize(14).Bold().FontColor("#0F766E");
                            c.Item().Text($"Đơn vị: {orgName}  |  Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor("#475569");
                        });
                        row.ConstantItem(260).AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text("MiniTrace GS1 & Serial Inventory").FontSize(9).Bold().FontColor("#0F766E");
                            c.Item().AlignRight().Text($"SP: {prodCount}  |  Lô: {units.Count}  |  Sự kiện: {totalEvents}  |  Serial: {totalSerials}").FontSize(8).FontColor("#64748B");
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.2f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text("1. Tổng hợp phễu Chuỗi truy xuất 8 chặng GS1").FontSize(10).Bold().FontColor("#0F766E");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            for (int i = 0; i < stageSummary.Count; i++) cols.RelativeColumn();
                        });
                        table.Header(h =>
                        {
                            foreach (var st in stageSummary)
                                h.Cell().Background("#0F766E").Padding(4).AlignCenter().Text(st.Stage).FontColor("#FFFFFF").Bold().FontSize(7.5f);
                        });
                        foreach (var st in stageSummary)
                        {
                            table.Cell().Border(0.5f).BorderColor("#CBD5E1").Padding(5).AlignCenter().Text(st.Count.ToString()).Bold();
                        }
                    });

                    col.Item().Text($"2. Danh sách Đơn vị / Lô truy xuất ({units.Count})").FontSize(10).Bold().FontColor("#0F766E");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(115);
                            cols.RelativeColumn(2f);
                            cols.ConstantColumn(95);
                            cols.ConstantColumn(85);
                            cols.ConstantColumn(55);
                            cols.ConstantColumn(80);
                        });
                        table.Header(h =>
                        {
                            foreach (var t in new[] { "Mã truy xuất", "Sản phẩm", "Số lô", "Chặng hiện tại", "Sự kiện", "Cảnh báo" })
                                h.Cell().Background("#0F766E").Padding(5).Text(t).FontColor("#FFFFFF").Bold().FontSize(8);
                        });
                        for (int i = 0; i < units.Count; i++)
                        {
                            var u = units[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(u.Code).Bold();
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(u.Product?.Name ?? "—");
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(u.LotNo);
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "—");
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).AlignRight().Text(u.Events.Count.ToString());
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(u.FlagRecall == "1" ? "THU HỒI" : "Bình thường");
                        }
                    });

                    if (serials.Count > 0)
                    {
                        col.Item().Text($"3. Tồn kho Serial chi tiết ({serials.Count} dòng gần nhất)").FontSize(10).Bold().FontColor("#0F766E");
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(65);
                                cols.ConstantColumn(85);
                                cols.RelativeColumn(1.4f);
                                cols.ConstantColumn(80);
                                cols.ConstantColumn(80);
                                cols.ConstantColumn(70);
                                cols.ConstantColumn(70);
                            });
                            table.Header(h =>
                            {
                                foreach (var t in new[] { "Kho", "Mã SP", "Serial thực tế", "Mã hộp", "Mã thùng", "Đại lý", "Trạng thái" })
                                    h.Cell().Background("#0F766E").Padding(5).Text(t).FontColor("#FFFFFF").Bold().FontSize(8);
                            });
                            for (int i = 0; i < serials.Count; i++)
                            {
                                var s = serials[i];
                                var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                                var status = s.FlagRecall == "1" ? "Thu hồi" : s.FlagSales == "1" ? "Đã bán" : s.FlagNG == "1" ? "Lỗi NG" : "Tồn kho";
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.InvCode);
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.PartCode);
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.SerialNo_Actual).Bold();
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.BoxNo ?? "—");
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.CanNo ?? "—");
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(s.AgentCode ?? "—");
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(status);
                            }
                        });
                    }
                });

                page.Footer().Row(r =>
                {
                    r.RelativeItem().Text("Hệ thống Truy xuất Nguồn gốc 8 chặng & Tồn Serial — MiniTrace").FontSize(7.5f).FontColor("#64748B");
                    r.ConstantItem(120).AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(7.5f).FontColor("#64748B");
                        x.CurrentPageNumber().FontSize(7.5f).FontColor("#64748B");
                        x.Span(" / ").FontSize(7.5f).FontColor("#64748B");
                        x.TotalPages().FontSize(7.5f).FontColor("#64748B");
                    });
                });
            });
        });

        return doc.GeneratePdf();
    }

    public byte[] ExportTableExcel(TableExportRequest req)
    {
        var headers = req.Headers ?? new List<string>();
        var rows = req.Rows ?? new List<List<object?>>();
        var sheetName = SanitizeSheetName(string.IsNullOrWhiteSpace(req.Title) ? "DuLieu" : req.Title);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        var widths = new double[headers.Count];
        for (int c = 0; c < headers.Count; c++)
        {
            widths[c] = req.ColumnWidths != null && c < req.ColumnWidths.Count && req.ColumnWidths[c] > 0
                ? req.ColumnWidths[c]
                : Math.Clamp((headers[c]?.Length ?? 10) + 8, 14, 40);
        }

        WriteHeader(ws, headers.ToArray(), widths);
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            int excelRow = r + 2;
            for (int c = 0; c < headers.Count; c++)
                SetCellValue(ws.Cell(excelRow, c + 1), c < row.Count ? row[c] : null);
            StyleDataRow(ws, excelRow, headers.Count, r % 2 == 1);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportTablePdf(TableExportRequest req)
    {
        var headers = req.Headers ?? new List<string>();
        var rows = req.Rows ?? new List<List<object?>>();
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO DỮ LIỆU MINITRACE" : req.Title.Trim();
        var subtitle = string.IsNullOrWhiteSpace(req.Subtitle)
            ? $"Tổng số dòng: {rows.Count}  |  Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}"
            : req.Subtitle.Trim();

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(headers.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(22);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#1E293B"));

                page.Header().Column(col =>
                {
                    col.Item().Text(title).FontSize(13).Bold().FontColor("#0F766E");
                    col.Item().Text(subtitle).FontSize(8).FontColor("#64748B");
                    col.Item().PaddingTop(5).LineHorizontal(1.2f).LineColor("#0F766E");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        for (int i = 0; i < headers.Count; i++)
                        {
                            if (req.ColumnWidths != null && i < req.ColumnWidths.Count && req.ColumnWidths[i] > 0)
                                cols.RelativeColumn((float)req.ColumnWidths[i]);
                            else
                                cols.RelativeColumn();
                        }
                    });
                    table.Header(h =>
                    {
                        foreach (var hdr in headers)
                            h.Cell().Background("#0F766E").Padding(5).Text(hdr).FontColor("#FFFFFF").Bold().FontSize(8);
                    });
                    for (int r = 0; r < rows.Count; r++)
                    {
                        var row = rows[r];
                        var bg = r % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                        for (int c = 0; c < headers.Count; c++)
                            table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(Stringify(c < row.Count ? row[c] : null));
                    }
                });

                page.Footer().Row(r =>
                {
                    r.RelativeItem().Text("Hệ thống Truy xuất Nguồn gốc & Tồn Serial — MiniTrace").FontSize(7.5f).FontColor("#64748B");
                    r.ConstantItem(120).AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(7.5f).FontColor("#64748B");
                        x.CurrentPageNumber().FontSize(7.5f).FontColor("#64748B");
                        x.Span(" / ").FontSize(7.5f).FontColor("#64748B");
                        x.TotalPages().FontSize(7.5f).FontColor("#64748B");
                    });
                });
            });
        });

        return doc.GeneratePdf();
    }

    private async Task<string> ResolveOrgNameAsync()
    {
        var org = await db.Orgs.FirstOrDefaultAsync(o => o.Id == tenant.OrgId);
        return org?.Name ?? "MiniTrace GS1";
    }

    private static void WriteHeader(IXLWorksheet ws, string[] headers, double[] widths)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Column(i + 1).Width = i < widths.Length ? widths[i] : 18;
        }
        var range = ws.Range(1, 1, 1, headers.Length);
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F766E");
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Font.Bold = true;
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Row(1).Height = 24;
        ws.SheetView.FreezeRows(1);
    }

    private static void StyleDataRow(IXLWorksheet ws, int rowIdx, int colCount, bool striped)
    {
        var r = ws.Range(rowIdx, 1, rowIdx, colCount);
        if (striped) r.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
        r.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        r.Style.Border.BottomBorderColor = XLColor.FromHtml("#E2E8F0");
        r.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
    }

    private static string SanitizeSheetName(string name)
    {
        foreach (var ch in new[] { ':', '\\', '/', '?', '*', '[', ']' })
            name = name.Replace(ch, '_');
        return name.Length > 31 ? name[..31] : name;
    }

    private static void SetCellValue(IXLCell cell, object? raw)
    {
        if (raw is null) { cell.Value = ""; return; }
        if (raw is JsonElement je)
        {
            switch (je.ValueKind)
            {
                case JsonValueKind.Number when je.TryGetDecimal(out var dec):
                    cell.Value = dec;
                    return;
                case JsonValueKind.True:
                    cell.Value = true;
                    return;
                case JsonValueKind.False:
                    cell.Value = false;
                    return;
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    cell.Value = "";
                    return;
                default:
                    cell.Value = je.ToString();
                    return;
            }
        }
        switch (raw)
        {
            case decimal d: cell.Value = d; break;
            case double dbl: cell.Value = dbl; break;
            case int i: cell.Value = i; break;
            case long l: cell.Value = l; break;
            case bool b: cell.Value = b; break;
            default: cell.Value = raw.ToString() ?? ""; break;
        }
    }

    private static string Stringify(object? raw)
    {
        if (raw is null) return "";
        if (raw is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                JsonValueKind.True => "Có",
                JsonValueKind.False => "Không",
                _ => je.ToString()
            };
        }
        return raw.ToString() ?? "";
    }
}
