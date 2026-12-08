using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

public class Phase2EEnterpriseTests
{
    private sealed class StubHttpFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
                => throw new HttpRequestException("stub");
        }
    }

    private static async Task<(AppDbContext db, TraceService traceSvc, InventoryReportAndSerialService invSvc, SqliteConnection conn)> NewSeededAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, new TraceService(db, new StubHttpFactory()), new InventoryReportAndSerialService(db), conn);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MiniTrace.csproj")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("MiniTrace.csproj not found.");
    }

    [Fact]
    public void PureReactSpa_HasZeroStaticHtmlZeroRazorViewsZeroIframeAndZeroOldBrand()
    {
        var root = FindRepoRoot();
        var wwwroot = Path.Combine(root, "wwwroot");
        var htmlFiles = Directory.GetFiles(wwwroot, "*.html", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(wwwroot, p).Replace('\\', '/'))
            .ToList();
        Assert.Equal(new[] { "index.html" }, htmlFiles);

        Assert.False(Directory.Exists(Path.Combine(root, "Views")));
        Assert.Empty(Directory.GetFiles(root, "*.cshtml", SearchOption.AllDirectories));

        var srcDir = Path.Combine(root, "clientapp", "src");
        var srcFiles = Directory.GetFiles(srcDir, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".js") || f.EndsWith(".jsx") || f.EndsWith(".css"))
            .ToList();
        foreach (var file in srcFiles)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("<iframe", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("idocNet", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("eCore", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Gs1PalletSscc18_PackTreeUnpack_And_UnifiedLookupByPallet()
    {
        var (db, traceSvc, _, conn) = await NewSeededAsync();
        using (conn)
        {
            var seededPallets = await traceSvc.ListPalletsAsync();
            Assert.True(seededPallets.Count >= 3);

            var unpacked = await db.InvBalanceSerials
                .FirstAsync(s => s.CanNo != null && s.CanNo != "" && s.PalletSSCC == null && s.FlagRecall != "1" && s.FlagNG != "1");

            var (okPack, _, pallet, count) = await traceSvc.PackPalletAsync(new PackPalletReq
            {
                InvCode = unpacked.InvCode,
                CanNos = [unpacked.CanNo!],
                Actor = "tester",
                Seal = true
            });
            Assert.True(okPack);
            Assert.NotNull(pallet);
            Assert.Equal(18, pallet!.PalletSSCC.Length);
            Assert.True(count >= 1);

            var tree = await traceSvc.GetPalletTreeAsync(pallet.PalletSSCC);
            Assert.NotNull(tree);
            Assert.Equal(count, tree!.TotalSerials);
            Assert.Contains(tree.Cartons, c => c.CanNo == unpacked.CanNo);

            var lookup = await traceSvc.PublicUnifiedLookupAsync(pallet.PalletSSCC);
            Assert.NotNull(lookup);
            Assert.Equal("Pallet", lookup!.SourceType);
            Assert.Equal(pallet.PalletSSCC, lookup.PalletSSCC);

            var (okUnpack, _, updatedPallet, removed) = await traceSvc.UnpackPalletAsync(pallet.PalletSSCC, new UnpackPalletReq
            {
                CanNos = [unpacked.CanNo!],
                Actor = "tester"
            });
            Assert.True(okUnpack);
            Assert.Equal(count, removed);
            Assert.Equal(0, updatedPallet!.SerialCount);
        }
    }

    [Fact]
    public async Task CustodyVerification_Computes8StageCompletionAndSha256ChainDigest()
    {
        var (_, traceSvc, _, conn) = await NewSeededAsync();
        using (conn)
        {
            var fullRes = await traceSvc.PublicUnifiedLookupAsync("89VGC2026001");
            Assert.NotNull(fullRes);
            Assert.NotNull(fullRes!.CustodyVerification);
            Assert.Equal(8, fullRes.CustodyVerification!.VerifiedCount);
            Assert.Equal(100.0, fullRes.CustodyVerification.CompletionPct);
            Assert.Equal("FULL_8_STAGE_VERIFIED", fullRes.CustodyVerification.IntegrityStatus);
            Assert.False(string.IsNullOrWhiteSpace(fullRes.CustodyVerification.ChainDigestSha256));

            var gapRes = await traceSvc.PublicUnifiedLookupAsync("89VGC2026016");
            Assert.NotNull(gapRes);
            Assert.NotNull(gapRes!.CustodyVerification);
            Assert.Equal("1", gapRes.FlagRecall);
            Assert.True(gapRes.CustodyVerification!.VerifiedCount < 8);
        }
    }

    [Fact]
    public async Task RecallImpactSimulation_And_CascadeExecute_BlocksOutInv()
    {
        var (db, traceSvc, invSvc, conn) = await NewSeededAsync();
        using (conn)
        {
            var impactBefore = await traceSvc.SimulateRecallImpactAsync("THU-TS-20260003");
            Assert.True(impactBefore.MatchedSerialsCount >= 2);
            Assert.True(impactBefore.UniquePalletsCount >= 1);
            Assert.NotEmpty(impactBefore.BackwardOrigins);

            var (okCascade, _, _, updatedSer, updatedPal) = await traceSvc.ExecuteCascadeRecallAsync(new CascadeRecallReq
            {
                Query = "THU-TS-20260003",
                Recall = true,
                Reason = "Kiểm tra thu hồi dây chuyền lô Tiên Sơn",
                Actor = "qa01"
            });
            Assert.True(okCascade);
            Assert.True(updatedSer >= 2);
            Assert.True(updatedPal >= 1);

            var targetSerial = await db.InvBalanceSerials.FirstAsync(s => s.CanNo == "THU-TS-20260003");
            Assert.Equal("1", targetSerial.FlagRecall);
            Assert.Equal("S", targetSerial.BlockStatus);

            var (_, outRows) = await invSvc.ParseAndValidateOutInvAsync("THU-TS-20260003\nDL-HN01", allowBox: false);
            Assert.Single(outRows);
            Assert.Equal("0", outRows[0].InputStatus);
            Assert.Equal("SERIAL_RECALL_BLOCKED", outRows[0].ErrMapCode);

            var (okSaveOut, _, errSaveOut, _, _) = await invSvc.SaveOutInvAsync(
                [new OutInvSerialDtlRow { SerialNo_Actual = targetSerial.SerialNo_Actual, AgentCode = "DL-HN01" }],
                "qa01");
            Assert.False(okSaveOut);
            Assert.Equal("SERIAL_RECALL_BLOCKED", errSaveOut);
        }
    }

    [Fact]
    public async Task TraceabilityBiReport_ComputesFunnelsAndAggregationCoverages()
    {
        var (_, traceSvc, _, conn) = await NewSeededAsync();
        using (conn)
        {
            var bi = await traceSvc.GetTraceabilityBiReportAsync();
            Assert.True(bi.TotalProducts >= 14);
            Assert.True(bi.TotalTraceUnits >= 16);
            Assert.Equal(8, bi.StageFunnel.Count);
            Assert.True(bi.TotalSerials > 0);
            Assert.True(bi.TotalPallets >= 3);
            Assert.True(bi.PalletCoveragePct > 0);
            Assert.NotEmpty(bi.TopParts);
        }
    }
}
