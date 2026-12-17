using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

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
    Task<byte[]> ExportTraceabilityBiExcelAsync();
    Task<byte[]> ExportTraceabilityBiPdfAsync();
    byte[] ExportTableExcel(TableExportRequest req);
    byte[] ExportTablePdf(TableExportRequest req);
}

public sealed class TraceExportService(AppDbContext db, ITenantContext tenant) : ITraceExportService
{

    public async Task<byte[]> ExportTraceExcelAsync()
    {
        var units = await db.Units
            .AsNoTracking()
            .Include(u => u.Product)
            .Include(u => u.Events)
            .OrderByDescending(u => u.CreatedAt)
            .ToListAsync();

        var serials = await db.InvBalanceSerials
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(2000)
            .ToListAsync();

        var events = await db.Events
            .AsNoTracking()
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
            .AsNoTracking()
            .Include(u => u.Product)
            .Include(u => u.Events)
            .OrderByDescending(u => u.CreatedAt)
            .Take(80)
            .ToListAsync();
        var serials = await db.InvBalanceSerials
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(80)
            .ToListAsync();
        var totalSerials = await db.InvBalanceSerials.CountAsync();
        var totalEvents = await db.Events.CountAsync();

        var stageSummary = Enum.GetValues<EventType>()
            .Select(st => (Label: Ui.Stage(st).text, Value: units.Count(u => u.LastStage == st).ToString()))
            .ToList();

        using var pdf = new ManagedPdfWriter(
            topLabel: "MINITRACE GS1 & SERIAL INVENTORY",
            title: "BÁO CÁO TRUY XUẤT NGUỒN GỐC 8 CHẶNG & TỒN SERIAL",
            subtitle: $"Đơn vị: {orgName}  |  Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            metaRight: $"SP: {prodCount}  |  Lô: {units.Count}\nSự kiện: {totalEvents}  |  Serial: {totalSerials}",
            footerLeft: "Hệ thống Truy xuất Nguồn gốc 8 chặng & Tồn Serial — MiniTrace (PdfSharpCore)",
            landscape: true);

        pdf.AddSectionHeading("1. Tổng hợp phễu Chuỗi truy xuất 8 chặng GS1");
        pdf.AddKpiRow(stageSummary);

        pdf.AddSectionHeading($"2. Danh sách Đơn vị / Lô truy xuất ({units.Count})");
        pdf.AddTable(
            ["Mã truy xuất", "Sản phẩm", "Số lô", "Chặng hiện tại", "Sự kiện", "Cảnh báo"],
            [1.6, 2.5, 1.3, 1.2, 0.8, 1.1],
            units.Select(u => (IReadOnlyList<string>)
            [
                u.Code, u.Product?.Name ?? "—", u.LotNo,
                u.LastStage.HasValue ? Ui.Stage(u.LastStage.Value).text : "—",
                u.Events.Count.ToString(),
                u.FlagRecall == "1" ? "THU HỒI" : "Bình thường"
            ]).ToList(),
            [false, false, false, false, true, false],
            units.Select(u => u.FlagRecall == "1").ToList());

        if (serials.Count > 0)
        {
            pdf.AddSectionHeading($"3. Tồn kho Serial chi tiết ({serials.Count} dòng gần nhất)");
            pdf.AddTable(
                ["Kho", "Mã SP", "Serial thực tế", "Mã hộp", "Mã thùng", "Đại lý", "Trạng thái"],
                [0.9, 1.1, 1.8, 1.1, 1.1, 1.0, 1.0],
                serials.Select(s => (IReadOnlyList<string>)
                [
                    s.InvCode, s.PartCode, s.SerialNo_Actual,
                    s.BoxNo ?? "—", s.CanNo ?? "—", s.AgentCode ?? "—",
                    s.FlagRecall == "1" ? "Thu hồi" : s.FlagSales == "1" ? "Đã bán" : s.FlagNG == "1" ? "Lỗi NG" : "Tồn kho"
                ]).ToList(),
                warnRows: serials.Select(s => s.FlagRecall == "1" || s.FlagNG == "1").ToList());
        }

        return pdf.Finish();
    }

    public async Task<byte[]> ExportTraceabilityBiExcelAsync()
    {
        var bi = await TraceService.ComputeTraceabilityBiAsync(db);
        using var wb = new XLWorkbook();

        var wsKpi = wb.Worksheets.Add("TongQuan_BI");
        WriteHeader(wsKpi, ["Nhóm chỉ số", "Chỉ tiêu", "Giá trị", "Tỷ lệ / Ghi chú"], [26, 36, 18, 34]);
        var kpis = new (string Group, string Label, object Val, string Note)[]
        {
            ("Truy xuất 8 chặng GS1", "Tổng sản phẩm GS1", bi.TotalProducts, "Danh mục sản phẩm công bố"),
            ("Truy xuất 8 chặng GS1", "Tổng đơn vị / Lô truy xuất", bi.TotalTraceUnits, "TraceUnit đang theo dõi"),
            ("Truy xuất 8 chặng GS1", "Tổng sự kiện CTE/KDE", bi.TotalEvents, "Tổng dấu mốc chuỗi cung ứng"),
            ("Truy xuất 8 chặng GS1", "Đạt đủ 8/8 chặng chuẩn GS1", bi.EpcisFullChainRatePct, "% đơn vị hoàn tất 8/8 chặng"),
            ("Phân cấp Đóng gói GS1", "Tổng số Tem Serial", bi.TotalSerials, "Inv_InventoryBalanceSerial"),
            ("Phân cấp Đóng gói GS1", "Đóng Hộp (Box)", bi.BoxedSerials, $"{bi.BoxCoveragePct}% đã ghép Box"),
            ("Phân cấp Đóng gói GS1", "Đóng Thùng (Carton)", bi.CartonedSerials, $"{bi.CartonCoveragePct}% đã ghép CanNo"),
            ("Phân cấp Đóng gói GS1", "Đóng Pallet (SSCC-18)", bi.PalletedSerials, $"{bi.PalletCoveragePct}% trên {bi.TotalPallets} Pallet"),
            ("Phân phối & Bảo hành", "Serial đã xuất đại lý", bi.DispatchedSerials, "FlagSales = 1"),
            ("Phân phối & Bảo hành", "Lượt kích hoạt bảo hành PIN", bi.TotalWarrantyActivations, "Inv_WarrantyActivationLog"),
            ("Kiểm soát Thu hồi & NG", "Lô truy xuất đang Thu hồi", bi.RecalledUnits, "Cảnh báo NTD khi quét QR"),
            ("Kiểm soát Thu hồi & NG", "Tem Serial Thu hồi / Khóa", bi.RecalledSerials, $"Kèm {bi.NgSerials} tem lỗi NG")
        };
        for (int i = 0; i < kpis.Length; i++)
        {
            int r = i + 2;
            wsKpi.Cell(r, 1).Value = kpis[i].Group;
            wsKpi.Cell(r, 2).Value = kpis[i].Label;
            SetCellValue(wsKpi.Cell(r, 3), kpis[i].Val);
            wsKpi.Cell(r, 4).Value = kpis[i].Note;
            StyleDataRow(wsKpi, r, 4, i % 2 == 1);
        }

        var wsPart = wb.Worksheets.Add("ChiTiet_SanPham_GS1");
        WriteHeader(wsPart,
            ["Mã SP", "Tên sản phẩm", "Nhóm VL", "Tổng Serial", "Đóng Hộp", "Đóng Thùng", "Đóng Pallet", "Đã xuất", "Thu hồi", "Lỗi NG", "Bảo hành"],
            [16, 30, 10, 14, 12, 12, 12, 12, 12, 10, 12]);
        for (int i = 0; i < bi.TopParts.Count; i++)
        {
            var p = bi.TopParts[i];
            int r = i + 2;
            wsPart.Cell(r, 1).Value = p.PartCode;
            wsPart.Cell(r, 2).Value = p.PartName;
            wsPart.Cell(r, 3).Value = p.PMType;
            wsPart.Cell(r, 4).Value = p.TotalSerials;
            wsPart.Cell(r, 5).Value = p.BoxedCount;
            wsPart.Cell(r, 6).Value = p.CartonedCount;
            wsPart.Cell(r, 7).Value = p.PalletedCount;
            wsPart.Cell(r, 8).Value = p.DispatchedCount;
            wsPart.Cell(r, 9).Value = p.RecalledCount;
            wsPart.Cell(r, 10).Value = p.NgCount;
            wsPart.Cell(r, 11).Value = p.WarrantyCount;
            StyleDataRow(wsPart, r, 11, i % 2 == 1);
        }

        var wsAgent = wb.Worksheets.Add("PhanPhoi_DaiLy");
        WriteHeader(wsAgent,
            ["Mã Đại lý", "Tên Đại lý", "Tỉnh", "Số Serial", "Số Thùng", "Số Pallet SSCC", "Đang Thu hồi"],
            [16, 32, 10, 14, 14, 16, 14]);
        for (int i = 0; i < bi.TopAgents.Count; i++)
        {
            var a = bi.TopAgents[i];
            int r = i + 2;
            wsAgent.Cell(r, 1).Value = a.AgentCode;
            wsAgent.Cell(r, 2).Value = a.AgentName;
            wsAgent.Cell(r, 3).Value = a.ProvinceCode;
            wsAgent.Cell(r, 4).Value = a.SerialCount;
            wsAgent.Cell(r, 5).Value = a.CartonCount;
            wsAgent.Cell(r, 6).Value = a.PalletCount;
            wsAgent.Cell(r, 7).Value = a.RecalledCount;
            StyleDataRow(wsAgent, r, 7, i % 2 == 1);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportTraceabilityBiPdfAsync()
    {
        var orgName = await ResolveOrgNameAsync();
        var bi = await TraceService.ComputeTraceabilityBiAsync(db);

        using var pdf = new ManagedPdfWriter(
            topLabel: "MINITRACE ENTERPRISE SUPPLY CHAIN BI",
            title: "BÁO CÁO BI TRUY XUẤT CHUỖI CUNG ỨNG GS1 & ĐÓNG GÓI PALLET",
            subtitle: $"Đơn vị: {orgName}  |  Ngày tổng hợp: {bi.GeneratedAt:dd/MM/yyyy HH:mm}",
            metaRight: $"Serial: {bi.TotalSerials} · Pallet: {bi.TotalPallets}\nĐủ 8 chặng: {bi.EpcisFullChainRatePct}%",
            footerLeft: "Báo cáo BI Truy xuất Chuỗi Cung ứng GS1 — MiniTrace (PdfSharpCore)",
            landscape: true);

        pdf.AddSectionHeading("1. Phễu đạt chặng EPCIS (8/8 chặng chuẩn GS1)");
        pdf.AddKpiRow(bi.StageFunnel.Select(st => (st.StageName, $"{st.UnitCount} ({st.SharePct}%)")).ToList());

        pdf.AddSectionHeading($"2. Tổng hợp Theo Sản phẩm & Phân cấp Đóng gói ({bi.TopParts.Count} mã SP)");
        pdf.AddTable(
            ["Mã SP", "Tên sản phẩm", "Tổng", "Hộp", "Thùng", "Pallet", "Đã xuất", "Thu hồi", "BH PIN"],
            [1.1, 2.3, 0.7, 0.7, 0.7, 0.7, 0.8, 0.8, 0.8],
            bi.TopParts.Select(p => (IReadOnlyList<string>)
            [
                p.PartCode, p.PartName, p.TotalSerials.ToString(), p.BoxedCount.ToString(),
                p.CartonedCount.ToString(), p.PalletedCount.ToString(), p.DispatchedCount.ToString(),
                p.RecalledCount.ToString(), p.WarrantyCount.ToString()
            ]).ToList(),
            [false, false, true, true, true, true, true, true, true]);

        if (bi.TopAgents.Count > 0)
        {
            pdf.AddSectionHeading($"3. Độ phủ Phân phối Đại lý & Tác động Thu hồi ({bi.TopAgents.Count} đại lý)");
            pdf.AddTable(
                ["Mã ĐL", "Tên Đại lý", "Tỉnh", "Số Serial", "Số Thùng", "Pallet", "Thu hồi"],
                [1.1, 2.4, 0.7, 0.9, 0.9, 0.9, 0.9],
                bi.TopAgents.Select(a => (IReadOnlyList<string>)
                [
                    a.AgentCode, a.AgentName, a.ProvinceCode, a.SerialCount.ToString(),
                    a.CartonCount.ToString(), a.PalletCount.ToString(), a.RecalledCount.ToString()
                ]).ToList(),
                [false, false, false, true, true, true, true]);
        }

        return pdf.Finish();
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

        using var pdf = new ManagedPdfWriter(
            topLabel: "MINITRACE GS1 & SERIAL INVENTORY",
            title: title,
            subtitle: subtitle,
            metaRight: $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}\nSố cột: {headers.Count} · Số dòng: {rows.Count}",
            footerLeft: "Hệ thống Truy xuất Nguồn gốc & Tồn Serial — MiniTrace (PdfSharpCore)",
            landscape: headers.Count > 6);

        var weights = new double[headers.Count];
        for (int i = 0; i < headers.Count; i++)
            weights[i] = req.ColumnWidths != null && i < req.ColumnWidths.Count && req.ColumnWidths[i] > 0 ? req.ColumnWidths[i] : 1.0;

        var tableRows = rows.Select(r => (IReadOnlyList<string>)Enumerable.Range(0, headers.Count).Select(c => Stringify(c < r.Count ? r[c] : null)).ToList()).ToList();
        pdf.AddTable(headers, weights, tableRows);
        return pdf.Finish();
    }

    private async Task<string> ResolveOrgNameAsync()
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == tenant.OrgId);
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
