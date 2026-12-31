using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

public class BalanceWorkspaceReadTests
{
    private static readonly Guid A = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid B = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Missing = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private static async Task<DbContextOptions<AppDbContext>> SeedAsync(SqliteConnection conn, string scenario)
    {
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        AppDbContext New(Guid id) => new(opt, new TenantContext { OrgId = id });
        await using (var db = New(A))
        {
            await db.Database.EnsureCreatedAsync();
            db.Orgs.AddRange(new Org { Id = A, Name = "FX-A", ApiKey = "FX-KEY-A" }, new Org { Id = B, Name = "FX-B", ApiKey = "FX-KEY-B" });
            if (scenario != "missing-part")
                db.MstParts.Add(new MstPart { PartCode = "FX-P", PartName = "FX Product A", PartType = "PRODUCT", UPIn = 987654, UPOut = 123456, ImagePath = "https://fx.invalid/not-exposed" });
            if (scenario != "missing-inv")
                db.MstInventories.Add(new MstInventory { InvCode = "FX-I", InvName = "FX Warehouse A", InvContactName = "FX CONTACT", InvContactEmail = "fx@example.invalid", InvContactPhone = "FX PHONE" });
            if (scenario == "part-collision") db.MstParts.Add(new MstPart { PartCode = "fx-p", PartName = "AMBIGUOUS" });
            if (scenario == "inv-collision") db.MstInventories.Add(new MstInventory { InvCode = "fx-i", InvName = "AMBIGUOUS" });
            db.InvBalances.Add(new InvInventoryBalance { InvCode = "FX-I", PartCode = "FX-P", QtyTotalOK = 0, QtyAvailOK = 0, QtyPlanTotal = 17.25 });
            if (scenario == "pair-collision") db.InvBalances.Add(new InvInventoryBalance { InvCode = "fx-i", PartCode = "fx-p", QtyTotalOK = 99, QtyAvailOK = 99, QtyPlanTotal = 99 });
            await db.SaveChangesAsync();
        }
        await using (var db = New(B))
        {
            db.MstParts.Add(new MstPart { PartCode = "FX-P", PartName = "FOREIGN PART", PartType = "FOREIGN" });
            db.MstInventories.Add(new MstInventory { InvCode = "FX-I", InvName = "FOREIGN INVENTORY" });
            db.InvBalances.Add(new InvInventoryBalance { InvCode = "FX-I", PartCode = "FX-P", QtyTotalOK = 9999, QtyAvailOK = 9999, QtyPlanTotal = 9999 });
            await db.SaveChangesAsync();
        }
        using var cmd = conn.CreateCommand(); cmd.CommandText = "PRAGMA query_only=ON"; await cmd.ExecuteNonQueryAsync();
        return opt;
    }

    private static async Task<long> TotalChanges(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand(); cmd.CommandText = "SELECT total_changes()";
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("part-collision")]
    [InlineData("inv-collision")]
    [InlineData("pair-collision")]
    [InlineData("missing-part")]
    [InlineData("missing-inv")]
    [InlineData("empty")]
    [InlineData("wildcard")]
    [InlineData("scope-mismatch")]
    [InlineData("empty-org")]
    [InlineData("unregistered-org")]
    public async Task StoredStockAndMetadataExactOrHeld(string scenario)
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = await SeedAsync(conn, scenario);
        var before = await TotalChanges(conn);
        var captured = scenario == "unregistered-org" ? Missing : A;
        var scope = scenario == "scope-mismatch" ? B : scenario == "empty-org" ? Guid.Empty : captured;
        await using var db = new AppDbContext(options, new TenantContext { OrgId = captured });
        var part = scenario == "empty" ? "FX-MISSING" : scenario == "wildcard" ? "FX-%" : " fx-p ";
        var report = await BalanceWorkspaceRead.ReportAsync(db, scope, part, " fx-i ");
        var parts = await BalanceWorkspaceRead.PartsAsync(db, scope);
        var inventories = await BalanceWorkspaceRead.InventoriesAsync(db, scope);
        if (scenario is "scope-mismatch" or "empty-org" or "unregistered-org")
        {
            Assert.Null(report); Assert.Null(parts); Assert.Null(inventories);
        }
        else if (scenario is "part-collision" or "inv-collision" or "pair-collision" or "missing-part" or "missing-inv")
        {
            Assert.Null(report);
            if (scenario == "part-collision") Assert.Null(parts);
            if (scenario == "inv-collision") Assert.Null(inventories);
        }
        else
        {
            Assert.NotNull(report);
            Assert.Equal("fx-i", report!.RequestedInvCode);
            Assert.Equal(part.Trim(), report.RequestedPartCode);
            Assert.NotNull(parts); Assert.NotNull(inventories);
            Assert.Equal("FX Product A", Assert.Single(parts!.Items).PartName);
            Assert.Equal("FX Warehouse A", Assert.Single(inventories!.Items).InvName);
            if (scenario != "ok") { Assert.Empty(report.Items); Assert.Equal(0, report.Count); Assert.Equal(0d, report.TotalQtyPlanTotal); }
            else
            {
                var row = Assert.Single(report.Items);
                Assert.Equal(1, report.Count); Assert.Equal("FX-I", row.InvCode); Assert.Equal("FX-P", row.PartCode);
                Assert.Equal("FX Warehouse A", row.InvName); Assert.Equal("FX Product A", row.PartName);
                Assert.Equal(0d, row.QtyTotalOK); Assert.Equal(0d, row.QtyAvailOK); Assert.Equal(17.25d, row.QtyPlanTotal);
                Assert.Equal(17.25d, report.TotalQtyPlanTotal);
                var serialized = JsonSerializer.Serialize(new { report, parts, inventories }, Json);
                Assert.DoesNotContain("FOREIGN", serialized);
                Assert.DoesNotContain("987654", serialized); Assert.DoesNotContain("123456", serialized);
                Assert.DoesNotContain("fx@example.invalid", serialized); Assert.DoesNotContain("FX CONTACT", serialized);
                Assert.DoesNotContain("FX PHONE", serialized); Assert.DoesNotContain("not-exposed", serialized);
                Assert.DoesNotContain("orgId", serialized); Assert.DoesNotContain("apiKey", serialized);
            }
        }
        Assert.Equal(before, await TotalChanges(conn));
    }

    [Fact]
    public async Task ExistingControllerOptInIsMetadataOnlyNoStoreAndNoLegacyServiceCall()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = await SeedAsync(conn, "ok");
        var before = await TotalChanges(conn);
        var tenant = new TenantContext { OrgId = A };
        await using var db = new AppDbContext(options, tenant);
        var ctl = new ApiV1Controller(null!, null!, null!, null!, db, null!, tenant)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var report = Assert.IsType<OkObjectResult>(await ctl.RptInvBalanceSerial("FX-P", "FX-I", BalanceWorkspaceRead.Projection));
        Assert.IsType<BalanceWorkspaceRead.Report>(report.Value);
        var picker = Assert.IsType<OkObjectResult>(await ctl.ListMstParts(null,null,null,null,null,null,1,200,BalanceWorkspaceRead.Projection));
        Assert.IsType<BalanceWorkspaceRead.Picker<BalanceWorkspaceRead.PartOption>>(picker.Value);
        var inv = Assert.IsType<OkObjectResult>(await ctl.GetMstInventories(BalanceWorkspaceRead.Projection));
        Assert.IsType<BalanceWorkspaceRead.Picker<BalanceWorkspaceRead.InventoryOption>>(inv.Value);
        Assert.IsType<BadRequestObjectResult>(await ctl.ListMstParts(null,null,null,null,null,null,2,200,BalanceWorkspaceRead.Projection));
        Assert.Equal("no-store", ctl.Response.Headers.CacheControl.ToString());
        Assert.Equal(before, await TotalChanges(conn));
    }
}
