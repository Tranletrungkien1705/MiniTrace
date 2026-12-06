using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>Test truy xuất: tạo đơn vị sinh sự kiện Sản xuất, sự kiện forward-only, tra cứu công khai xuyên tenant.</summary>
public class TraceServiceTests
{
    private static (AppDbContext db, ITraceService svc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        db.Database.EnsureCreated();
        return (db, new TraceService(db, new StubHttpFactory()), conn);
    }

    private sealed class StubHttpFactory : System.Net.Http.IHttpClientFactory
    {
        public System.Net.Http.HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : System.Net.Http.HttpMessageHandler
        {
            protected override System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage r, System.Threading.CancellationToken c)
                => throw new System.Net.Http.HttpRequestException("stub");
        }
    }

    private static async Task<int> NewUnit(ITraceService svc)
    {
        var pid = await svc.CreateProductAsync(new Product { Code = "8931", Name = "Gạo ST25", Origin = "Sóc Trăng", Manufacturer = "HTX A" });
        return await svc.CreateUnitAsync(pid, "LOT-01");
    }

    [Fact]
    public async Task CreateUnit_SeedsProducedEvent_WithGlobalCode()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            var u = await svc.GetUnitAsync(id);
            Assert.Single(u!.Events);
            Assert.Equal(EventType.Produced, u.Events[0].Type);
            Assert.StartsWith("89", u.Code);
        }
    }

    [Fact]
    public async Task AddEvent_ForwardOnly_Advances()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            var (ok, _) = await svc.AddEventAsync(id, EventType.Packed, "Kho A", "NV", null);
            Assert.True(ok);
            Assert.Equal(EventType.Packed, (await svc.GetUnitAsync(id))!.LastStage);
        }
    }

    [Fact]
    public async Task AddEvent_Backward_Blocked()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            await svc.AddEventAsync(id, EventType.Shipped, "X", "Y", null);    // nhảy tới Shipped
            var (ok, msg) = await svc.AddEventAsync(id, EventType.Packed, "X", "Y", null);  // lùi về Packed
            Assert.False(ok);
            Assert.Contains("phải sau", msg);
        }
    }

    [Fact]
    public async Task AddEvent_SameStage_Blocked()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            var (ok, _) = await svc.AddEventAsync(id, EventType.Produced, "X", "Y", null);  // trùng Produced
            Assert.False(ok);
        }
    }

    [Fact]
    public async Task PublicLookup_FindsByCode_CrossTenant()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            var u = await svc.GetUnitAsync(id);
            var found = await svc.PublicLookupAsync(u!.Code);
            Assert.NotNull(found);
            Assert.Equal("Gạo ST25", found!.Product.Name);
        }
    }

    [Fact]
    public async Task Dashboard_CountsCompletedWhenSold()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            await svc.AddEventAsync(id, EventType.Sold, "Cửa hàng", "NV", null);
            var d = await svc.DashboardAsync();
            Assert.Equal(1, d.Completed);
            Assert.Equal(1, d.Units);
        }
    }

    [Fact]
    public async Task UnifiedLookup_FindsSerialAndCan_WithRecallFlag()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            db.MstParts.Add(new MstPart { PartCode = "SV-VG111", PartName = "Vòi chậu VG111", PartOrigin = "Hưng Yên", BrandCode = "VIGLACERA" });
            db.InvBalanceSerials.Add(new InvInventoryBalanceSerial
            {
                InvCode = "HUNGYEN", PartCode = "SV-VG111", PMType = "SV", DLCode = "HUNGYEN",
                SerialNo = "http://pms.viglacera.vn/pi?qr=VGC20269999",
                SerialNo_Actual = "http://pms.viglacera.vn/pi?qr=VGC20269999",
                CanNo = "THU-TEST-99", FlagBox = "1", FlagCan = "1", FlagSales = "0",
                ProductionDate = "2026-04-01"
            });
            await db.SaveChangesAsync();

            var serId = (await db.InvBalanceSerials.FirstAsync()).Id;
            var (okRecall, _, recalled) = await svc.SetSerialRecallAsync(serId, true, "Kiểm tra van KCS", "kcs01");
            Assert.True(okRecall);
            Assert.Equal("1", recalled!.FlagRecall);
            Assert.Equal("S", recalled.BlockStatus);

            var byShort = await svc.PublicUnifiedLookupAsync("VGC20269999");
            Assert.NotNull(byShort);
            Assert.Equal("Serial", byShort!.SourceType);
            Assert.Equal("1", byShort.FlagRecall);
            Assert.Equal("Kiểm tra van KCS", byShort.RecallReason);

            var byCan = await svc.PublicUnifiedLookupAsync("THU-TEST-99");
            Assert.NotNull(byCan);
            Assert.Equal("Can", byCan!.SourceType);
            Assert.True(byCan.Events.Count >= 2);
        }
    }

    [Fact]
    public async Task UnitRecall_ToggleAndPublicSamples_ExcludeDemo()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await NewUnit(svc);
            var (ok, _, unit) = await svc.SetUnitRecallAsync(id, true, "Thu hồi kiểm tra lô", "admin");
            Assert.True(ok);
            Assert.Equal("1", unit!.FlagRecall);

            var lookup = await svc.PublicUnifiedLookupAsync(unit.Code);
            Assert.NotNull(lookup);
            Assert.Equal("1", lookup!.FlagRecall);
            Assert.Equal("Thu hồi kiểm tra lô", lookup.RecallReason);

            var samples = await svc.GetPublicSamplesAsync();
            Assert.NotEmpty(samples);
            Assert.DoesNotContain(samples, s => s.Code.Contains("DEMO", StringComparison.OrdinalIgnoreCase));
        }
    }
}
