using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public sealed record GenealogyNodeDto(
    string Code,
    string ChainCode,
    string Stage,
    int StageIndex,
    string StageLabel,
    int Depth,
    string DirectionFromRoot,
    string? ParentCode,
    string ProductCode,
    string ProductName,
    string PartnerName,
    string LocationName,
    string? WarehouseCode,
    string? DealerCode,
    decimal Qty,
    string Unit,
    string Status,
    string? SerialRange,
    string CreatedAtUtc);

public sealed record GenealogyEdgeDto(
    int Id,
    string ChainCode,
    string ParentCode,
    string ChildCode,
    string RelationType,
    string Stage,
    decimal Qty,
    string LocationName,
    string Status,
    string CreatedAtUtc);

public sealed record GenealogyDepthLevelDto(
    int Depth,
    string Label,
    List<GenealogyNodeDto> Nodes);

public sealed record GenealogySummaryDto(
    int TotalNodes,
    int TotalEdges,
    int UpstreamCount,
    int DownstreamCount,
    int MaxUpstreamDepth,
    int MaxDownstreamDepth,
    decimal TotalUnits,
    int WarehouseCount,
    int PalletCount,
    int DealerCount,
    int RetailScanCount,
    int QuarantinedCount);

public sealed record GenealogyGraphResult(
    string FocusCode,
    string Direction,
    int MaxDepth,
    GenealogyNodeDto RootNode,
    List<GenealogyNodeDto> Nodes,
    List<GenealogyEdgeDto> Edges,
    List<GenealogyDepthLevelDto> DepthLevels,
    GenealogySummaryDto Summary);

public sealed record ImpactedWarehouseDto(
    string WarehouseCode,
    string LocationName,
    List<string> LotCodes,
    int Units,
    int Pallets);

public sealed record ImpactedDealerDto(
    string DealerCode,
    string DealerName,
    string LocationName,
    List<string> LotCodes,
    int ShippedUnits,
    int RetailScans,
    int QuarantinedUnits);

public sealed record ImpactedPalletDto(
    string PalletCode,
    string WarehouseCode,
    string LocationName,
    int Units,
    string Status);

public sealed record ImpactedRetailScanDto(
    string ScanCode,
    string DealerName,
    string LocationName,
    int Units,
    string SerialRange,
    string? MaskedPhone,
    string Status);

public sealed record RecallBlastRadiusDto(
    string RootLotCode,
    string ProductName,
    string SeverityTier,
    int AffectedUnits,
    int ShippedUnits,
    int RetailScansCount,
    int ImpactedWarehousesCount,
    int ImpactedDealersCount,
    int ImpactedPalletsCount,
    double ElapsedMs,
    List<ImpactedWarehouseDto> ImpactedWarehouses,
    List<ImpactedDealerDto> ImpactedDealers,
    List<ImpactedPalletDto> ImpactedPallets,
    List<ImpactedRetailScanDto> RetailScans,
    List<string> AffectedLotCodes);

public sealed record RecallNoticeDto(
    string NoticeNo,
    string CampaignCode,
    string RootLotCode,
    string ProductName,
    string Status,
    string SeverityTier,
    string Reason,
    string? QuarantineNote,
    int QuarantinedUnits,
    int ImpactedWarehousesCount,
    int ImpactedDealersCount,
    int ShippedUnitsCount,
    int RetailScansCount,
    string IssuedBy,
    string IssuedAtUtc,
    List<ImpactedWarehouseDto> ImpactedWarehouses,
    List<ImpactedDealerDto> ImpactedDealers,
    List<ImpactedPalletDto> ImpactedPallets,
    List<string> AffectedLotCodes,
    List<string> ActionInstructions);

public sealed record RecallCampaignDto(
    int Id,
    string Code,
    string RootLotCode,
    string ProductName,
    string Direction,
    string Reason,
    int AffectedUnits,
    int QuarantinedUnits,
    int ImpactedWarehousesCount,
    int ImpactedDealersCount,
    int ShippedUnitsCount,
    int RetailScansCount,
    string Status,
    string CreatedBy,
    string? QuarantinedBy,
    string? QuarantineNote,
    string CreatedAtUtc,
    string? QuarantinedAtUtc,
    JsonElement ImpactSummary,
    JsonElement AuditTrail);

public sealed record SimulateRecallRequest(string? LotCode, string? Reason, string? Direction);
public sealed record QuarantineCampaignRequest(string? Note);

public sealed record QuarantineLockStatsDto(
    int LockedEdges,
    int LockedUnits,
    int LockedSerials,
    int LockedPallets,
    int LockedVerifiedIds);

public sealed record SimulateRecallResult(
    RecallCampaignDto Campaign,
    RecallBlastRadiusDto BlastRadius,
    GenealogyGraphResult Graph,
    RecallNoticeDto RecallNoticePreview);

public sealed record QuarantineCampaignResult(
    RecallCampaignDto Campaign,
    QuarantineLockStatsDto LockStats,
    RecallNoticeDto RecallNotice);

public interface ILotGenealogyService
{
    Task<List<object>> ListRootChainsAsync(string? q = null, CancellationToken ct = default);
    Task<GenealogyGraphResult?> GetGenealogyGraphAsync(string lotOrSerial, string direction = "both", int depth = 6, CancellationToken ct = default);
    Task<(SimulateRecallResult? Result, string? Error)> SimulateRecallAsync(SimulateRecallRequest req, string actor, CancellationToken ct = default);
    Task<(QuarantineCampaignResult? Result, string? Error)> QuarantineCampaignAsync(int id, QuarantineCampaignRequest? req, string actor, CancellationToken ct = default);
    Task<List<RecallCampaignDto>> ListCampaignsAsync(int limit = 30, CancellationToken ct = default);
    Task<(RecallCampaignDto? Campaign, RecallNoticeDto? Notice)> GetCampaignDetailAsync(int id, CancellationToken ct = default);
}

public sealed class LotGenealogyService(AppDbContext db) : ILotGenealogyService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private sealed record GraphData(
        Dictionary<string, GenealogyNodeDto> Nodes,
        List<LotGenealogyEdge> Edges,
        Dictionary<string, List<LotGenealogyEdge>> Outgoing,
        Dictionary<string, List<LotGenealogyEdge>> Incoming);

    public async Task<List<object>> ListRootChainsAsync(string? q = null, CancellationToken ct = default)
    {
        var edges = await db.LotGenealogyEdges.AsNoTracking()
            .OrderBy(e => e.ChainCode)
            .ThenBy(e => e.CreatedAtUtc)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = q.Trim();
            var matchedChains = edges
                .Where(e =>
                    e.ChainCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    e.ParentCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    e.ChildCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    e.ProductCode.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    e.ProductName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    e.PartnerName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    (e.SerialRange != null && e.SerialRange.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                .Select(e => e.ChainCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            edges = edges.Where(e => matchedChains.Contains(e.ChainCode)).ToList();
        }

        return edges
            .GroupBy(e => e.ChainCode)
            .Select(g =>
            {
                var ordered = g.OrderBy(e => StageOrder(e.Stage)).ThenBy(e => e.CreatedAtUtc).ToList();
                var finished = ordered.FirstOrDefault(e => e.Stage == "FinishedLot") ?? ordered.First();
                var raw = ordered.FirstOrDefault(e => e.ParentStage == "RawMaterial") ?? ordered.First();
                return (object)new
                {
                    chainCode = g.Key,
                    rawLotCode = raw.ParentCode,
                    focusLotCode = finished.ChildCode,
                    productCode = finished.ProductCode,
                    productName = finished.ProductName,
                    totalQty = finished.Qty,
                    unit = finished.Unit,
                    warehouseCode = finished.WarehouseCode,
                    status = ordered.Any(e => e.Status is "QUARANTINED" or "RECALLED") ? "QUARANTINED" : finished.Status,
                    edgeCount = ordered.Count,
                    dealerCount = ordered.Count(e => e.Stage == "Dealer")
                };
            })
            .ToList();
    }

    public async Task<GenealogyGraphResult?> GetGenealogyGraphAsync(
        string lotOrSerial,
        string direction = "both",
        int depth = 6,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(lotOrSerial)) return null;

        var dir = NormalizeDirection(direction);
        var maxDepth = Math.Clamp(depth <= 0 ? 6 : depth, 1, 12);

        var graph = await BuildGraphAsync(ct);
        var rootCode = ResolveTargetCode(lotOrSerial.Trim(), graph);
        if (rootCode is null || !graph.Nodes.TryGetValue(rootCode, out var baseRoot))
            return null;

        var visitedNodes = new Dictionary<string, GenealogyNodeDto>(StringComparer.OrdinalIgnoreCase);
        var collectedEdges = new Dictionary<string, GenealogyEdgeDto>(StringComparer.OrdinalIgnoreCase);

        var rootNode = baseRoot with { Depth = 0, DirectionFromRoot = "root" };
        visitedNodes[rootCode] = rootNode;

        // Multi-hop BFS Upstream (backward)
        if (dir is "backward" or "both")
        {
            var visitedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootCode };
            var queue = new Queue<(string Code, int Hop)>();
            queue.Enqueue((rootCode, 0));

            while (queue.Count > 0)
            {
                var (cur, hop) = queue.Dequeue();
                if (hop >= maxDepth) continue;
                if (!graph.Incoming.TryGetValue(cur, out var inEdges)) continue;

                foreach (var edge in inEdges)
                {
                    AddEdgeDto(collectedEdges, edge);
                    if (visitedUp.Add(edge.ParentCode) && graph.Nodes.TryGetValue(edge.ParentCode, out var parentNode))
                    {
                        var nextHop = hop + 1;
                        if (!visitedNodes.ContainsKey(edge.ParentCode))
                        {
                            visitedNodes[edge.ParentCode] = parentNode with
                            {
                                Depth = -nextHop,
                                DirectionFromRoot = "upstream"
                            };
                        }
                        queue.Enqueue((edge.ParentCode, nextHop));
                    }
                }
            }
        }

        // Multi-hop BFS Downstream (forward)
        if (dir is "forward" or "both")
        {
            var visitedDown = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { rootCode };
            var queue = new Queue<(string Code, int Hop)>();
            queue.Enqueue((rootCode, 0));

            while (queue.Count > 0)
            {
                var (cur, hop) = queue.Dequeue();
                if (hop >= maxDepth) continue;
                if (!graph.Outgoing.TryGetValue(cur, out var outEdges)) continue;

                foreach (var edge in outEdges)
                {
                    AddEdgeDto(collectedEdges, edge);
                    if (visitedDown.Add(edge.ChildCode) && graph.Nodes.TryGetValue(edge.ChildCode, out var childNode))
                    {
                        var nextHop = hop + 1;
                        if (!visitedNodes.ContainsKey(edge.ChildCode))
                        {
                            visitedNodes[edge.ChildCode] = childNode with
                            {
                                Depth = nextHop,
                                DirectionFromRoot = "downstream"
                            };
                        }
                        queue.Enqueue((edge.ChildCode, nextHop));
                    }
                }
            }
        }

        var nodes = visitedNodes.Values
            .OrderBy(n => n.Depth)
            .ThenBy(n => n.StageIndex)
            .ThenBy(n => n.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var edges = collectedEdges.Values
            .OrderBy(e => e.CreatedAtUtc)
            .ThenBy(e => e.ParentCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var depthLevels = nodes
            .GroupBy(n => n.Depth)
            .OrderBy(g => g.Key)
            .Select(g => new GenealogyDepthLevelDto(
                g.Key,
                g.Key == 0 ? "Lô trung tâm (Hop 0)"
                    : g.Key < 0 ? $"Ngược nguồn (Hop {g.Key})"
                    : $"Xuôi dòng (Hop +{g.Key})",
                g.ToList()))
            .ToList();

        var upstreamNodes = nodes.Where(n => n.Depth < 0).ToList();
        var downstreamNodes = nodes.Where(n => n.Depth > 0).ToList();
        var warehouseNodes = nodes.Where(n => !string.IsNullOrWhiteSpace(n.WarehouseCode) && n.Stage is "RawMaterial" or "ProductionBatch" or "FinishedLot" or "Pallet").ToList();
        var palletNodes = nodes.Where(n => n.Stage == "Pallet").ToList();
        var dealerNodes = nodes.Where(n => n.Stage == "Dealer").ToList();
        var retailNodes = nodes.Where(n => n.Stage == "RetailScan").ToList();

        var totalUnits = dealerNodes.Count > 0
            ? dealerNodes.Sum(d => d.Qty)
            : palletNodes.Count > 0
                ? palletNodes.Sum(p => p.Qty)
                : rootNode.Qty;

        var summary = new GenealogySummaryDto(
            TotalNodes: nodes.Count,
            TotalEdges: edges.Count,
            UpstreamCount: upstreamNodes.Count,
            DownstreamCount: downstreamNodes.Count,
            MaxUpstreamDepth: upstreamNodes.Count > 0 ? upstreamNodes.Max(n => Math.Abs(n.Depth)) : 0,
            MaxDownstreamDepth: downstreamNodes.Count > 0 ? downstreamNodes.Max(n => n.Depth) : 0,
            TotalUnits: totalUnits,
            WarehouseCount: warehouseNodes.Select(w => w.WarehouseCode!).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            PalletCount: palletNodes.Count,
            DealerCount: dealerNodes.Count,
            RetailScanCount: retailNodes.Count,
            QuarantinedCount: nodes.Count(n => n.Status is "QUARANTINED" or "RECALLED"));

        return new GenealogyGraphResult(
            FocusCode: rootCode,
            Direction: dir,
            MaxDepth: maxDepth,
            RootNode: rootNode,
            Nodes: nodes,
            Edges: edges,
            DepthLevels: depthLevels,
            Summary: summary);
    }

    public async Task<(SimulateRecallResult? Result, string? Error)> SimulateRecallAsync(
        SimulateRecallRequest req,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.LotCode))
            return (null, "Cần nhập mã lô, pallet hoặc serial để mô phỏng thu hồi.");

        var sw = Stopwatch.StartNew();
        var dir = NormalizeDirection(req.Direction ?? "both");
        var graph = await GetGenealogyGraphAsync(req.LotCode.Trim(), dir, 12, ct);
        if (graph is null)
            return (null, $"Không tìm thấy mã lô hoặc serial '{req.LotCode.Trim()}' trong đồ thị phả hệ.");

        // Blast radius focuses on root + downstream nodes (plus root if backward)
        var blastNodes = dir == "backward"
            ? graph.Nodes
            : graph.Nodes.Where(n => n.Depth >= 0).ToList();
        if (blastNodes.Count == 0) blastNodes = graph.Nodes;

        var impactedWarehouses = blastNodes
            .Where(n => !string.IsNullOrWhiteSpace(n.WarehouseCode) && n.Stage is "RawMaterial" or "ProductionBatch" or "FinishedLot" or "Pallet")
            .GroupBy(n => n.WarehouseCode!, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var fgOrPallet = g.Where(x => x.Stage == "Pallet").ToList();
                var unitsSource = fgOrPallet.Count > 0 ? fgOrPallet : g.ToList();
                return new ImpactedWarehouseDto(
                    WarehouseCode: g.Key,
                    LocationName: g.Select(x => x.LocationName).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? g.Key,
                    LotCodes: g.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    Units: (int)Math.Round(unitsSource.Sum(x => x.Qty)),
                    Pallets: g.Count(x => x.Stage == "Pallet"));
            })
            .OrderByDescending(w => w.Units)
            .ToList();

        var retailByParent = graph.Edges
            .Where(e => e.Stage == "RetailScan")
            .GroupBy(e => e.ParentCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (int)Math.Round(g.Sum(x => x.Qty)), StringComparer.OrdinalIgnoreCase);

        var impactedDealers = blastNodes
            .Where(n => n.Stage == "Dealer")
            .GroupBy(n => n.DealerCode ?? n.PartnerName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var lotCodes = g.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var retailCount = lotCodes.Sum(c => retailByParent.TryGetValue(c, out var rc) ? rc : 0);
                var shipped = (int)Math.Round(g.Sum(x => x.Qty));
                var quarantined = (int)Math.Round(g.Where(x => x.Status is "QUARANTINED" or "RECALLED").Sum(x => x.Qty));
                return new ImpactedDealerDto(
                    DealerCode: g.First().DealerCode ?? g.Key,
                    DealerName: g.First().PartnerName,
                    LocationName: g.First().LocationName,
                    LotCodes: lotCodes,
                    ShippedUnits: shipped,
                    RetailScans: retailCount,
                    QuarantinedUnits: quarantined);
            })
            .OrderByDescending(d => d.ShippedUnits)
            .ToList();

        var impactedPallets = blastNodes
            .Where(n => n.Stage == "Pallet")
            .Select(n => new ImpactedPalletDto(
                PalletCode: n.Code,
                WarehouseCode: n.WarehouseCode ?? "HUNGYEN",
                LocationName: n.LocationName,
                Units: (int)Math.Round(n.Qty),
                Status: n.Status))
            .ToList();

        // Also enrich retail scans with warranty activation logs (.AsNoTracking())
        var serialMatches = await FindMatchingWarrantyLogsAsync(blastNodes, ct);
        var retailScans = blastNodes
            .Where(n => n.Stage == "RetailScan")
            .Select(n =>
            {
                serialMatches.TryGetValue(n.Code, out var maskedPhone);
                return new ImpactedRetailScanDto(
                    ScanCode: n.Code,
                    DealerName: n.PartnerName,
                    LocationName: n.LocationName,
                    Units: (int)Math.Round(n.Qty),
                    SerialRange: n.SerialRange ?? n.Code,
                    MaskedPhone: maskedPhone,
                    Status: n.Status);
            })
            .ToList();

        var shippedUnits = impactedDealers.Sum(d => d.ShippedUnits);
        var retailScanTotal = retailScans.Sum(r => r.Units);
        var affectedUnits = shippedUnits > 0
            ? shippedUnits
            : impactedPallets.Count > 0
                ? impactedPallets.Sum(p => p.Units)
                : Math.Max(1, (int)Math.Round(graph.RootNode.Qty));

        var severity = (retailScanTotal > 0 || shippedUnits >= 500) ? "CRITICAL"
            : (impactedDealers.Count > 0 || shippedUnits > 0) ? "HIGH"
            : "MEDIUM";

        sw.Stop();
        var elapsedMs = Math.Max(1.0, Math.Round(sw.Elapsed.TotalMilliseconds, 1));
        var affectedLotCodes = blastNodes.Select(n => n.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var blastRadius = new RecallBlastRadiusDto(
            RootLotCode: graph.FocusCode,
            ProductName: graph.RootNode.ProductName,
            SeverityTier: severity,
            AffectedUnits: affectedUnits,
            ShippedUnits: shippedUnits,
            RetailScansCount: retailScanTotal,
            ImpactedWarehousesCount: impactedWarehouses.Count,
            ImpactedDealersCount: impactedDealers.Count,
            ImpactedPalletsCount: impactedPallets.Count,
            ElapsedMs: elapsedMs,
            ImpactedWarehouses: impactedWarehouses,
            ImpactedDealers: impactedDealers,
            ImpactedPallets: impactedPallets,
            RetailScans: retailScans,
            AffectedLotCodes: affectedLotCodes);

        var code = $"REC-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var reason = string.IsNullOrWhiteSpace(req.Reason)
            ? $"Mô phỏng thu hồi & đánh giá phạm vi ảnh hưởng cho lô {graph.FocusCode}"
            : req.Reason.Trim();
        var now = DateTime.UtcNow;

        var auditEntries = new[]
        {
            new
            {
                id = $"aud-{Guid.NewGuid():N}"[..12],
                actionLabel = $"Mô phỏng Mock Recall ({code})",
                actor,
                actorRole = "QA / Điều phối Thu hồi",
                timestamp = now.ToString("O"),
                note = reason,
                before = new
                {
                    status = "ACTIVE",
                    rootLotCode = graph.FocusCode,
                    quarantinedUnits = 0,
                    lockedLots = 0
                },
                after = new
                {
                    status = "Simulated",
                    rootLotCode = graph.FocusCode,
                    severityTier = severity,
                    affectedUnits,
                    impactedWarehousesCount = impactedWarehouses.Count,
                    impactedDealersCount = impactedDealers.Count,
                    shippedUnitsCount = shippedUnits,
                    retailScansCount = retailScanTotal
                }
            }
        };

        var campaign = new RecallCampaign
        {
            Code = code,
            RootLotCode = graph.FocusCode,
            ProductName = graph.RootNode.ProductName,
            Direction = dir,
            Reason = reason,
            AffectedUnits = affectedUnits,
            QuarantinedUnits = 0,
            ImpactedWarehousesCount = impactedWarehouses.Count,
            ImpactedDealersCount = impactedDealers.Count,
            ShippedUnitsCount = shippedUnits,
            RetailScansCount = retailScanTotal,
            ImpactSummaryJson = JsonSerializer.Serialize(blastRadius, JsonOpts),
            AuditTrailJson = JsonSerializer.Serialize(auditEntries, JsonOpts),
            Status = "Simulated",
            CreatedBy = actor,
            CreatedAtUtc = now
        };

        db.RecallCampaigns.Add(campaign);
        await db.SaveChangesAsync(ct);

        var dto = ToCampaignDto(campaign);
        var noticePreview = BuildRecallNotice(campaign, blastRadius);
        return (new SimulateRecallResult(dto, blastRadius, graph, noticePreview), null);
    }

    public async Task<(QuarantineCampaignResult? Result, string? Error)> QuarantineCampaignAsync(
        int id,
        QuarantineCampaignRequest? req,
        string actor,
        CancellationToken ct = default)
    {
        var campaign = await db.RecallCampaigns.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (campaign is null)
            return (null, $"Không tìm thấy chiến dịch thu hồi #{id}.");

        var note = string.IsNullOrWhiteSpace(req?.Note)
            ? $"Khóa cách ly 1-Click toàn bộ lô & pallet liên quan chiến dịch {campaign.Code}"
            : req!.Note.Trim();

        // Determine full downstream + root codes to quarantine
        var graph = await GetGenealogyGraphAsync(campaign.RootLotCode, "forward", 12, ct);
        var affectedCodes = graph?.Nodes.Select(n => n.Code).ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase) { campaign.RootLotCode };
        affectedCodes.Add(campaign.RootLotCode);

        var now = DateTime.UtcNow;
        var nowLocal = DateTime.Now;
        var nowStr = nowLocal.ToString("yyyy-MM-dd HH:mm:ss");

        var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            // 1. Lock LotGenealogyEdges
            var edges = await db.LotGenealogyEdges
                .Where(e => affectedCodes.Contains(e.ParentCode) || affectedCodes.Contains(e.ChildCode))
                .ToListAsync(ct);
            var lockedEdges = 0;
            foreach (var edge in edges)
            {
                if (!string.Equals(edge.Status, "QUARANTINED", StringComparison.OrdinalIgnoreCase))
                {
                    edge.Status = "QUARANTINED";
                    lockedEdges++;
                }
            }

            // 2. Lock TraceUnits
            var units = await db.Units
                .Where(u => affectedCodes.Contains(u.LotNo) || affectedCodes.Contains(u.Code))
                .ToListAsync(ct);
            foreach (var u in units)
            {
                u.FlagRecall = "1";
                u.RecallReason = $"{campaign.Reason} ({note})";
                u.RecalledAt = nowLocal;
                u.RecalledBy = actor;
            }

            // 3. Lock InvBalanceSerials
            var serials = await db.InvBalanceSerials
                .Where(s =>
                    affectedCodes.Contains(s.SerialNo_Actual) ||
                    (s.PartLotNo != null && affectedCodes.Contains(s.PartLotNo)) ||
                    (s.CanNo != null && affectedCodes.Contains(s.CanNo)) ||
                    (s.BoxNo != null && affectedCodes.Contains(s.BoxNo)) ||
                    (s.PalletSSCC != null && affectedCodes.Contains(s.PalletSSCC)))
                .ToListAsync(ct);
            foreach (var s in serials)
            {
                s.FlagRecall = "1";
                s.BlockStatus = "S";
                s.RecallReason = $"{campaign.Reason} ({note})";
                s.RecalledAt = nowStr;
                s.RecalledBy = actor;
                s.LogLUDTime = nowStr;
                s.LogLUBy = actor;
                s.UpdateBy = actor;
                s.UpdateDTime = nowLocal;
            }

            // 4. Lock InvPallets
            var palletCodes = affectedCodes.Concat(serials.Where(s => !string.IsNullOrWhiteSpace(s.PalletSSCC)).Select(s => s.PalletSSCC!))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var pallets = await db.InvPallets
                .Where(p => palletCodes.Contains(p.PalletSSCC))
                .ToListAsync(ct);
            foreach (var p in pallets)
            {
                p.Status = "RECALLED";
                p.Remark = string.IsNullOrWhiteSpace(p.Remark) ? $"[QUARANTINED] {campaign.Code}" : $"{p.Remark} | [QUARANTINED] {campaign.Code}";
                p.UpdatedAt = nowLocal;
            }

            // 5. Lock InvVerifiedIds
            var verifiedIds = await db.InvVerifiedIds
                .Where(v =>
                    affectedCodes.Contains(v.IDNo) ||
                    (v.ProductionLotNo != null && affectedCodes.Contains(v.ProductionLotNo)) ||
                    (v.CanNo != null && affectedCodes.Contains(v.CanNo)) ||
                    (v.BoxNo != null && affectedCodes.Contains(v.BoxNo)))
                .ToListAsync(ct);
            foreach (var v in verifiedIds)
            {
                v.FlagRecall = "1";
                v.FlagBlock = "1";
                v.BlockReason = $"{campaign.Code}: {note}";
                v.LogLUDTimeUTC = now.ToString("O");
                v.LogLUBy = actor;
            }

            // 6. Update RecallCampaign & AuditTrailJson
            var prevStatus = campaign.Status;
            var prevQuarantined = campaign.QuarantinedUnits;
            var quarantinedTotal = Math.Max(campaign.AffectedUnits, serials.Count + units.Count);

            campaign.Status = "Quarantined";
            campaign.QuarantinedUnits = quarantinedTotal;
            campaign.QuarantinedBy = actor;
            campaign.QuarantineNote = note;
            campaign.QuarantinedAtUtc = now;

            var history = DeserializeAuditList(campaign.AuditTrailJson);
            history.Add(new
            {
                id = $"aud-{Guid.NewGuid():N}"[..12],
                actionLabel = $"Khóa cách ly 1-Click ({campaign.Code})",
                actor,
                actorRole = "QA / Điều phối Thu hồi",
                timestamp = now.ToString("O"),
                note,
                before = new
                {
                    status = prevStatus,
                    quarantinedUnits = prevQuarantined,
                    lotStatus = "ACTIVE",
                    palletStatus = "SEALED"
                },
                after = new
                {
                    status = "Quarantined",
                    quarantinedUnits = quarantinedTotal,
                    lotStatus = "QUARANTINED",
                    palletStatus = "RECALLED",
                    lockedEdges = edges.Count,
                    lockedUnits = units.Count,
                    lockedSerials = serials.Count,
                    lockedPallets = pallets.Count,
                    lockedVerifiedIds = verifiedIds.Count
                }
            });
            campaign.AuditTrailJson = JsonSerializer.Serialize(history, JsonOpts);

            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var blastRadius = TryDeserializeBlastRadius(campaign);
            var notice = BuildRecallNotice(campaign, blastRadius);
            var lockStats = new QuarantineLockStatsDto(edges.Count, units.Count, serials.Count, pallets.Count, verifiedIds.Count);
            return (new QuarantineCampaignResult(ToCampaignDto(campaign), lockStats, notice), null);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
        finally
        {
            if (tx is not null) await tx.DisposeAsync();
        }
    }

    public async Task<List<RecallCampaignDto>> ListCampaignsAsync(int limit = 30, CancellationToken ct = default)
    {
        var items = await db.RecallCampaigns.AsNoTracking()
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(ct);
        return items.Select(ToCampaignDto).ToList();
    }

    public async Task<(RecallCampaignDto? Campaign, RecallNoticeDto? Notice)> GetCampaignDetailAsync(int id, CancellationToken ct = default)
    {
        var campaign = await db.RecallCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (campaign is null) return (null, null);
        var blast = TryDeserializeBlastRadius(campaign);
        return (ToCampaignDto(campaign), BuildRecallNotice(campaign, blast));
    }

    // -------------------------------------------------------------------------
    // Graph construction (.AsNoTracking() across LotGenealogyEdges + live GS1/WMS)
    // -------------------------------------------------------------------------
    private async Task<GraphData> BuildGraphAsync(CancellationToken ct)
    {
        var edges = await db.LotGenealogyEdges.AsNoTracking()
            .OrderBy(e => e.ChainCode)
            .ThenBy(e => e.CreatedAtUtc)
            .ToListAsync(ct);

        var nodes = new Dictionary<string, GenealogyNodeDto>(StringComparer.OrdinalIgnoreCase);
        var outgoing = new Dictionary<string, List<LotGenealogyEdge>>(StringComparer.OrdinalIgnoreCase);
        var incoming = new Dictionary<string, List<LotGenealogyEdge>>(StringComparer.OrdinalIgnoreCase);

        void RegisterEdge(LotGenealogyEdge e)
        {
            if (!outgoing.TryGetValue(e.ParentCode, out var outList))
            {
                outList = new List<LotGenealogyEdge>();
                outgoing[e.ParentCode] = outList;
            }
            if (!outList.Any(x => x.ChildCode.Equals(e.ChildCode, StringComparison.OrdinalIgnoreCase)))
                outList.Add(e);

            if (!incoming.TryGetValue(e.ChildCode, out var inList))
            {
                inList = new List<LotGenealogyEdge>();
                incoming[e.ChildCode] = inList;
            }
            if (!inList.Any(x => x.ParentCode.Equals(e.ParentCode, StringComparison.OrdinalIgnoreCase)))
                inList.Add(e);

            var pStage = NormalizeStage(e.ParentStage ?? InferParentStage(e.Stage));
            if (!nodes.ContainsKey(e.ParentCode))
            {
                nodes[e.ParentCode] = new GenealogyNodeDto(
                    Code: e.ParentCode,
                    ChainCode: e.ChainCode,
                    Stage: pStage,
                    StageIndex: StageOrder(pStage),
                    StageLabel: StageLabel(pStage),
                    Depth: 0,
                    DirectionFromRoot: "node",
                    ParentCode: null,
                    ProductCode: e.ProductCode,
                    ProductName: e.ProductName,
                    PartnerName: e.PartnerName,
                    LocationName: e.LocationName,
                    WarehouseCode: e.WarehouseCode,
                    DealerCode: null,
                    Qty: e.Qty,
                    Unit: e.Unit,
                    Status: e.Status,
                    SerialRange: e.SerialRange,
                    CreatedAtUtc: e.CreatedAtUtc.ToString("O"));
            }

            var cStage = NormalizeStage(e.Stage);
            nodes[e.ChildCode] = new GenealogyNodeDto(
                Code: e.ChildCode,
                ChainCode: e.ChainCode,
                Stage: cStage,
                StageIndex: StageOrder(cStage),
                StageLabel: StageLabel(cStage),
                Depth: 0,
                DirectionFromRoot: "node",
                ParentCode: e.ParentCode,
                ProductCode: e.ProductCode,
                ProductName: e.ProductName,
                PartnerName: e.PartnerName,
                LocationName: e.LocationName,
                WarehouseCode: e.WarehouseCode,
                DealerCode: e.DealerCode,
                Qty: e.Qty,
                Unit: e.Unit,
                Status: e.Status,
                SerialRange: e.SerialRange,
                CreatedAtUtc: e.CreatedAtUtc.ToString("O"));
        }

        foreach (var e in edges) RegisterEdge(e);

        // Augment dynamically from live InvBalanceSerials, InvPallets, TraceUnits (.AsNoTracking())
        var serials = await db.InvBalanceSerials.AsNoTracking().Take(500).ToListAsync(ct);
        var parts = (await db.MstParts.AsNoTracking().ToListAsync(ct))
            .GroupBy(p => p.PartCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var agents = (await db.MstAgents.AsNoTracking().ToListAsync(ct))
            .GroupBy(a => a.AgentCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var synthId = -1;
        foreach (var s in serials)
        {
            parts.TryGetValue(s.PartCode, out var mp);
            var prodName = mp?.PartName ?? s.PartCode;
            var lotCode = !string.IsNullOrWhiteSpace(s.PartLotNo) ? s.PartLotNo! : $"LOT-{s.PartCode}";
            var status = s.FlagRecall == "1" ? "QUARANTINED" : "ACTIVE";
            var chain = $"LIVE-{s.PartCode}";

            var curParent = lotCode;
            var curParentStage = "FinishedLot";

            if (!string.IsNullOrWhiteSpace(s.PalletSSCC))
            {
                var plt = s.PalletSSCC!;
                if (!outgoing.TryGetValue(curParent, out var ol) || !ol.Any(x => x.ChildCode.Equals(plt, StringComparison.OrdinalIgnoreCase)))
                {
                    var pe = new LotGenealogyEdge
                    {
                        Id = synthId--,
                        ChainCode = chain,
                        ParentCode = curParent,
                        ChildCode = plt,
                        RelationType = "PackedToPallet",
                        ParentStage = curParentStage,
                        Stage = "Pallet",
                        ProductCode = s.PartCode,
                        ProductName = prodName,
                        PartnerName = $"Kho {s.InvCode} · Pallet SSCC",
                        Qty = 1,
                        Unit = mp?.PartUnitCodeDefault ?? "Cái",
                        LocationName = $"Kho {s.InvCode}",
                        WarehouseCode = s.InvCode,
                        Status = status,
                        SerialRange = s.CanNo ?? s.SerialNo_Actual,
                        CreatedAtUtc = s.CreateDTime.ToUniversalTime()
                    };
                    edges.Add(pe);
                    RegisterEdge(pe);
                }
                curParent = plt;
                curParentStage = "Pallet";
            }
            else if (!string.IsNullOrWhiteSpace(s.CanNo))
            {
                var can = s.CanNo!;
                if (!outgoing.TryGetValue(curParent, out var ol) || !ol.Any(x => x.ChildCode.Equals(can, StringComparison.OrdinalIgnoreCase)))
                {
                    var ce = new LotGenealogyEdge
                    {
                        Id = synthId--,
                        ChainCode = chain,
                        ParentCode = curParent,
                        ChildCode = can,
                        RelationType = "PackedToPallet",
                        ParentStage = curParentStage,
                        Stage = "Pallet",
                        ProductCode = s.PartCode,
                        ProductName = prodName,
                        PartnerName = $"Thùng carton {can}",
                        Qty = 1,
                        Unit = mp?.PartUnitCodeDefault ?? "Cái",
                        LocationName = $"Kho {s.InvCode}",
                        WarehouseCode = s.InvCode,
                        Status = status,
                        SerialRange = s.SerialNo_Actual,
                        CreatedAtUtc = s.CreateDTime.ToUniversalTime()
                    };
                    edges.Add(ce);
                    RegisterEdge(ce);
                }
                curParent = can;
                curParentStage = "Pallet";
            }

            if (!string.IsNullOrWhiteSpace(s.AgentCode))
            {
                agents.TryGetValue(s.AgentCode!, out var ag);
                var dealerNodeCode = $"DEALER-{s.AgentCode}";
                if (!outgoing.TryGetValue(curParent, out var ol) || !ol.Any(x => x.ChildCode.Equals(dealerNodeCode, StringComparison.OrdinalIgnoreCase)))
                {
                    var de = new LotGenealogyEdge
                    {
                        Id = synthId--,
                        ChainCode = chain,
                        ParentCode = curParent,
                        ChildCode = dealerNodeCode,
                        RelationType = "ShippedToDealer",
                        ParentStage = curParentStage,
                        Stage = "Dealer",
                        ProductCode = s.PartCode,
                        ProductName = prodName,
                        PartnerName = ag?.AgentName ?? s.AgentCode!,
                        Qty = 1,
                        Unit = mp?.PartUnitCodeDefault ?? "Cái",
                        LocationName = ag?.ProvinceCode ?? s.AgentCode!,
                        WarehouseCode = s.InvCode,
                        DealerCode = s.AgentCode,
                        Status = status,
                        SerialRange = s.SerialNo_Actual,
                        CreatedAtUtc = s.CreateDTime.ToUniversalTime()
                    };
                    edges.Add(de);
                    RegisterEdge(de);
                }
                curParent = dealerNodeCode;
                curParentStage = "Dealer";
            }

            if (!nodes.ContainsKey(s.SerialNo_Actual))
            {
                var se = new LotGenealogyEdge
                {
                    Id = synthId--,
                    ChainCode = chain,
                    ParentCode = curParent,
                    ChildCode = s.SerialNo_Actual,
                    RelationType = "RetailActivated",
                    ParentStage = curParentStage,
                    Stage = "RetailScan",
                    ProductCode = s.PartCode,
                    ProductName = prodName,
                    PartnerName = !string.IsNullOrWhiteSpace(s.AgentCode) ? $"Serial tại {s.AgentCode}" : $"Tem Serial tại {s.InvCode}",
                    Qty = 1,
                    Unit = mp?.PartUnitCodeDefault ?? "Cái",
                    LocationName = s.AgentCode ?? s.InvCode,
                    WarehouseCode = s.InvCode,
                    DealerCode = s.AgentCode,
                    Status = status,
                    SerialRange = s.SerialNo_Actual,
                    CreatedAtUtc = s.CreateDTime.ToUniversalTime()
                };
                edges.Add(se);
                RegisterEdge(se);
            }
        }

        // Also include TraceUnits that aren't in LotGenealogyEdges
        var units = await db.Units.Include(u => u.Product).AsNoTracking().Take(200).ToListAsync(ct);
        foreach (var u in units)
        {
            if (nodes.ContainsKey(u.Code) && nodes.ContainsKey(u.LotNo)) continue;
            var status = u.FlagRecall == "1" ? "QUARANTINED" : "ACTIVE";
            if (!string.IsNullOrWhiteSpace(u.LotNo) && !nodes.ContainsKey(u.Code))
            {
                var ue = new LotGenealogyEdge
                {
                    Id = synthId--,
                    ChainCode = $"UNIT-{u.LotNo}",
                    ParentCode = u.LotNo,
                    ChildCode = u.Code,
                    RelationType = "ProducedBatch",
                    ParentStage = "ProductionBatch",
                    Stage = "FinishedLot",
                    ProductCode = u.Product?.Code ?? u.Code,
                    ProductName = u.Product?.Name ?? u.LotNo,
                    PartnerName = u.Product?.Manufacturer ?? "Nhà máy",
                    Qty = 1,
                    Unit = "Đơn vị",
                    LocationName = u.Product?.Origin ?? "Việt Nam",
                    Status = status,
                    SerialRange = u.Code,
                    CreatedAtUtc = u.CreatedAt.ToUniversalTime()
                };
                edges.Add(ue);
                RegisterEdge(ue);
            }
        }

        return new GraphData(nodes, edges, outgoing, incoming);
    }

    private static string? ResolveTargetCode(string query, GraphData graph)
    {
        if (graph.Nodes.ContainsKey(query))
            return graph.Nodes.Keys.First(k => k.Equals(query, StringComparison.OrdinalIgnoreCase));

        // Match suffix of QR URL or partial serial/lot
        var exactSerial = graph.Nodes.Values.FirstOrDefault(n =>
            n.Code.EndsWith(query, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(n.SerialRange) && n.SerialRange.Contains(query, StringComparison.OrdinalIgnoreCase)));
        if (exactSerial is not null) return exactSerial.Code;

        var contains = graph.Nodes.Values.FirstOrDefault(n =>
            n.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            n.ProductCode.Equals(query, StringComparison.OrdinalIgnoreCase));
        return contains?.Code;
    }

    private async Task<Dictionary<string, string>> FindMatchingWarrantyLogsAsync(
        List<GenealogyNodeDto> blastNodes,
        CancellationToken ct)
    {
        var codes = blastNodes.Select(n => n.Code.ToUpperInvariant()).ToHashSet();
        var logs = await db.InvWarrantyActivationLogs.AsNoTracking()
            .Where(w => codes.Contains(w.SerialNo_Actual.ToUpper()))
            .ToListAsync(ct);

        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in logs)
        {
            if (!dict.ContainsKey(l.SerialNo_Actual))
                dict[l.SerialNo_Actual] = MaskPhone(l.CustomerPhoneNo);
        }
        return dict;
    }

    private static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return "—";
        var p = phone.Trim();
        if (p.Length <= 6) return new string('*', p.Length);
        return $"{p[..3]}***{p[^3..]}";
    }

    private static void AddEdgeDto(Dictionary<string, GenealogyEdgeDto> map, LotGenealogyEdge e)
    {
        var key = $"{e.ParentCode}->{e.ChildCode}";
        if (map.ContainsKey(key)) return;
        map[key] = new GenealogyEdgeDto(
            e.Id,
            e.ChainCode,
            e.ParentCode,
            e.ChildCode,
            e.RelationType,
            e.Stage,
            e.Qty,
            e.LocationName,
            e.Status,
            e.CreatedAtUtc.ToString("O"));
    }

    private static string NormalizeDirection(string? dir)
    {
        var d = (dir ?? "both").Trim().ToLowerInvariant();
        return d is "forward" or "backward" or "both" ? d : "both";
    }

    private static string NormalizeStage(string? stage) => (stage ?? "").Trim() switch
    {
        "RAW_MATERIAL" or "RawMaterial" => "RawMaterial",
        "PRODUCTION" or "ProductionBatch" => "ProductionBatch",
        "FINISHED_GOODS" or "FinishedLot" => "FinishedLot",
        "Pallet" or "PALLET" => "Pallet",
        "DISTRIBUTOR" or "Dealer" => "Dealer",
        "SOLD_SERIAL" or "RetailScan" => "RetailScan",
        _ => "FinishedLot"
    };

    private static string InferParentStage(string? childStage) => NormalizeStage(childStage) switch
    {
        "ProductionBatch" => "RawMaterial",
        "FinishedLot" => "ProductionBatch",
        "Pallet" => "FinishedLot",
        "Dealer" => "Pallet",
        "RetailScan" => "Dealer",
        _ => "RawMaterial"
    };

    private static int StageOrder(string stage) => NormalizeStage(stage) switch
    {
        "RawMaterial" => 1,
        "ProductionBatch" => 2,
        "FinishedLot" => 3,
        "Pallet" => 4,
        "Dealer" => 5,
        "RetailScan" => 6,
        _ => 3
    };

    private static string StageLabel(string stage) => NormalizeStage(stage) switch
    {
        "RawMaterial" => "1. Nguyên liệu đầu vào",
        "ProductionBatch" => "2. Lô sản xuất",
        "FinishedLot" => "3. Lô thành phẩm",
        "Pallet" => "4. Pallet SSCC-18",
        "Dealer" => "5. Đại lý phân phối",
        "RetailScan" => "6. Tem bán lẻ / NTD",
        _ => stage
    };

    private static RecallCampaignDto ToCampaignDto(RecallCampaign c)
    {
        using var sumDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(c.ImpactSummaryJson) ? "{}" : c.ImpactSummaryJson);
        using var audDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(c.AuditTrailJson) ? "[]" : c.AuditTrailJson);
        return new RecallCampaignDto(
            Id: c.Id,
            Code: c.Code,
            RootLotCode: c.RootLotCode,
            ProductName: c.ProductName ?? c.RootLotCode,
            Direction: c.Direction,
            Reason: c.Reason,
            AffectedUnits: c.AffectedUnits,
            QuarantinedUnits: c.QuarantinedUnits,
            ImpactedWarehousesCount: c.ImpactedWarehousesCount,
            ImpactedDealersCount: c.ImpactedDealersCount,
            ShippedUnitsCount: c.ShippedUnitsCount,
            RetailScansCount: c.RetailScansCount,
            Status: c.Status,
            CreatedBy: c.CreatedBy,
            QuarantinedBy: c.QuarantinedBy,
            QuarantineNote: c.QuarantineNote,
            CreatedAtUtc: c.CreatedAtUtc.ToString("O"),
            QuarantinedAtUtc: c.QuarantinedAtUtc?.ToString("O"),
            ImpactSummary: sumDoc.RootElement.Clone(),
            AuditTrail: audDoc.RootElement.Clone());
    }

    private static List<object> DeserializeAuditList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<object>();
        try
        {
            return JsonSerializer.Deserialize<List<object>>(json, JsonOpts) ?? new List<object>();
        }
        catch
        {
            return new List<object>();
        }
    }

    private static RecallBlastRadiusDto? TryDeserializeBlastRadius(RecallCampaign c)
    {
        if (string.IsNullOrWhiteSpace(c.ImpactSummaryJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<RecallBlastRadiusDto>(c.ImpactSummaryJson, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    private static RecallNoticeDto BuildRecallNotice(RecallCampaign c, RecallBlastRadiusDto? blast)
    {
        var warehouses = blast?.ImpactedWarehouses ?? new List<ImpactedWarehouseDto>();
        var dealers = blast?.ImpactedDealers ?? new List<ImpactedDealerDto>();
        var pallets = blast?.ImpactedPallets ?? new List<ImpactedPalletDto>();
        var lotCodes = blast?.AffectedLotCodes ?? new List<string> { c.RootLotCode };
        var sev = blast?.SeverityTier ?? (c.RetailScansCount > 0 ? "CRITICAL" : "HIGH");

        return new RecallNoticeDto(
            NoticeNo: $"TBTH-{c.Code}",
            CampaignCode: c.Code,
            RootLotCode: c.RootLotCode,
            ProductName: c.ProductName ?? c.RootLotCode,
            Status: c.Status,
            SeverityTier: sev,
            Reason: c.Reason,
            QuarantineNote: c.QuarantineNote,
            QuarantinedUnits: c.QuarantinedUnits > 0 ? c.QuarantinedUnits : c.AffectedUnits,
            ImpactedWarehousesCount: c.ImpactedWarehousesCount,
            ImpactedDealersCount: c.ImpactedDealersCount,
            ShippedUnitsCount: c.ShippedUnitsCount,
            RetailScansCount: c.RetailScansCount,
            IssuedBy: c.QuarantinedBy ?? c.CreatedBy,
            IssuedAtUtc: (c.QuarantinedAtUtc ?? c.CreatedAtUtc).ToString("O"),
            ImpactedWarehouses: warehouses,
            ImpactedDealers: dealers,
            ImpactedPallets: pallets,
            AffectedLotCodes: lotCodes,
            ActionInstructions:
            [
                $"1. Ngừng ngay việc xuất kho, giao nhận và bán lẻ đối với lô {c.RootLotCode} và các pallet/thùng liên đới.",
                "2. Chuyển toàn bộ hàng tồn thuộc danh sách kho và đại lý trên vào khu vực BIỆT TRỮ (QUARANTINE), gắn biển cảnh báo đỏ.",
                "3. Đối chiếu số lượng thực tế tại điểm phân phối, xác nhận biên bản thu hồi trên MiniTrace trong vòng 24 giờ.",
                "4. Liên hệ các khách hàng đã kích hoạt tem bán lẻ (nếu có) để hỗ trợ đổi trả hoặc kiểm tra kỹ thuật miễn phí."
            ]);
    }
}
