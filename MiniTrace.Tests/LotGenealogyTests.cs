using Microsoft.Data.Sqlite;
using MiniTrace.Endpoints;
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
}
