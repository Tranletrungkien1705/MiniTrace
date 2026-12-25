using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using MiniTrace.Services;
using VinaCore.Core.Data;

namespace MiniTrace.Endpoints;

public sealed record LotNodeDto(
    string Id,
    string LotCode,
    string ChainCode,
    int StageIndex,
    string StageKey,
    string StageLabel,
    string? ParentLotCode,
    string ProductCode,
    string ProductName,
    string PartnerName,
    string Location,
    int Quantity,
    string Unit,
    string Status,
    string ManufacturedDate,
    string ExpiryDate,
    string SerialRange,
    string QualityStatus,
    string CreatedAtUtc);

public sealed record LotEdgeDto(
    string FromLotCode,
    string ToLotCode,
    string Relation);

public sealed record RecallDealerImpactDto(
    string DealerName,
    string Location,
    string LotCode,
    int AffectedUnits,
    int RecoveredUnits,
    double RecoveryPct);

public sealed record RecallDrillDto(
    string Id,
    string DrillCode,
    string TargetLotCode,
    string ProductName,
    string Direction,
    string Reason,
    int AffectedNodes,
    int AffectedUnits,
    int AffectedDealers,
    int RecoveredUnits,
    double RecoveryRatePct,
    double ElapsedSeconds,
    string Status,
    string ExecutedBy,
    List<RecallDealerImpactDto> DealerBreakdown,
    JsonElement Before,
    JsonElement After,
    string ExecutedAtUtc);

public sealed record RunMockRecallRequest(
    string? Direction,
    string? Reason,
    double? SimulatedRecoveryPct);

public sealed class LotGenealogyStore : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly VinaDbConnectionPool _pool;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private bool _initialized;

    public LotGenealogyStore(string connectionString)
    {
        _pool = new VinaDbConnectionPool(connectionString);
    }

    public async Task EnsureInitializedAsync(CancellationToken ct = default)
    {
        if (_initialized) return;
        await _initGate.WaitAsync(ct);
        try
        {
            if (_initialized) return;
            await _pool.ExecuteAsync(async conn =>
            {
                await ExecNonQueryAsync(conn, """
                    CREATE TABLE IF NOT EXISTS TraceLotNodes (
                        Id TEXT PRIMARY KEY,
                        LotCode TEXT NOT NULL,
                        ChainCode TEXT NOT NULL,
                        StageIndex INTEGER NOT NULL,
                        StageKey TEXT NOT NULL,
                        StageLabel TEXT NOT NULL,
                        ParentLotCode TEXT NULL,
                        ProductCode TEXT NOT NULL,
                        ProductName TEXT NOT NULL,
                        PartnerName TEXT NOT NULL,
                        Location TEXT NOT NULL,
                        Quantity INTEGER NOT NULL,
                        Unit TEXT NOT NULL,
                        Status TEXT NOT NULL,
                        ManufacturedDate TEXT NOT NULL,
                        ExpiryDate TEXT NOT NULL,
                        SerialRange TEXT NOT NULL,
                        QualityStatus TEXT NOT NULL,
                        CreatedAtUtc TEXT NOT NULL
                    );
                    """, ct);

                await ExecNonQueryAsync(conn, """
                    CREATE TABLE IF NOT EXISTS TraceRecallDrills (
                        Id TEXT PRIMARY KEY,
                        DrillCode TEXT NOT NULL,
                        TargetLotCode TEXT NOT NULL,
                        ProductName TEXT NOT NULL,
                        Direction TEXT NOT NULL,
                        Reason TEXT NOT NULL,
                        AffectedNodes INTEGER NOT NULL,
                        AffectedUnits INTEGER NOT NULL,
                        AffectedDealers INTEGER NOT NULL,
                        RecoveredUnits INTEGER NOT NULL,
                        RecoveryRatePct DOUBLE PRECISION NOT NULL,
                        ElapsedSeconds DOUBLE PRECISION NOT NULL,
                        Status TEXT NOT NULL,
                        ExecutedBy TEXT NOT NULL,
                        DealerBreakdownJson TEXT NOT NULL,
                        BeforeJson TEXT NOT NULL,
                        AfterJson TEXT NOT NULL,
                        ExecutedAtUtc TEXT NOT NULL
                    );
                    """, ct);

                await SeedLotNodesIfEmptyAsync(conn, ct);
                await SeedRecallDrillsIfEmptyAsync(conn, ct);
            }, ct);
            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    private async Task SeedLotNodesIfEmptyAsync(DbConnection conn, CancellationToken ct)
    {
        if (await CountTableAsync(conn, "TraceLotNodes", ct) > 0) return;
        var now = DateTime.UtcNow;
        var chains = new (string Chain, string PCode, string PName, string RawSupplier, string Factory, string DealerA, string LocA, string DealerB, string LocB, int Qty, string Unit, string Status)[]
        {
            ("CH-01", "VS-CER-514", "Bồn cầu 1 khối Sứ Nano V514", "NCC Cao Lanh Quảng Ninh", "Nhà máy Sứ Mỹ Xuân", "Đại lý Minh Khang (Hà Nội)", "Thanh Xuân, Hà Nội", "Đại lý Gia Hưng (Hải Phòng)", "Ngô Quyền, Hải Phòng", 480, "Bộ", "ACTIVE"),
            ("CH-02", "SV-CHR-111", "Sen vòi nóng lạnh Đồng mạ Chrome VG111", "NCC Đồng Thau Bình Dương", "Xưởng Đúc & Mạ Hưng Yên", "Đại lý Hoàng Phát (Đà Nẵng)", "Hải Châu, Đà Nẵng", "Đại lý Nam Việt (TP.HCM)", "Quận 7, TP.HCM", 620, "Bộ", "MONITORED"),
            ("CH-03", "FD-MILK-01", "Sữa tươi tiệt trùng Hữu cơ 1L", "Trang trại Bò sữa Mộc Châu", "Nhà máy Chế biến Sữa Ba Vì", "Hệ thống Siêu thị An Nhiên (HN)", "Cầu Giấy, Hà Nội", "Chuỗi Bách Hóa Xanh Miền Bắc", "Long Biên, Hà Nội", 2400, "Hộp", "ACTIVE"),
            ("CH-04", "PH-VITC-500", "Viên uống Vitamin C + Kẽm 500mg", "NCC Dược liệu GMP Bình Định", "Nhà máy Dược phẩm VinaPharma", "Nhà thuốc Trung tâm Tâm Đức", "Quận 1, TP.HCM", "Chi nhánh Dược Cần Thơ", "Ninh Kiều, Cần Thơ", 1800, "Lọ", "RECALL_TEST"),
            ("CH-05", "AT-FLT-209", "Lọc dầu động cơ Turbo T209", "NCC Giấy lọc Kỹ thuật Đồng Nai", "Nhà máy Phụ tùng Ô tô Vĩnh Phúc", "Xưởng Dịch vụ AutoCare Bắc Ninh", "TP. Bắc Ninh", "Trung tâm Bảo dưỡng Miền Trung", "TP. Vinh, Nghệ An", 950, "Cái", "ACTIVE"),
            ("CH-06", "AG-COF-DL8", "Cà phê Arabica Đặc sản Đắk Lắk 500g", "HTX Cà phê Buôn Ma Thuột", "Xưởng Rang Xay Nguyên Chất ĐL", "Nhà phân phối Horeca Sài Gòn", "Quận 3, TP.HCM", "Đại lý Đặc sản Phố Cổ (HN)", "Hoàn Kiếm, Hà Nội", 1200, "Gói", "ACTIVE"),
            ("CH-07", "FD-FSA-PQ40", "Nước mắm Cốt Nhĩ Phú Quốc 40°N", "Nhà thùng Cá cơm Dương Đông", "Cơ sở Đóng chai Phú Quốc", "Tổng kho Phân phối Miền Tây", "TP. Cần Thơ", "Siêu thị Đặc sản Miền Đông", "TP. Thủ Đức, TP.HCM", 1500, "Chai", "ACTIVE"),
            ("CH-08", "AG-RIC-ST25", "Gạo Thơm ST25 Xuất khẩu Túi 5kg", "Vùng nguyên liệu Sóc Trăng", "Nhà máy Xay xát & Đóng gói ĐBSCL", "Đại lý Nông sản Sạch Hà Nội", "Đống Đa, Hà Nội", "Kho Xuất khẩu Cảng Cát Lái", "TP. Thủ Đức, TP.HCM", 3200, "Túi", "ACTIVE"),
        };

        var nodes = new List<LotNodeDto>();
        for (var i = 0; i < chains.Length; i++)
        {
            var c = chains[i];
            var idx = i + 1;
            var rmCode = $"RM-26{idx:00}-A";
            var prdCode = $"PRD-26{idx:00}-B";
            var fgCode = $"FG-26{idx:00}-C";
            var distACode = $"DIST-26{idx:00}-D1";
            var distBCode = $"DIST-26{idx:00}-D2";
            var serACode = $"SER-26{idx:00}-S1";
            var mfg = now.AddDays(-25 - i * 3).ToString("yyyy-MM-dd");
            var exp = now.AddDays(180 + i * 25).ToString("yyyy-MM-dd");
            var created = now.AddDays(-20 - i).ToString("O");

            var qtyA = (int)Math.Round(c.Qty * 0.6);
            var qtyB = c.Qty - qtyA;
            var soldQty = (int)Math.Round(qtyA * 0.72);

            nodes.Add(new LotNodeDto($"node-{idx}-1", rmCode, c.Chain, 1, "RAW_MATERIAL", "Nguyên liệu đầu vào", null, c.PCode, c.PName, c.RawSupplier, "Kho Nguyên liệu đầu vào", c.Qty, c.Unit, c.Status, mfg, exp, $"{rmCode}-0001..{c.Qty:0000}", "PASS_IQC", created));
            nodes.Add(new LotNodeDto($"node-{idx}-2", prdCode, c.Chain, 2, "PRODUCTION", "Lô sản xuất", rmCode, c.PCode, c.PName, c.Factory, "Dây chuyền Sản xuất", c.Qty, c.Unit, c.Status, mfg, exp, $"{prdCode}-0001..{c.Qty:0000}", "PASS_IPQC", created));
            nodes.Add(new LotNodeDto($"node-{idx}-3", fgCode, c.Chain, 3, "FINISHED_GOODS", "Lô thành phẩm", prdCode, c.PCode, c.PName, c.Factory, "Kho Thành phẩm FG", c.Qty, c.Unit, c.Status, mfg, exp, $"{fgCode}-0001..{c.Qty:0000}", "PASS_OQC", created));
            nodes.Add(new LotNodeDto($"node-{idx}-4a", distACode, c.Chain, 4, "DISTRIBUTOR", "Lô phân phối đại lý", fgCode, c.PCode, c.PName, c.DealerA, c.LocA, qtyA, c.Unit, c.Status, mfg, exp, $"{distACode}-0001..{qtyA:0000}", "RELEASED", created));
            nodes.Add(new LotNodeDto($"node-{idx}-4b", distBCode, c.Chain, 4, "DISTRIBUTOR", "Lô phân phối đại lý", fgCode, c.PCode, c.PName, c.DealerB, c.LocB, qtyB, c.Unit, c.Status, mfg, exp, $"{distBCode}-0001..{qtyB:0000}", "RELEASED", created));
            nodes.Add(new LotNodeDto($"node-{idx}-5", serACode, c.Chain, 5, "SOLD_SERIAL", "Serial đã bán", distACode, c.PCode, c.PName, $"Người tiêu dùng qua {c.DealerA}", c.LocA, soldQty, c.Unit, c.Status, mfg, exp, $"SN{idx:00}0001..SN{idx:00}{soldQty:0000}", "ACTIVATED", created));
        }

        foreach (var n in nodes)
        {
            await InsertNodeAsync(conn, n, ct);
        }
    }

    private async Task SeedRecallDrillsIfEmptyAsync(DbConnection conn, CancellationToken ct)
    {
        if (await CountTableAsync(conn, "TraceRecallDrills", ct) > 0) return;
        var now = DateTime.UtcNow;

        var drills = new[]
        {
            CreateSeedDrill("drill-01", "MR-2026-001", "PRD-2604-B", "Viên uống Vitamin C + Kẽm 500mg", "forward", "Diễn tập định kỳ GMP Quý 4 — kiểm tra tốc độ truy vết lô đóng lọ", 5, 1800, 2, 1746, 97.0, 1.42, "COMPLETED", "qa.lead@vinatrace.vn",
                [
                    new RecallDealerImpactDto("Nhà thuốc Trung tâm Tâm Đức", "Quận 1, TP.HCM", "DIST-2604-D1", 1080, 1048, 97.0),
                    new RecallDealerImpactDto("Chi nhánh Dược Cần Thơ", "Ninh Kiều, Cần Thơ", "DIST-2604-D2", 720, 698, 96.9),
                ], now.AddDays(-9).ToString("O")),

            CreateSeedDrill("drill-02", "MR-2026-002", "FG-2602-C", "Sen vòi nóng lạnh Đồng mạ Chrome VG111", "both", "Kiểm tra ngược nguồn đồng thau & phạm vi 2 đại lý phân phối sau cảnh báo KCS lớp mạ", 6, 620, 2, 608, 98.1, 0.88, "COMPLETED", "kcs.huy@vinatrace.vn",
                [
                    new RecallDealerImpactDto("Đại lý Hoàng Phát (Đà Nẵng)", "Hải Châu, Đà Nẵng", "DIST-2602-D1", 372, 365, 98.1),
                    new RecallDealerImpactDto("Đại lý Nam Việt (TP.HCM)", "Quận 7, TP.HCM", "DIST-2602-D2", 248, 243, 98.0),
                ], now.AddDays(-5).ToString("O")),

            CreateSeedDrill("drill-03", "MR-2026-003", "RM-2603-A", "Sữa tươi tiệt trùng Hữu cơ 1L", "forward", "Diễn tập ISO 22000 — thu hồi giả định từ lô nguyên liệu sữa tươi đầu vào", 6, 2400, 2, 2364, 98.5, 1.15, "COMPLETED", "iso.auditor@vinatrace.vn",
                [
                    new RecallDealerImpactDto("Hệ thống Siêu thị An Nhiên (HN)", "Cầu Giấy, Hà Nội", "DIST-2603-D1", 1440, 1418, 98.5),
                    new RecallDealerImpactDto("Chuỗi Bách Hóa Xanh Miền Bắc", "Long Biên, Hà Nội", "DIST-2603-D2", 960, 946, 98.5),
                ], now.AddDays(-2).ToString("O")),

            CreateSeedDrill("drill-04", "MR-2026-004", "DIST-2601-D1", "Bồn cầu 1 khối Sứ Nano V514", "backward", "Truy ngược từ lô đại lý Hà Nội về lô cao lanh đầu vào phục vụ thẩm định ISO 9001", 4, 288, 1, 285, 99.0, 0.64, "COMPLETED", "admin@vinatrace.vn",
                [
                    new RecallDealerImpactDto("Đại lý Minh Khang (Hà Nội)", "Thanh Xuân, Hà Nội", "DIST-2601-D1", 288, 285, 99.0),
                ], now.AddHours(-16).ToString("O")),
        };

        foreach (var d in drills)
        {
            await InsertDrillAsync(conn, d, ct);
        }
    }

    private static RecallDrillDto CreateSeedDrill(
        string id,
        string code,
        string targetLot,
        string productName,
        string direction,
        string reason,
        int affectedNodes,
        int affectedUnits,
        int affectedDealers,
        int recoveredUnits,
        double recoveryPct,
        double elapsedSec,
        string status,
        string actor,
        List<RecallDealerImpactDto> breakdown,
        string atUtc)
    {
        var beforeJson = JsonSerializer.Serialize(new
        {
            targetLotCode = targetLot,
            recallStatus = "ACTIVE",
            drillsCompleted = 0,
            recoveredUnits = 0,
            recoveryRatePct = 0.0
        }, JsonOpts);
        var afterJson = JsonSerializer.Serialize(new
        {
            targetLotCode = targetLot,
            drillCode = code,
            recallStatus = "MOCK_RECALL_VERIFIED",
            direction,
            affectedNodes,
            affectedUnits,
            affectedDealers,
            recoveredUnits,
            recoveryRatePct = recoveryPct,
            elapsedSeconds = elapsedSec
        }, JsonOpts);

        using var bDoc = JsonDocument.Parse(beforeJson);
        using var aDoc = JsonDocument.Parse(afterJson);
        return new RecallDrillDto(
            id, code, targetLot, productName, direction, reason,
            affectedNodes, affectedUnits, affectedDealers, recoveredUnits, recoveryPct,
            elapsedSec, status, actor, breakdown, bDoc.RootElement.Clone(), aDoc.RootElement.Clone(), atUtc);
    }

    public async Task<List<LotNodeDto>> ListNodesAsync(string? q, string? stage, string? status, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        return await _pool.ExecuteAsync(async conn =>
        {
            var all = await ReadAllNodesAsync(conn, ct);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var kw = q.Trim();
                all = all.Where(n =>
                    n.LotCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.ChainCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.ProductCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.ProductName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.PartnerName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.Location.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    n.SerialRange.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(stage) && !stage.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                all = all.Where(n => n.StageKey.Equals(stage.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                all = all.Where(n => n.Status.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return all;
        }, ct);
    }

    public async Task<List<RecallDrillDto>> ListDrillsAsync(int limit = 30, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        return await _pool.ExecuteAsync(async conn =>
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, DrillCode, TargetLotCode, ProductName, Direction, Reason, AffectedNodes, AffectedUnits, AffectedDealers, RecoveredUnits, RecoveryRatePct, ElapsedSeconds, Status, ExecutedBy, DealerBreakdownJson, BeforeJson, AfterJson, ExecutedAtUtc FROM TraceRecallDrills ORDER BY ExecutedAtUtc DESC;";
            var list = new List<RecallDrillDto>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct) && list.Count < limit)
            {
                list.Add(ReadDrill(reader));
            }
            return list;
        }, ct);
    }

    public async Task<(LotNodeDto? Root, List<LotNodeDto> Upstream, List<LotNodeDto> Downstream, List<LotEdgeDto> Edges, List<RecallDrillDto> Drills)> GetTreeAsync(
        string lotCode,
        string? direction,
        CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        return await _pool.ExecuteAsync(async conn =>
        {
            var all = await ReadAllNodesAsync(conn, ct);
            var root = all.FirstOrDefault(n => n.LotCode.Equals(lotCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (root is null)
            {
                return ((LotNodeDto?)null, new List<LotNodeDto>(), new List<LotNodeDto>(), new List<LotEdgeDto>(), new List<RecallDrillDto>());
            }

            var byCode = all.ToDictionary(n => n.LotCode, StringComparer.OrdinalIgnoreCase);
            var childrenMap = all
                .Where(n => !string.IsNullOrWhiteSpace(n.ParentLotCode))
                .GroupBy(n => n.ParentLotCode!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var upstream = new List<LotNodeDto>();
            var visitedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root.LotCode };
            var curParent = root.ParentLotCode;
            while (!string.IsNullOrWhiteSpace(curParent) && byCode.TryGetValue(curParent, out var pNode) && visitedUp.Add(pNode.LotCode))
            {
                upstream.Insert(0, pNode);
                curParent = pNode.ParentLotCode;
            }

            var downstream = new List<LotNodeDto>();
            var visitedDown = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root.LotCode };
            var queue = new Queue<string>();
            queue.Enqueue(root.LotCode);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (!childrenMap.TryGetValue(cur, out var kids)) continue;
                foreach (var k in kids)
                {
                    if (visitedDown.Add(k.LotCode))
                    {
                        downstream.Add(k);
                        queue.Enqueue(k.LotCode);
                    }
                }
            }

            var dir = (direction ?? "both").Trim().ToLowerInvariant();
            var activeNodes = new List<LotNodeDto>();
            if (dir == "backward")
            {
                activeNodes.AddRange(upstream);
                activeNodes.Add(root);
            }
            else if (dir == "forward")
            {
                activeNodes.Add(root);
                activeNodes.AddRange(downstream);
            }
            else
            {
                activeNodes.AddRange(upstream);
                activeNodes.Add(root);
                activeNodes.AddRange(downstream);
            }

            var activeSet = activeNodes.Select(n => n.LotCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var edges = activeNodes
                .Where(n => !string.IsNullOrWhiteSpace(n.ParentLotCode) && activeSet.Contains(n.ParentLotCode!))
                .Select(n => new LotEdgeDto(n.ParentLotCode!, n.LotCode, $"{byCode[n.ParentLotCode!].StageLabel} → {n.StageLabel}"))
                .ToList();

            var allDrills = await ListDrillsInternalAsync(conn, ct);
            var drillsForLot = allDrills.Where(d => activeSet.Contains(d.TargetLotCode)).ToList();

            return (root, upstream, downstream, edges, drillsForLot);
        }, ct);
    }

    public async Task<(RecallDrillDto? Drill, List<LotNodeDto> AffectedNodes)> RunMockRecallAsync(
        string lotCode,
        RunMockRecallRequest? req,
        string actor,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var dir = string.IsNullOrWhiteSpace(req?.Direction) ? "forward" : req!.Direction.Trim().ToLowerInvariant();
        if (dir is not ("forward" or "backward" or "both")) dir = "forward";

        var (root, upstream, downstream, _, _) = await GetTreeAsync(lotCode, dir, ct);
        if (root is null) return (null, new List<LotNodeDto>());

        List<LotNodeDto> affected = dir switch
        {
            "backward" => [.. upstream, root],
            "both" => [.. upstream, root, .. downstream],
            _ => [root, .. downstream]
        };

        var dealerNodes = affected.Where(n => n.StageKey == "DISTRIBUTOR").ToList();
        var soldNodes = affected.Where(n => n.StageKey == "SOLD_SERIAL").ToList();
        var baseUnits = dealerNodes.Count > 0 ? dealerNodes.Sum(d => d.Quantity) : root.Quantity;
        var targetRecoveryPct = req?.SimulatedRecoveryPct is > 0 and <= 100
            ? Math.Round(req.SimulatedRecoveryPct.Value, 1)
            : (soldNodes.Count > 0 ? 96.4 : 99.2);

        var breakdown = new List<RecallDealerImpactDto>();
        foreach (var dn in dealerNodes)
        {
            var rec = (int)Math.Round(dn.Quantity * (targetRecoveryPct / 100.0));
            var pct = dn.Quantity > 0 ? Math.Round(rec * 100.0 / dn.Quantity, 1) : 100.0;
            breakdown.Add(new RecallDealerImpactDto(dn.PartnerName, dn.Location, dn.LotCode, dn.Quantity, rec, pct));
        }
        if (breakdown.Count == 0)
        {
            var rec = (int)Math.Round(baseUnits * (targetRecoveryPct / 100.0));
            breakdown.Add(new RecallDealerImpactDto(root.PartnerName, root.Location, root.LotCode, baseUnits, rec, targetRecoveryPct));
        }

        var recoveredTotal = breakdown.Sum(b => b.RecoveredUnits);
        var finalRecoveryPct = baseUnits > 0 ? Math.Round(recoveredTotal * 100.0 / baseUnits, 1) : 100.0;
        sw.Stop();
        var elapsedSec = Math.Max(0.12, Math.Round(sw.Elapsed.TotalSeconds, 2));

        var nowIso = DateTime.UtcNow.ToString("O");
        var drillId = "drill-" + Guid.NewGuid().ToString("N")[..10];
        var drillCode = $"MR-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}";
        var reason = string.IsNullOrWhiteSpace(req?.Reason)
            ? $"Diễn tập Mock Recall 1-Click cho lô {root.LotCode} ({dir})"
            : req!.Reason.Trim();

        var beforeObj = new
        {
            targetLotCode = root.LotCode,
            chainCode = root.ChainCode,
            stage = root.StageLabel,
            status = root.Status,
            affectedNodes = 0,
            recoveredUnits = 0,
            recoveryRatePct = 0.0
        };
        var afterObj = new
        {
            targetLotCode = root.LotCode,
            drillCode,
            chainCode = root.ChainCode,
            direction = dir,
            status = "MOCK_RECALL_VERIFIED",
            affectedNodes = affected.Count,
            affectedUnits = baseUnits,
            affectedDealers = breakdown.Count,
            recoveredUnits = recoveredTotal,
            recoveryRatePct = finalRecoveryPct,
            elapsedSeconds = elapsedSec
        };

        var beforeJson = JsonSerializer.Serialize(beforeObj, JsonOpts);
        var afterJson = JsonSerializer.Serialize(afterObj, JsonOpts);
        using var bDoc = JsonDocument.Parse(beforeJson);
        using var aDoc = JsonDocument.Parse(afterJson);

        var drill = new RecallDrillDto(
            Id: drillId,
            DrillCode: drillCode,
            TargetLotCode: root.LotCode,
            ProductName: root.ProductName,
            Direction: dir,
            Reason: reason,
            AffectedNodes: affected.Count,
            AffectedUnits: baseUnits,
            AffectedDealers: breakdown.Count,
            RecoveredUnits: recoveredTotal,
            RecoveryRatePct: finalRecoveryPct,
            ElapsedSeconds: elapsedSec,
            Status: "COMPLETED",
            ExecutedBy: actor,
            DealerBreakdown: breakdown,
            Before: bDoc.RootElement.Clone(),
            After: aDoc.RootElement.Clone(),
            ExecutedAtUtc: nowIso);

        await _pool.ExecuteAsync(async conn =>
        {
            await InsertDrillAsync(conn, drill, ct);
        }, ct);

        return (drill, affected);
    }

    private static async Task<List<LotNodeDto>> ReadAllNodesAsync(DbConnection conn, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, LotCode, ChainCode, StageIndex, StageKey, StageLabel, ParentLotCode, ProductCode, ProductName, PartnerName, Location, Quantity, Unit, Status, ManufacturedDate, ExpiryDate, SerialRange, QualityStatus, CreatedAtUtc FROM TraceLotNodes ORDER BY ChainCode ASC, StageIndex ASC, LotCode ASC;";
        var list = new List<LotNodeDto>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) list.Add(ReadNode(reader));
        return list;
    }

    private static async Task<List<RecallDrillDto>> ListDrillsInternalAsync(DbConnection conn, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, DrillCode, TargetLotCode, ProductName, Direction, Reason, AffectedNodes, AffectedUnits, AffectedDealers, RecoveredUnits, RecoveryRatePct, ElapsedSeconds, Status, ExecutedBy, DealerBreakdownJson, BeforeJson, AfterJson, ExecutedAtUtc FROM TraceRecallDrills ORDER BY ExecutedAtUtc DESC;";
        var list = new List<RecallDrillDto>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) list.Add(ReadDrill(reader));
        return list;
    }

    private static async Task InsertNodeAsync(DbConnection conn, LotNodeDto n, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO TraceLotNodes
            (Id, LotCode, ChainCode, StageIndex, StageKey, StageLabel, ParentLotCode, ProductCode, ProductName, PartnerName, Location, Quantity, Unit, Status, ManufacturedDate, ExpiryDate, SerialRange, QualityStatus, CreatedAtUtc)
            VALUES (@id, @lot, @chain, @sidx, @skey, @slbl, @parent, @pcode, @pname, @partner, @loc, @qty, @unit, @status, @mfg, @exp, @srange, @qstatus, @created);
            """;
        VinaDbUtil.AddParameter(cmd, "@id", n.Id);
        VinaDbUtil.AddParameter(cmd, "@lot", n.LotCode);
        VinaDbUtil.AddParameter(cmd, "@chain", n.ChainCode);
        VinaDbUtil.AddParameter(cmd, "@sidx", n.StageIndex);
        VinaDbUtil.AddParameter(cmd, "@skey", n.StageKey);
        VinaDbUtil.AddParameter(cmd, "@slbl", n.StageLabel);
        VinaDbUtil.AddParameter(cmd, "@parent", n.ParentLotCode);
        VinaDbUtil.AddParameter(cmd, "@pcode", n.ProductCode);
        VinaDbUtil.AddParameter(cmd, "@pname", n.ProductName);
        VinaDbUtil.AddParameter(cmd, "@partner", n.PartnerName);
        VinaDbUtil.AddParameter(cmd, "@loc", n.Location);
        VinaDbUtil.AddParameter(cmd, "@qty", n.Quantity);
        VinaDbUtil.AddParameter(cmd, "@unit", n.Unit);
        VinaDbUtil.AddParameter(cmd, "@status", n.Status);
        VinaDbUtil.AddParameter(cmd, "@mfg", n.ManufacturedDate);
        VinaDbUtil.AddParameter(cmd, "@exp", n.ExpiryDate);
        VinaDbUtil.AddParameter(cmd, "@srange", n.SerialRange);
        VinaDbUtil.AddParameter(cmd, "@qstatus", n.QualityStatus);
        VinaDbUtil.AddParameter(cmd, "@created", n.CreatedAtUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task InsertDrillAsync(DbConnection conn, RecallDrillDto d, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO TraceRecallDrills
            (Id, DrillCode, TargetLotCode, ProductName, Direction, Reason, AffectedNodes, AffectedUnits, AffectedDealers, RecoveredUnits, RecoveryRatePct, ElapsedSeconds, Status, ExecutedBy, DealerBreakdownJson, BeforeJson, AfterJson, ExecutedAtUtc)
            VALUES (@id, @code, @lot, @pname, @dir, @reason, @anodes, @aunits, @adealers, @rec, @rpct, @elapsed, @status, @actor, @djson, @bjson, @ajson, @at);
            """;
        VinaDbUtil.AddParameter(cmd, "@id", d.Id);
        VinaDbUtil.AddParameter(cmd, "@code", d.DrillCode);
        VinaDbUtil.AddParameter(cmd, "@lot", d.TargetLotCode);
        VinaDbUtil.AddParameter(cmd, "@pname", d.ProductName);
        VinaDbUtil.AddParameter(cmd, "@dir", d.Direction);
        VinaDbUtil.AddParameter(cmd, "@reason", d.Reason);
        VinaDbUtil.AddParameter(cmd, "@anodes", d.AffectedNodes);
        VinaDbUtil.AddParameter(cmd, "@aunits", d.AffectedUnits);
        VinaDbUtil.AddParameter(cmd, "@adealers", d.AffectedDealers);
        VinaDbUtil.AddParameter(cmd, "@rec", d.RecoveredUnits);
        VinaDbUtil.AddParameter(cmd, "@rpct", d.RecoveryRatePct);
        VinaDbUtil.AddParameter(cmd, "@elapsed", d.ElapsedSeconds);
        VinaDbUtil.AddParameter(cmd, "@status", d.Status);
        VinaDbUtil.AddParameter(cmd, "@actor", d.ExecutedBy);
        VinaDbUtil.AddParameter(cmd, "@djson", JsonSerializer.Serialize(d.DealerBreakdown, JsonOpts));
        VinaDbUtil.AddParameter(cmd, "@bjson", d.Before.GetRawText());
        VinaDbUtil.AddParameter(cmd, "@ajson", d.After.GetRawText());
        VinaDbUtil.AddParameter(cmd, "@at", d.ExecutedAtUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static LotNodeDto ReadNode(DbDataReader r) => new(
        Id: r.GetString(0),
        LotCode: r.GetString(1),
        ChainCode: r.GetString(2),
        StageIndex: r.GetInt32(3),
        StageKey: r.GetString(4),
        StageLabel: r.GetString(5),
        ParentLotCode: r.IsDBNull(6) ? null : r.GetString(6),
        ProductCode: r.GetString(7),
        ProductName: r.GetString(8),
        PartnerName: r.GetString(9),
        Location: r.GetString(10),
        Quantity: r.GetInt32(11),
        Unit: r.GetString(12),
        Status: r.GetString(13),
        ManufacturedDate: r.GetString(14),
        ExpiryDate: r.GetString(15),
        SerialRange: r.GetString(16),
        QualityStatus: r.GetString(17),
        CreatedAtUtc: r.GetString(18));

    private static RecallDrillDto ReadDrill(DbDataReader r)
    {
        var breakdown = JsonSerializer.Deserialize<List<RecallDealerImpactDto>>(r.GetString(14), JsonOpts) ?? [];
        using var bDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(r.GetString(15)) ? "{}" : r.GetString(15));
        using var aDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(r.GetString(16)) ? "{}" : r.GetString(16));
        return new RecallDrillDto(
            Id: r.GetString(0),
            DrillCode: r.GetString(1),
            TargetLotCode: r.GetString(2),
            ProductName: r.GetString(3),
            Direction: r.GetString(4),
            Reason: r.GetString(5),
            AffectedNodes: r.GetInt32(6),
            AffectedUnits: r.GetInt32(7),
            AffectedDealers: r.GetInt32(8),
            RecoveredUnits: r.GetInt32(9),
            RecoveryRatePct: Convert.ToDouble(r.GetValue(10), CultureInfo.InvariantCulture),
            ElapsedSeconds: Convert.ToDouble(r.GetValue(11), CultureInfo.InvariantCulture),
            Status: r.GetString(12),
            ExecutedBy: r.GetString(13),
            DealerBreakdown: breakdown,
            Before: bDoc.RootElement.Clone(),
            After: aDoc.RootElement.Clone(),
            ExecutedAtUtc: r.GetString(17));
    }

    private static async Task ExecNonQueryAsync(DbConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> CountTableAsync(DbConnection conn, string table, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = table switch
        {
            "TraceLotNodes" => "SELECT COUNT(*) FROM TraceLotNodes;",
            "TraceRecallDrills" => "SELECT COUNT(*) FROM TraceRecallDrills;",
            _ => throw new ArgumentOutOfRangeException(nameof(table), table, "Unsupported table name.")
        };
        var scalar = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    public async Task MarkNodesQuarantinedAsync(IEnumerable<string> lotCodes, CancellationToken ct = default)
    {
        var codes = lotCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (codes.Count == 0) return;
        await EnsureInitializedAsync(ct);
        await _pool.ExecuteAsync(async conn =>
        {
            foreach (var code in codes)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE TraceLotNodes SET Status = 'QUARANTINED' WHERE LOWER(LotCode) = LOWER(@lot);";
                VinaDbUtil.AddParameter(cmd, "@lot", code);
                await cmd.ExecuteNonQueryAsync(ct);
            }
        }, ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _pool.DisposeAsync();
        _initGate.Dispose();
    }
}

public static class LotGenealogyEndpoints
{
    private static string ResolveActor(HttpContext http) =>
        http.User.Identity?.Name
        ?? http.User.FindFirstValue("email")
        ?? http.User.FindFirstValue("sub")
        ?? "không xác định";

    public static WebApplication MapLotGenealogyEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/v1/lot-genealogy").AddEndpointFilter(MiniTrace.Services.SessionTenant.HomeOnly)
            .WithTags("Lot Genealogy & Mock Recall")
            .RequireAuthorization();

        g.MapGet("/", async (
            LotGenealogyStore store,
            string? q,
            string? direction,
            string? stage,
            string? status,
            CancellationToken ct) =>
        {
            var items = await store.ListNodesAsync(q, stage, status, ct);
            var allNodes = await store.ListNodesAsync(null, null, null, ct);
            var drills = await store.ListDrillsAsync(30, ct);
            var dir = string.IsNullOrWhiteSpace(direction) ? "both" : direction.Trim().ToLowerInvariant();

            var chains = items
                .GroupBy(n => n.ChainCode)
                .Select(grp =>
                {
                    var ordered = grp.OrderBy(x => x.StageIndex).ToList();
                    var root = ordered.First();
                    var fg = ordered.FirstOrDefault(x => x.StageKey == "FINISHED_GOODS") ?? ordered.Last();
                    return new
                    {
                        chainCode = grp.Key,
                        productCode = root.ProductCode,
                        productName = root.ProductName,
                        rootLotCode = root.LotCode,
                        focusLotCode = dir == "backward" ? ordered.Last().LotCode : fg.LotCode,
                        nodeCount = ordered.Count,
                        totalUnits = fg.Quantity,
                        unit = fg.Unit,
                        dealerCount = ordered.Count(x => x.StageKey == "DISTRIBUTOR"),
                        status = root.Status,
                        manufacturedDate = root.ManufacturedDate,
                        expiryDate = root.ExpiryDate,
                        stages = ordered.Select(s => new { s.LotCode, s.StageIndex, s.StageKey, s.StageLabel, s.PartnerName, s.Quantity }).ToList()
                    };
                })
                .ToList();

            return Results.Ok(new
            {
                direction = dir,
                items,
                total = items.Count,
                chains,
                drills,
                summary = new
                {
                    totalChains = allNodes.Select(n => n.ChainCode).Distinct().Count(),
                    totalNodes = allNodes.Count,
                    totalDistributors = allNodes.Count(n => n.StageKey == "DISTRIBUTOR"),
                    totalDrills = drills.Count,
                    avgRecoveryPct = drills.Count > 0 ? Math.Round(drills.Average(d => d.RecoveryRatePct), 1) : 0,
                    avgElapsedSeconds = drills.Count > 0 ? Math.Round(drills.Average(d => d.ElapsedSeconds), 2) : 0
                }
            });
        });

        g.MapGet("/{lotCode}/tree", async (
            string lotCode,
            string? direction,
            LotGenealogyStore store,
            CancellationToken ct) =>
        {
            var (root, upstream, downstream, edges, drillsForLot) = await store.GetTreeAsync(lotCode, direction, ct);
            if (root is null)
                return Results.NotFound(new { error = $"Không tìm thấy lô hàng '{lotCode}'." });

            var allInTree = new List<LotNodeDto>();
            allInTree.AddRange(upstream);
            allInTree.Add(root);
            allInTree.AddRange(downstream);
            var dealers = allInTree.Where(n => n.StageKey == "DISTRIBUTOR").ToList();
            var sold = allInTree.Where(n => n.StageKey == "SOLD_SERIAL").ToList();

            return Results.Ok(new
            {
                direction = string.IsNullOrWhiteSpace(direction) ? "both" : direction.Trim().ToLowerInvariant(),
                rootNode = root,
                upstreamNodes = upstream,
                downstreamNodes = downstream,
                allNodes = allInTree,
                edges,
                drillsForLot,
                impactSummary = new
                {
                    totalNodesInChain = allInTree.Count,
                    upstreamCount = upstream.Count,
                    downstreamCount = downstream.Count,
                    affectedUnits = dealers.Count > 0 ? dealers.Sum(d => d.Quantity) : root.Quantity,
                    soldUnits = sold.Sum(s => s.Quantity),
                    dealerCount = dealers.Count
                }
            });
        });

        g.MapPost("/{lotCode}/mock-recall", async (
            HttpContext http,
            string lotCode,
            RunMockRecallRequest? req,
            LotGenealogyStore store,
            CancellationToken ct) =>
        {
            var actor = ResolveActor(http);
            var (drill, affected) = await store.RunMockRecallAsync(lotCode, req, actor, ct);
            if (drill is null)
                return Results.NotFound(new { error = $"Không tìm thấy lô hàng '{lotCode}' để chạy diễn tập thu hồi." });

            return Results.Ok(new
            {
                ok = true,
                drill,
                affectedNodes = affected
            });
        });

        // =====================================================================
        // End-to-End Multi-Hop Lot Genealogy BFS & Mock Recall Quarantine API
        // =====================================================================
        var traceGen = app.MapGroup("/api/v1/trace/genealogy").AddEndpointFilter(MiniTrace.Services.SessionTenant.HomeOnly)
            .WithTags("Lot Genealogy Graph")
            .RequireAuthorization();

        traceGen.MapGet("/", async (
            ILotGenealogyService svc,
            string? q,
            CancellationToken ct) =>
        {
            var chains = await svc.ListRootChainsAsync(q, ct);
            return Results.Ok(new { chains, total = chains.Count });
        });

        traceGen.MapGet("/{lotOrSerial}", async (
            string lotOrSerial,
            string? direction,
            int? depth,
            ILotGenealogyService svc,
            CancellationToken ct) =>
        {
            var decoded = Uri.UnescapeDataString(lotOrSerial);
            var graph = await svc.GetGenealogyGraphAsync(decoded, direction ?? "both", depth ?? 6, ct);
            if (graph is null)
                return Results.NotFound(new { error = $"Không tìm thấy mã lô hoặc serial '{decoded}' trong đồ thị phả hệ." });

            return Results.Ok(graph);
        });

        var recalls = app.MapGroup("/api/v1/recalls").AddEndpointFilter(MiniTrace.Services.SessionTenant.HomeOnly)
            .WithTags("Mock Recall & Quarantine")
            .RequireAuthorization();

        recalls.MapGet("/campaigns", async (
            ILotGenealogyService svc,
            int? limit,
            CancellationToken ct) =>
        {
            var items = await svc.ListCampaignsAsync(limit ?? 30, ct);
            return Results.Ok(new { items, total = items.Count });
        });

        recalls.MapGet("/campaigns/{id:int}", async (
            int id,
            ILotGenealogyService svc,
            CancellationToken ct) =>
        {
            var (campaign, notice) = await svc.GetCampaignDetailAsync(id, ct);
            if (campaign is null)
                return Results.NotFound(new { error = $"Không tìm thấy chiến dịch thu hồi #{id}." });
            return Results.Ok(new { campaign, recallNotice = notice });
        });

        recalls.MapPost("/simulate", async (
            HttpContext http,
            SimulateRecallRequest req,
            ILotGenealogyService svc,
            CancellationToken ct) =>
        {
            var actor = ResolveActor(http);
            var (res, err) = await svc.SimulateRecallAsync(req, actor, ct);
            if (res is null)
            {
                var status = string.IsNullOrWhiteSpace(req.LotCode) ? 400 : 404;
                return Results.Json(new { ok = false, error = err }, statusCode: status);
            }

            return Results.Ok(new
            {
                ok = true,
                campaign = res.Campaign,
                blastRadius = res.BlastRadius,
                graph = res.Graph,
                recallNoticePreview = res.RecallNoticePreview
            });
        });

        recalls.MapPost("/{id:int}/quarantine", async (
            HttpContext http,
            int id,
            QuarantineCampaignRequest? req,
            ILotGenealogyService svc,
            LotGenealogyStore store,
            CancellationToken ct) =>
        {
            var actor = ResolveActor(http);
            var (res, err) = await svc.QuarantineCampaignAsync(id, req, actor, ct);
            if (res is null)
                return Results.NotFound(new { ok = false, error = err });

            await store.MarkNodesQuarantinedAsync(res.RecallNotice.AffectedLotCodes, ct);

            return Results.Ok(new
            {
                ok = true,
                msg = $"Đã khóa cách ly chiến dịch {res.Campaign.Code}: {res.LockStats.LockedEdges} mắt xích, {res.LockStats.LockedPallets} pallet, {res.LockStats.LockedSerials} serial.",
                campaign = res.Campaign,
                lockStats = res.LockStats,
                recallNotice = res.RecallNotice
            });
        });

        return app;
    }
}
