using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Endpoints;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

public sealed class LotGenealogyTests
{
    private static async Task<(LotGenealogyStore store, string dbPath)> CreateStoreAsync()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"minitrace_lg_{Guid.NewGuid():N}.db");
        var store = new LotGenealogyStore($"Data Source={dbPath}");
        await store.EnsureInitializedAsync();
        return (store, dbPath);
    }

    private static async Task CleanupAsync(LotGenealogyStore store, string dbPath)
    {
        await store.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(dbPath)) File.Delete(dbPath);
    }

    [Fact]
    public async Task Seed_CreatesAtLeastEightMultiStageChains_AndThreeMockRecallDrills()
    {
        var (store, dbPath) = await CreateStoreAsync();
        try
        {
            var nodes = await store.ListNodesAsync(null, null, null);
            var drills = await store.ListDrillsAsync();

            var chainCount = nodes.Select(n => n.ChainCode).Distinct().Count();
            Assert.True(chainCount >= 8, $"Expected >= 8 lot chains, got {chainCount}");
            Assert.True(drills.Count >= 3, $"Expected >= 3 historical recall drills, got {drills.Count}");
            Assert.Contains(nodes, n => n.StageKey == "RAW_MATERIAL");
            Assert.Contains(nodes, n => n.StageKey == "PRODUCTION");
            Assert.Contains(nodes, n => n.StageKey == "FINISHED_GOODS");
            Assert.Contains(nodes, n => n.StageKey == "DISTRIBUTOR");
            Assert.Contains(nodes, n => n.StageKey == "SOLD_SERIAL");
        }
        finally
        {
            await CleanupAsync(store, dbPath);
        }
    }

    [Fact]
    public async Task GetTree_ReturnsFullUpstreamAndDownstreamNodes_AndEdges()
    {
        var (store, dbPath) = await CreateStoreAsync();
        try
        {
            var (root, upstream, downstream, edges, _) = await store.GetTreeAsync("FG-2601-C", "both");

            Assert.NotNull(root);
            Assert.Equal("FINISHED_GOODS", root!.StageKey);
            Assert.Equal(2, upstream.Count); // RAW_MATERIAL -> PRODUCTION
            Assert.True(downstream.Count >= 3); // 2 DISTRIBUTORs + SOLD_SERIAL
            Assert.NotEmpty(edges);
            Assert.Contains(upstream, u => u.StageKey == "RAW_MATERIAL");
            Assert.Contains(downstream, d => d.StageKey == "SOLD_SERIAL");
        }
        finally
        {
            await CleanupAsync(store, dbPath);
        }
    }

    [Fact]
    public async Task RunMockRecall_CalculatesImpactMetrics_AndPersistsImmutableAudit()
    {
        var (store, dbPath) = await CreateStoreAsync();
        try
        {
            var beforeDrills = await store.ListDrillsAsync();
            var (drill, affected) = await store.RunMockRecallAsync(
                "FG-2603-C",
                new RunMockRecallRequest("forward", "Diễn tập kiểm định ISO 22000", 97.5),
                "qa.manager@vinatrace.vn");

            Assert.NotNull(drill);
            Assert.NotEmpty(affected);
            Assert.Equal("FG-2603-C", drill!.TargetLotCode);
            Assert.True(drill.AffectedUnits > 0);
            Assert.True(drill.AffectedDealers >= 2);
            Assert.True(drill.RecoveryRatePct > 90.0);
            Assert.True(drill.ElapsedSeconds > 0);
            Assert.Equal("MOCK_RECALL_VERIFIED", drill.After.GetProperty("status").GetString());

            var afterDrills = await store.ListDrillsAsync();
            Assert.Equal(beforeDrills.Count + 1, afterDrills.Count);
            Assert.Contains(afterDrills, d => d.DrillCode == drill.DrillCode);
        }
        finally
        {
            await CleanupAsync(store, dbPath);
        }
    }

    private static async Task<(AppDbContext db, LotGenealogyService svc, SqliteConnection conn)> CreateEfGenealogyAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, new LotGenealogyService(db), conn);
    }

    [Fact]
    public async Task BfsGenealogy_RespectsDirectionAndDepth_AcrossSixStages()
    {
        var (db, svc, conn) = await CreateEfGenealogyAsync();
        await using var _ = conn;
        await using var __ = db;

        // Depth 1 from FG-2601-C should include only immediate neighbors: PRD-2601-B (-1) and Pallets (+1)
        var depth1 = await svc.GetGenealogyGraphAsync("FG-2601-C", "both", 1);
        Assert.NotNull(depth1);
        Assert.Equal("FG-2601-C", depth1!.FocusCode);
        Assert.Contains(depth1.Nodes, n => n.Code == "PRD-2601-B" && n.Depth == -1);
        Assert.Contains(depth1.Nodes, n => n.Stage == "Pallet" && n.Depth == 1);
        Assert.DoesNotContain(depth1.Nodes, n => n.Stage == "RawMaterial");
        Assert.DoesNotContain(depth1.Nodes, n => n.Stage == "Dealer");

        // Full depth=6 forward from RM-2601-A reaches RawMaterial -> ProductionBatch -> FinishedLot -> Pallet -> Dealer -> RetailScan
        var fwd6 = await svc.GetGenealogyGraphAsync("RM-2601-A", "forward", 6);
        Assert.NotNull(fwd6);
        Assert.Equal(0, fwd6!.Summary.UpstreamCount);
        Assert.True(fwd6.Summary.MaxDownstreamDepth >= 5);
        Assert.Contains(fwd6.Nodes, n => n.Stage == "RawMaterial" && n.Depth == 0);
        Assert.Contains(fwd6.Nodes, n => n.Stage == "ProductionBatch");
        Assert.Contains(fwd6.Nodes, n => n.Stage == "FinishedLot");
        Assert.Contains(fwd6.Nodes, n => n.Stage == "Pallet");
        Assert.Contains(fwd6.Nodes, n => n.Stage == "Dealer");
        Assert.Contains(fwd6.Nodes, n => n.Stage == "RetailScan");

        // Backward from SER-2601-S1 traces back to RM-2601-A
        var bwd6 = await svc.GetGenealogyGraphAsync("SER-2601-S1", "backward", 6);
        Assert.NotNull(bwd6);
        Assert.Equal(0, bwd6!.Summary.DownstreamCount);
        Assert.Contains(bwd6.Nodes, n => n.Code == "RM-2601-A" && n.Depth < 0);
    }

    [Fact]
    public async Task SimulateAndQuarantine_AtomicallyLocksEdgesUnitsSerialsPallets_AndEmitsRecallNotice()
    {
        var (db, svc, conn) = await CreateEfGenealogyAsync();
        await using var _ = conn;
        await using var __ = db;

        // Pick a live seeded carton/lot linked to serials & pallet in AppDbContext (THU-TS-20260003)
        var (simRes, simErr) = await svc.SimulateRecallAsync(
            new SimulateRecallRequest("FG-2601-C", "Kiểm định sai số lớp men lô 01", "both"),
            "qa.tester@vinatrace.vn");

        Assert.Null(simErr);
        Assert.NotNull(simRes);
        Assert.Equal("Simulated", simRes!.Campaign.Status);
        Assert.True(simRes.BlastRadius.ImpactedWarehousesCount >= 1);
        Assert.True(simRes.BlastRadius.ImpactedDealersCount >= 2);
        Assert.True(simRes.BlastRadius.ShippedUnits > 0);
        Assert.True(simRes.BlastRadius.RetailScansCount > 0);

        var (quarRes, quarErr) = await svc.QuarantineCampaignAsync(
            simRes.Campaign.Id,
            new QuarantineCampaignRequest("Niêm phong khẩn cấp toàn bộ kho & đại lý"),
            "qa.lead@vinatrace.vn");

        Assert.Null(quarErr);
        Assert.NotNull(quarRes);
        Assert.Equal("Quarantined", quarRes!.Campaign.Status);
        Assert.True(quarRes.Campaign.QuarantinedUnits > 0);
        Assert.NotNull(quarRes.Campaign.QuarantinedAtUtc);
        Assert.True(quarRes.LockStats.LockedEdges >= 6);
        Assert.StartsWith("TBTH-", quarRes.RecallNotice.NoticeNo);
        Assert.NotEmpty(quarRes.RecallNotice.ActionInstructions);

        // Verify downstream edges are QUARANTINED in DB
        var lockedEdges = await db.LotGenealogyEdges.AsNoTracking()
            .Where(e => e.ChainCode == "CH-01" && e.Stage != "ProductionBatch")
            .ToListAsync();
        Assert.All(lockedEdges, e => Assert.Equal("QUARANTINED", e.Status));

        // Verify live serial + pallet cascade lock via SimulateRecallAsync on THU-TS-20260003
        var (simLive, errLive) = await svc.SimulateRecallAsync(
            new SimulateRecallRequest("THU-TS-20260003", "Khóa lô thùng thực tế", "both"),
            "qa.lead@vinatrace.vn");
        Assert.Null(errLive);
        Assert.NotNull(simLive);

        var (quarLive, errQuarLive) = await svc.QuarantineCampaignAsync(
            simLive!.Campaign.Id,
            new QuarantineCampaignRequest("Lock live carton & pallet"),
            "qa.lead@vinatrace.vn");
        Assert.Null(errQuarLive);
        Assert.NotNull(quarLive);
        Assert.True(quarLive!.LockStats.LockedSerials >= 2);
        Assert.True(quarLive.LockStats.LockedPallets >= 1);

        var ser = await db.InvBalanceSerials.AsNoTracking().FirstAsync(s => s.CanNo == "THU-TS-20260003");
        Assert.Equal("1", ser.FlagRecall);
        Assert.Equal("S", ser.BlockStatus);
    }
}
