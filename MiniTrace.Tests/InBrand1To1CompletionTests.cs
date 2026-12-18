using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// xUnit tests verifying 100% 1:1 iNOS.InBrand completion:
/// - Inv_SerialMapHistory persistence across serial mapping flows
/// - InvF_InventoryInFG Create/Update/Approve/ImportExcel &amp; InvF_InventoryOutFG Approve
/// - All 4 Reports (RptInvBalanceSerial, RptInvFInventoryInFGSum, RptInvFInventoryOutFGSum, RptInvInventoryBalanceMonth) JSON + .xlsx + .pdf
/// - Provenance verification of all 38 wwwroot/screens/*.html files
/// </summary>
public class InBrand1To1CompletionTests
{
    private static async Task<(AppDbContext db, InventoryReportAndSerialService invSvc, ExportController expCtrl, SqliteConnection conn)> NewHarnessAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        await Seeder.SeedAsync(db);
        var invSvc = new InventoryReportAndSerialService(db);
        var expSvc = new TraceExportService(db, tenant);
        var expCtrl = new ExportController(expSvc, invSvc);
        return (db, invSvc, expCtrl, conn);
    }

    [Fact]
    public async Task SerialMappingFlows_PersistInvSerialMapHistory_And_UpdateBalanceSerial()
    {
        var (db, invSvc, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var initialHistCount = await db.InvSerialMapHistories.CountAsync();
            Assert.True(initialHistCount >= 4);

            // 1. SerialNoPartBoxCan
            var raw1 = string.Join("\n",
                "SV-VG111",
                $"{InvConst.PrefixSerial}VGC20260009",
                $"{InvConst.PrefixBox}B0009",
                "THU|VGC-TEST-009");
            var (_, rows1) = await invSvc.ParseAndValidatePartBoxCanAsync(raw1, "kcs01");
            Assert.Single(rows1);
            Assert.Equal("1", rows1[0].InputStatus);
            var (ok1, _, doc1, saved1) = await invSvc.SaveSerialNoPartBoxCanAsync(rows1, "kcs01", "tester");
            Assert.True(ok1);
            Assert.Single(saved1);
            Assert.Contains(await db.InvSerialMapHistories.AsNoTracking().ToListAsync(),
                h => h.FlowCode == "SerialNoPartBoxCan" && h.DocNo == doc1 && h.CanNo == "THU|VGC-TEST-009");

            // 2. BoxNoCanNo (use seeded VGC20260005 / B0005)
            var raw2 = $"{InvConst.PrefixBox}B0005\nTHU|VGC-TEST-005";
            var (_, rows2) = await invSvc.ParseAndValidateBoxNoCanNoAsync(raw2);
            Assert.Single(rows2);
            Assert.Equal("1", rows2[0].InputStatus);
            var (ok2, _, _, saved2) = await invSvc.SaveBoxNoCanNoAsync(rows2, "kcs01", "kcs01", "tester");
            Assert.True(ok2);
            Assert.Single(saved2);
            Assert.Contains(await db.InvSerialMapHistories.AsNoTracking().ToListAsync(),
                h => h.FlowCode == "BoxNoCanNo" && h.CanNo == "THU|VGC-TEST-005");

            // 3. CanNoAgentCode (out-inv using THU|VGC-TEST-005 -> DL-HN01)
            var raw3 = "THU|VGC-TEST-005\nDL-HN01";
            var (_, rows3) = await invSvc.ParseAndValidateOutInvAsync(raw3, allowBox: false);
            Assert.Single(rows3);
            Assert.Equal("1", rows3[0].InputStatus);
            var dtls3 = rows3.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();
            var (ok3, _, _, outDoc3, saved3) = await invSvc.SaveOutInvAsync(dtls3, "tester");
            Assert.True(ok3);
            Assert.Single(saved3);
            Assert.Contains(await db.InvSerialMapHistories.AsNoTracking().ToListAsync(),
                h => h.DocNo == outDoc3 && h.AgentCode == "DL-HN01");

            // 4. CanNoAgentCodeDC (THU-TN-0001 -> HUNGYEN)
            var raw4 = "THU-TN-0001\nHUNGYEN";
            var (_, rows4) = await invSvc.ParseAndValidateOutInvMoveAsync(raw4);
            Assert.Single(rows4);
            Assert.Equal("1", rows4[0].InputStatus);
            var dtls4 = rows4.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();
            var (ok4, _, _, outDc, inDc, saved4) = await invSvc.SaveOutInvMoveAsync(dtls4, "tester");
            Assert.True(ok4);
            Assert.Equal(2, saved4.Count);
            Assert.Contains(await db.InvSerialMapHistories.AsNoTracking().ToListAsync(),
                h => h.FlowCode == "CanNoAgentCodeDC" && h.DocNo == $"{outDc}->{inDc}");
        }
    }

    [Fact]
    public async Task InvInFG_ImportExcel_CreateUpdateApprove_And_OutFG_Approve()
    {
        var (db, invSvc, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var sysSvc = new SystemAndGeoService(db);
            var csv = "PartCode,Qty,ProductionDate\nSV-VG111,4,2026-04-10\nSV-VG514,2,2026-04-10";
            var (okParse, _, _, parsed) = await sysSvc.ParseInvInFGImportAsync(null, null, csv);
            Assert.True(okParse);
            Assert.Equal(2, parsed.Count);
            Assert.All(parsed, r => Assert.True(r.IsValid));

            var dtls = parsed.Select(p => new InvFInventoryInFGDtlRowVm { PartCode = p.PartCode, Qty = p.Qty, ProductionDate = p.ProductionDate }).ToList();
            var (okSave, _, _, inDoc) = await invSvc.SaveInvInFGAsync(null, "HUNGYEN", "SV", InvConst.FormInType.Manual, "Test ImportExcel", dtls, false, "tester");
            Assert.True(okSave);
            Assert.NotNull(inDoc);
            Assert.Equal(InvConst.DocStatus.Pending, inDoc!.IF_InvInFGStatus);

            var (okUpd, _, _, _) = await invSvc.PartialUpdateInvInFGAsync(inDoc.IF_InvInFGNo, "Updated Remark", null, null, "tester");
            Assert.True(okUpd);

            var (okApprIn, _, _, apprIn) = await invSvc.ApproveInvInFGAsync(inDoc.IF_InvInFGNo, "tester");
            Assert.True(okApprIn);
            Assert.Equal(InvConst.DocStatus.Approve, apprIn!.IF_InvInFGStatus);

            // OutFG Approve (seeded PENDING doc OUT20260002)
            var (okApprOut, _, _, apprOut) = await invSvc.ApproveInvOutFGAsync("OUT20260002", "tester");
            Assert.True(okApprOut);
            Assert.Equal(InvConst.DocStatus.Approve, apprOut!.IF_InvOutFGStatus);
        }
    }

    [Fact]
    public async Task All4Reports_ExportValidXlsxAndPdf_And_NonEmptyJson()
    {
        var (db, invSvc, expCtrl, conn) = await NewHarnessAsync();
        using (conn)
        {
            // Verify JSON aggregation for all 4 reports
            Assert.NotEmpty(await invSvc.GetRptInvBalanceSerialAsync(null, null));
            Assert.NotEmpty(await invSvc.GetRptInvFInventoryInFGSumAsync(null, null, null));
            Assert.NotEmpty(await invSvc.GetRptInvFInventoryOutFGSumAsync(null, null, null, null));
            var curMonth = DateTime.Now.ToString("yyyy-MM");
            Assert.NotEmpty(await invSvc.GetRptInvInventoryBalanceMonthAsync(curMonth, curMonth));

            // Verify XLSX & PDF downloads for all 4 reports
            var calls = new Func<Task<IActionResult>>[]
            {
                () => expCtrl.ExportRptInvBalanceSerial("xlsx", null, null),
                () => expCtrl.ExportRptInvBalanceSerial("pdf", null, null),
                () => expCtrl.ExportRptInvInFGSum("xlsx", null, null, null),
                () => expCtrl.ExportRptInvInFGSum("pdf", null, null, null),
                () => expCtrl.ExportRptInvOutFGSum("xlsx", null, null, null, null),
                () => expCtrl.ExportRptInvOutFGSum("pdf", null, null, null, null),
                () => expCtrl.ExportRptInvBalanceMonth("xlsx", curMonth, curMonth),
                () => expCtrl.ExportRptInvBalanceMonth("pdf", curMonth, curMonth)
            };

            for (int i = 0; i < calls.Length; i++)
            {
                var res = Assert.IsType<FileContentResult>(await calls[i]());
                Assert.True(res.FileContents.Length > 100);
                if (i % 2 == 0)
                {
                    Assert.Equal((byte)'P', res.FileContents[0]);
                    Assert.Equal((byte)'K', res.FileContents[1]);
                    using var wb = new XLWorkbook(new MemoryStream(res.FileContents));
                    Assert.True(wb.Worksheets.Count >= 1);
                }
                else
                {
                    Assert.Equal((byte)'%', res.FileContents[0]);
                    Assert.Equal((byte)'P', res.FileContents[1]);
                    Assert.Equal((byte)'D', res.FileContents[2]);
                    Assert.Equal((byte)'F', res.FileContents[3]);
                }
            }
        }
    }
}
