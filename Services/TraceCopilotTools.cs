using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using VinaCore.Core;
using VinaCore.Core.Copilot;

namespace MiniTrace.Services;

public static class TracePlatformRegistration
{
    public static IServiceCollection AddMiniTraceVinaPlatform(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<IVinaCopilotTool, TraceSerialLotTool>();
        services.AddSingleton<IVinaCopilotTool, TraceSimulateLotRecallTool>();
        services.AddSingleton<IVinaCopilotTool, TraceListSupplierLotsPendingTool>();
        services.AddSingleton<IVinaCopilotTool, TraceCreateBalanceReconcileJobTool>();

        services.AddVinaCorePlatform(opts =>
        {
            opts.ConnectionString = connectionString;
            opts.SystemCode = "MiniTrace";
            opts.Persona = new VinaCopilotPersona(
                BotName: "TraceCopilot",
                SystemCode: "MiniTrace",
                RoleTitle: "Trợ lý QA/QC, Truy xuất GS1 & QL NCC",
                WelcomeMessage: "Xin chào! Tôi là TraceCopilot — trợ lý truy xuất nguồn gốc & kiểm soát chất lượng MiniTrace. Bạn có thể truy xuất mã Serial/Lô, mô phỏng thu hồi lô lỗi, xem lô NCC chờ duyệt bizSupplier hoặc chạy đối soát chốt tồn kho (có Thẻ Xác Nhận).",
                SuggestedPrompts:
                [
                    "Truy xuất nguồn gốc mã tem hoặc lô hàng",
                    "Xem danh sách lô nhà cung cấp chờ duyệt bizSupplier",
                    "Mô phỏng thu hồi lô hàng lỗi",
                    "Chạy đối soát cân đối tồn kho kỳ hiện tại"
                ],
                SystemInstruction: "Luôn trả lời chính xác dựa trên dữ liệu Serial, Lô, NCC bizSupplier và đối soát tồn kho ApprInvBal trong MiniTrace.");
            opts.ResolveActor = TraceActorAuth.ResolveActor;
        });

        return services;
    }
}

internal static partial class TraceToolHelpers
{
    public static string GetString(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrEmpty(s)) return s;
            }
        }
        return string.Empty;
    }

    public static string? ExtractTokenCode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = TokenCodeRegex().Match(raw);
        return m.Success ? m.Value : null;
    }

    public static string? ExtractPeriodCode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = PeriodCodeRegex().Match(raw);
        return m.Success ? m.Value : null;
    }

    [GeneratedRegex(@"\b[A-Z0-9]{2,8}[-_][A-Z0-9_-]{2,24}\b", RegexOptions.IgnoreCase)]
    private static partial Regex TokenCodeRegex();

    [GeneratedRegex(@"\b20\d{2}-\d{2}(?:-\d{2})?\b")]
    private static partial Regex PeriodCodeRegex();
}

public sealed class TraceSerialLotTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "trace_serial_lot";
    public string DisplayName => "Truy xuất nguồn gốc Serial / Lô";
    public string Description => "Tra cứu đầy đủ hành trình chuỗi cung ứng GS1 theo mã Serial, QR, Thùng, Hộp hoặc Lô sản xuất.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["QA/QC", "QL NCC", "Admin", "Guest"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("code", "string", "Mã Serial, QR, Lô hoặc Thùng cần truy xuất", false),
        new("query", "string", "Từ khóa tìm kiếm mã truy xuất", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["truy xuat", "serial", "nguon goc", "ma tem", "trace", "qr", "lo hang", "pallet"];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var traceSvc = scope.ServiceProvider.GetRequiredService<ITraceService>();

        var code = TraceToolHelpers.GetString(arguments, "code");
        var query = TraceToolHelpers.GetString(arguments, "query");
        if (string.IsNullOrWhiteSpace(code))
        {
            code = TraceToolHelpers.ExtractTokenCode(query) ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            var samples = await traceSvc.GetPublicSamplesAsync();
            var sample = samples.FirstOrDefault();
            if (sample is not null)
            {
                code = sample.Code;
            }
        }

        if (!string.IsNullOrWhiteSpace(code))
        {
            var unified = await traceSvc.PublicUnifiedLookupAsync(code);
            if (unified is not null)
            {
                var rows = unified.Events.Select(e => (IReadOnlyList<string>)
                [
                    e.StageText,
                    e.OccurredAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
                    e.Location,
                    e.Actor,
                    e.Note ?? "—"
                ]).ToList();

                if (rows.Count == 0)
                {
                    rows.Add([
                        unified.LastStageText,
                        unified.ProductionDate ?? "—",
                        unified.InvName ?? unified.InvCode ?? "—",
                        unified.Manufacturer ?? "MiniTrace",
                        $"Lô: {unified.LotNo ?? "—"} · Recall: {(unified.FlagRecall == "1" ? "CÓ" : "Không")}"
                    ]);
                }

                return new CopilotToolResult(
                    Summary: $"Truy xuất mã {unified.Code} ({unified.SourceType}): {unified.ProductName} · Lô {unified.LotNo ?? "—"} · Trạng thái hiện tại: {unified.LastStageText} · Thu hồi: {(unified.FlagRecall == "1" ? "ĐANG THU HỒI" : "An toàn")}.",
                    Table: new CopilotTableData($"Hành trình truy xuất {unified.Code}", ["Chặng GS1", "Thời gian", "Địa điểm", "Tác nhân", "Ghi chú"], rows),
                    ExportLinks:
                    [
                        new CopilotExportLink("Xuất Excel Truy xuất", "xlsx", "/api/v1/export/trace.xlsx"),
                        new CopilotExportLink("In PDF Truy xuất", "pdf", "/api/v1/export/trace.pdf")
                    ],
                    EntityCode: unified.Code);
            }
        }

        var latestSerials = await db.InvBalanceSerials.AsNoTracking()
            .OrderByDescending(s => s.Id)
            .Take(8)
            .ToListAsync(ct);

        var fallbackRows = latestSerials.Select(s => (IReadOnlyList<string>)
        [
            s.SerialNo_Actual ?? s.SerialNo,
            s.PartCode,
            s.PartLotNo ?? "—",
            s.InvCode,
            s.FlagRecall == "1" ? "THU HỒI" : (s.FlagSales == "1" ? "Đã bán" : "Trong kho")
        ]).ToList();

        return new CopilotToolResult(
            Summary: latestSerials.Count > 0
                ? $"Chưa khớp mã cụ thể '{code}'. Dưới đây là {latestSerials.Count} tem Serial gần nhất trong hệ thống."
                : "Không tìm thấy dữ liệu truy xuất phù hợp.",
            Table: fallbackRows.Count > 0
                ? new CopilotTableData("Danh sách Serial truy xuất", ["Serial", "Mã SP", "Số lô", "Kho", "Trạng thái"], fallbackRows)
                : null,
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel Truy xuất", "xlsx", "/api/v1/export/trace.xlsx"),
                new CopilotExportLink("In PDF Truy xuất", "pdf", "/api/v1/export/trace.pdf")
            ]);
    }
}

public sealed class TraceSimulateLotRecallTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "simulate_lot_recall";
    public string DisplayName => "Mô phỏng phạm vi thu hồi lô";
    public string Description => "Phân tích bán kính ảnh hưởng (serial, thùng, pallet, đại lý, khách bảo hành) khi thu hồi một lô sản phẩm.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["QA/QC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("code", "string", "Số lô (LotNo) hoặc mã sản phẩm (PartCode) cần mô phỏng thu hồi", false),
        new("query", "string", "Từ khóa lô hoặc sản phẩm", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["thu hoi", "recall", "mo phong", "lo loi", "pham vi anh huong", "simulate"];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var traceSvc = scope.ServiceProvider.GetRequiredService<ITraceService>();

        var code = TraceToolHelpers.GetString(arguments, "code");
        var query = TraceToolHelpers.GetString(arguments, "query");
        var term = !string.IsNullOrWhiteSpace(code) ? code : TraceToolHelpers.ExtractTokenCode(query);

        if (string.IsNullOrWhiteSpace(term))
        {
            term = await db.InvBalanceSerials.AsNoTracking()
                .Where(s => !string.IsNullOrEmpty(s.PartLotNo))
                .Select(s => s.PartLotNo!)
                .FirstOrDefaultAsync(ct)
                ?? await db.Units.AsNoTracking().Select(u => u.LotNo).FirstOrDefaultAsync(ct)
                ?? "LOT";
        }

        var impact = await traceSvc.SimulateRecallImpactAsync(term);
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Mức độ rủi ro", impact.SeverityTier, $"Truy vấn: {impact.Query}" },
            new[] { "Serial / Lô ảnh hưởng", $"{impact.MatchedSerialsCount} serial / {impact.MatchedUnitsCount} lô", $"Chưa thu hồi: {impact.UnrecalledExposureCount}" },
            new[] { "Bao bì liên đới", $"{impact.UniqueBoxesCount} hộp · {impact.UniqueCartonsCount} thùng · {impact.UniquePalletsCount} pallet", $"Trong kho: {impact.InWarehouseCount} · Đã xuất: {impact.DispatchedCount}" },
            new[] { "Bảo hành & Đại lý", $"{impact.ForwardAgents.Count} đại lý · {impact.ActivatedWarrantyCount} khách kích hoạt", $"Giá trị phơi nhiễm: {impact.EstimatedRetailExposure:N0} đ" }
        };

        foreach (var ag in impact.ForwardAgents.Take(5))
        {
            rows.Add(["Đại lý bị ảnh hưởng", $"{ag.AgentCode} - {ag.AgentName}", $"{ag.SerialCount} serial ({ag.RecalledCount} đã thu hồi)"]);
        }

        return new CopilotToolResult(
            Summary: $"Mô phỏng thu hồi '{impact.Query}' (Mức {impact.SeverityTier}): {impact.MatchedSerialsCount} Serial và {impact.MatchedUnitsCount} lô liên quan, phân bổ tại {impact.ForwardAgents.Count} đại lý, {impact.UnrecalledExposureCount} đơn vị chưa gắn cờ thu hồi.",
            Table: new CopilotTableData($"Báo cáo mô phỏng thu hồi: {impact.Query}", ["Hạng mục", "Chỉ số", "Chi tiết"], rows),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel BI Chuỗi cung ứng", "xlsx", "/api/v1/reports/traceability-bi/export.xlsx"),
                new CopilotExportLink("In PDF BI Chuỗi cung ứng", "pdf", "/api/v1/reports/traceability-bi/export.pdf")
            ],
            EntityCode: impact.Query);
    }
}

public sealed class TraceListSupplierLotsPendingTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_supplier_lots_pending";
    public string DisplayName => "Lô nhà cung cấp chờ duyệt (bizSupplier)";
    public string Description => "Liệt kê các hồ sơ khai báo lô kèm chứng từ CoA/CoO từ Cổng Nhà Cung Cấp đang chờ QA/QC kiểm duyệt.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["QA/QC", "QL NCC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Mã NCC hoặc mã sản phẩm (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["ncc", "nha cung cap", "bizsupplier", "cho duyet", "supplier", "coa", "coo", "ho so lo"];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var closingSvc = scope.ServiceProvider.GetRequiredService<ITraceClosingService>();

        var pending = await closingSvc.ListSupplierLotsAsync(null, null, "PENDING", 1, 15);
        var list = pending.Items;
        var modeNote = "đang chờ duyệt (PENDING)";

        if (list.Count == 0)
        {
            var all = await closingSvc.ListSupplierLotsAsync(null, null, null, 1, 15);
            list = all.Items;
            modeNote = "toàn bộ hồ sơ lô gần nhất (hiện 0 hồ sơ PENDING)";
        }

        var rows = list.Select(l => (IReadOnlyList<string>)
        [
            l.SubmissionNo,
            $"{l.SupCode} - {l.SupName}",
            l.PartCode,
            l.LotNo,
            $"{l.Quantity:N0} {l.UnitCode}",
            l.CoaRefNo ?? l.CoaFileName ?? "—",
            l.ApprovalStatus
        ]).ToList();

        return new CopilotToolResult(
            Summary: $"Cổng NCC bizSupplier.web có {pending.TotalCount} hồ sơ lô chờ kiểm duyệt CoA/CoO (đang hiển thị {list.Count} bản ghi {modeNote}).",
            Table: rows.Count > 0
                ? new CopilotTableData("Hồ sơ lô Nhà cung cấp (bizSupplier)", ["Mã HS", "Nhà cung cấp", "Mã SP", "Số lô", "Số lượng", "CoA", "Trạng thái"], rows)
                : null,
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel NCC", "xlsx", "/api/v1/supplier-portal/export.xlsx"),
                new CopilotExportLink("In PDF NCC", "pdf", "/api/v1/supplier-portal/export.pdf")
            ]);
    }
}

public sealed class TraceCreateBalanceReconcileJobTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_balance_reconcile_job";
    public string DisplayName => "Chạy đối soát cân đối tồn kho (ApprInvBal)";
    public string Description => "Khởi tạo/chạy phiên đối soát cân đối tồn kho sổ sách với số lượng tem Serial thực tế theo kỳ (ApprInvBal.Console).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["QA/QC", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("periodCode", "string", "Mã kỳ tồn kho (VD: 2026-05-01)", false),
        new("invCode", "string", "Mã kho đối soát (VD: HUNGYEN hoặc ALL)", false),
        new("query", "string", "Ghi chú đối soát", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
        ["doi soat", "can doi", "chot ton", "apprinvbal", "reconcile", "job doi soat", "ky ton kho"];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var closingSvc = scope.ServiceProvider.GetRequiredService<ITraceClosingService>();

        var query = TraceToolHelpers.GetString(arguments, "query");
        var periodCode = TraceToolHelpers.GetString(arguments, "periodCode");
        if (string.IsNullOrWhiteSpace(periodCode))
        {
            periodCode = TraceToolHelpers.ExtractPeriodCode(query) ?? DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture) + "-01";
        }

        var invCode = TraceToolHelpers.GetString(arguments, "invCode");
        if (string.IsNullOrWhiteSpace(invCode)) invCode = "ALL";

        var (ok, message, period) = await closingSvc.RunReconciliationAsync(new InvBalPeriodActionReq(
            PeriodCode: periodCode,
            InvCode: invCode,
            Actor: actor.UserId,
            Note: string.IsNullOrWhiteSpace(query) ? "Chạy đối soát từ TraceCopilot" : $"TraceCopilot: {query}"));

        if (!ok || period is null)
        {
            return new CopilotToolResult(message);
        }

        var rows = new List<IReadOnlyList<string>>
        {
            new[]
            {
                period.PeriodCode,
                period.InvCode,
                period.Status,
                period.SystemTotalQty.ToString("N0", CultureInfo.InvariantCulture),
                period.ScannedTotalQty.ToString("N0", CultureInfo.InvariantCulture),
                period.VarianceQty.ToString("N0", CultureInfo.InvariantCulture),
                $"{period.MatchedLines} khớp / {period.VarianceLines} lệch"
            }
        };

        return new CopilotToolResult(
            Summary: message,
            Table: new CopilotTableData($"Kết quả đối soát ApprInvBal kỳ {period.PeriodCode}", ["Kỳ", "Kho", "Trạng thái", "Sổ kho", "Quét Serial", "Chênh lệch", "Chi tiết"], rows),
            ExportLinks:
            [
                new CopilotExportLink("Xuất Excel Đối soát", "xlsx", $"/api/v1/inv-bal-approval/export.xlsx?periodCode={Uri.EscapeDataString(period.PeriodCode)}"),
                new CopilotExportLink("In PDF Đối soát", "pdf", $"/api/v1/inv-bal-approval/export.pdf?periodCode={Uri.EscapeDataString(period.PeriodCode)}")
            ],
            EntityCode: period.PeriodCode);
    }
}
