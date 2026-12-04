using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// Unit Tests phủ toàn bộ nghiệp vụ, guard mã lỗi nguồn, công thức &amp; side-effect cho cả Wave 1 (sau vá audit) &amp; Wave 2.
/// </summary>
public class InventoryWaveTests
{
    private static async Task<(AppDbContext db, IInventoryReportAndSerialService svc, SqliteConnection conn)> NewSeededAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, new InventoryReportAndSerialService(db), conn);
    }

    // =========================================================================
    // WAVE 1 AUDIT FIXES — FORMULA, INNER JOIN, EXACT MATCH, PRIORITY, GUARDS
    // =========================================================================

    [Fact]
    public async Task RptInvInventoryBalanceMonth_UsesTransactionLedger_NoDoubleCount_NoFallbackBegin()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            var curMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM");
            var rows = await svc.GetRptInvInventoryBalanceMonthAsync(curMonth, curMonth);

            // SV-VG111: tháng trước QtyInvEnd=120, tx trong kỳ In=40, Out=25 => End=135 (KHÔNG cộng chồng closedIn + liveIn)
            var vg111 = Assert.Single(rows, r => r.InvCode == "HUNGYEN" && r.PartCode == "SV-VG111");
            Assert.Equal(120, vg111.TotalQtyInvBegin);
            Assert.Equal(40, vg111.TotalQtyIn);
            Assert.Equal(25, vg111.TotalQtyOut);
            Assert.Equal(135, vg111.TotalQtyInvEnd);

            // SU-C108: KHÔNG có dòng tháng trước trong Inv_InventoryBalanceMonthDtl => Begin PHẢI là 0 (không fallback 45)
            var su = Assert.Single(rows, r => r.InvCode == "HUNGYEN" && r.PartCode == "SU-C108");
            Assert.Equal(0, su.TotalQtyInvBegin);
            Assert.Equal(15, su.TotalQtyIn);
            Assert.Equal(10, su.TotalQtyOut);
            Assert.Equal(5, su.TotalQtyInvEnd);
        }
    }

    [Fact]
    public async Task RptInvFInventoryInAndOut_InnerJoinAndExactMatch_NoWildcardLeak()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            // Phiếu nhập cho mã SP không có trong Mst_Part => INNER JOIN phải loại bỏ
            db.InvInFGs.Add(new InvFInventoryInFG { IF_InvInFGNo = "IN_ORPHAN", InvCode = "HUNGYEN", DLCode = "HUNGYEN", PMType = "SV", CreateDTimeSv = nowStr, IF_InvInFGStatus = InvConst.DocStatus.Approve });
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl { IF_InvInFGNo = "IN_ORPHAN", PartCode = "ORPHAN-999", Qty = 99, IF_InvInFGStatusDtl = InvConst.DocStatus.Approve });
            await db.SaveChangesAsync();

            var inAll = await svc.GetRptInvFInventoryInFGSumAsync("", "2020-01-01", "2099-12-31");
            Assert.DoesNotContain(inAll, r => r.PartCode == "ORPHAN-999");

            // Ký tự wildcard SQL '_' hoặc '%' KHÔNG được khớp SV-VG111
            var inWildcard = await svc.GetRptInvFInventoryInFGSumAsync("SV_VG%", "2020-01-01", "2099-12-31");
            Assert.Empty(inWildcard);

            var outWildcard = await svc.GetRptInvFInventoryOutFGSumAsync("SV_VG%", "DL%", "2020-01-01", "2099-12-31");
            Assert.Empty(outWildcard);
        }
    }

    [Fact]
    public async Task SerialNoPartBoxCan_ErrorPriority_AndDuplicatePart_AndFormInTypeAuto()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Kiểm tra thứ tự ưu tiên DB canonical: THUDACO > BOXDACO > SERIDACO > SERIKHONGCO > SPKHONGCO
            // Cả CanNo (THU-2026-0001) lẫn PartCode (INVALID-PART) đều sai -> phải trả THUDACO trước
            var rawThuPriority = string.Join("\n",
                "INVALID-PART",
                "http://pms.viglacera.vn/pi?qr=NOTINSECRET",
                "http://pms.viglacera.vn/BOX?QR=B0001",
                "THU-2026-0001");
            var (_, rows1) = await svc.ParseAndValidatePartBoxCanAsync(rawThuPriority, "kcs01");
            Assert.Single(rows1);
            Assert.Equal(InvConst.ErrMapCode.ThuDaCo, rows1[0].ErrMapCode);

            // Kiểm tra trùng PartCode trong lô quét => TRUNGMA
            var rawDupPart = string.Join("\n",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260009",
                "http://pms.viglacera.vn/BOX?QR=B9001",
                "THU-9001",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260010",
                "http://pms.viglacera.vn/BOX?QR=B9002",
                "THU-9002");
            var (_, rows2) = await svc.ParseAndValidatePartBoxCanAsync(rawDupPart, "kcs01");
            Assert.Equal(2, rows2.Count);
            Assert.Equal("1", rows2[0].InputStatus);
            Assert.Equal(InvConst.ErrMapCode.TrungMa, rows2[1].ErrMapCode);

            // Lưu thành công dòng 1 -> FormInType của InvF_InventoryInFG phải là AUTO + ghi Inv_InventoryTransaction
            var (ok, _, inDocNo, saved) = await svc.SaveSerialNoPartBoxCanAsync([rows2[0]], "kcs01", "tester");
            Assert.True(ok);
            Assert.Single(saved);
            var hdr = await db.InvInFGs.FirstAsync(x => x.IF_InvInFGNo == inDocNo);
            Assert.Equal(InvConst.FormInType.Auto, hdr.FormInType);
            Assert.True(await db.InvTransactions.AnyAsync(t => t.RefCode00 == inDocNo && t.QtyPlanChTotal == 1));
        }
    }

    [Fact]
    public async Task CanBoxReplace_OrderGuard_SeriDaBanGuard_AndAllOrNothingSave()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Sai thứ tự: quét Thùng cũ -> Thùng mới -> Hộp (IsCanCur == true) => QUETSAITHUTU
            var wrongOrder = string.Join("\n",
                "THU-2026-0002",
                "THU-2026-0099",
                "http://pms.viglacera.vn/BOX?QR=B0003",
                "http://pms.viglacera.vn/BOX?QR=B0099");
            var vmWrong = await svc.ParseAndValidateCanBoxReplaceAsync(wrongOrder, isSenVoi: true);
            Assert.True(vmWrong.IsDataError);
            Assert.Contains(vmWrong.LstInvInventoryBoxCurrents, x => x.ErrMapCode == InvConst.ErrMapCode.QuetSaiThuTu);

            // Hộp B0001 đã xuất bán (FlagSales=1) -> phải báo SERIDABAN
            var soldBoxScan = string.Join("\n",
                "THU-2026-0001",
                "http://pms.viglacera.vn/BOX?QR=B0001",
                "http://pms.viglacera.vn/BOX?QR=B9991",
                "THU-2026-9991");
            var vmSold = await svc.ParseAndValidateCanBoxReplaceAsync(soldBoxScan, isSenVoi: true);
            Assert.True(vmSold.IsDataError);
            Assert.Contains(vmSold.LstInvInventoryBoxCurrents, x => x.ErrMapCode == InvConst.ErrMapCode.SeriDaBan);

            // All-or-nothing: Save với vm có IsDataError=true hoặc dòng InputStatus="0" phải bị từ chối hoàn toàn
            var (okErr, msgErr, _) = await svc.SaveCanBoxReplaceAsync(vmSold, "tester");
            Assert.False(okErr);
            Assert.Contains("InvalidInputStatus", msgErr);

            // Thứ tự chuẩn: CanCurr -> BoxCurr (unsold B0003) -> BoxReplace -> CanReplace => thành công
            var validOrder = string.Join("\n",
                "THU-2026-0002",
                "http://pms.viglacera.vn/BOX?QR=B0003",
                "http://pms.viglacera.vn/BOX?QR=B0099",
                "THU-2026-0099");
            var vmOk = await svc.ParseAndValidateCanBoxReplaceAsync(validOrder, isSenVoi: true);
            Assert.False(vmOk.IsDataError);
            var (okSave, _, logs) = await svc.SaveCanBoxReplaceAsync(vmOk, "tester");
            Assert.True(okSave);
            Assert.Equal(2, logs.Count);
        }
    }

    // =========================================================================
    // WAVE 2 — 5 MÀN HÌNH MỚI: BoxNoCanNo, CanNoAgentCode, SV, DC, RptInvBalanceSerial
    // =========================================================================

    [Fact]
    public async Task BoxNoCanNo_ParseGuards_AndSaveRoundTrip()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Negative: CanNo đã tồn tại (THUDACO), BoxNo không có (BOXKHONGCO), Hộp đã bán (SERIDABAN), Mã thùng sai định dạng (THULOI)
            var badScan = string.Join("\n",
                "http://pms.viglacera.vn/BOX?QR=B0005", "THU-2026-0001",
                "http://pms.viglacera.vn/BOX?QR=B9999", "THU-NEW-01",
                "http://pms.viglacera.vn/BOX?QR=B0001", "THU-NEW-02",
                "http://pms.viglacera.vn/BOX?QR=B0006", "INVALIDCAN");
            var (_, badRows) = await svc.ParseAndValidateBoxNoCanNoAsync(badScan);
            Assert.Equal(InvConst.ErrMapCode.ThuDaCo, badRows[0].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.BoxKhongCo, badRows[1].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriDaBan, badRows[2].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.ThuLoi, badRows[3].ErrMapCode);

            // Positive: B0005 + B0006 -> THU-2026-0050
            var okScan = string.Join("\n",
                "http://pms.viglacera.vn/BOX?QR=B0005",
                "http://pms.viglacera.vn/BOX?QR=B0006",
                "THU-2026-0050");
            var (_, okRows) = await svc.ParseAndValidateBoxNoCanNoAsync(okScan);
            Assert.Equal(2, okRows.Count);
            Assert.All(okRows, r => Assert.Equal("1", r.InputStatus));

            // Guard Save thiếu UserCan / UserKCS
            var (okNoUser, _, errNoUser, _) = await svc.SaveBoxNoCanNoAsync(okRows, "", "kcs01", "tester");
            Assert.False(okNoUser);
            Assert.Equal("Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserCan", errNoUser);

            // Save hợp lệ
            var (okSave, _, _, updated) = await svc.SaveBoxNoCanNoAsync(okRows, "kcs01", "kcs02", "tester");
            Assert.True(okSave);
            Assert.Equal(2, updated.Count);
            Assert.All(updated, s => { Assert.Equal("THU-2026-0050", s.CanNo); Assert.Equal("1", s.FlagCan); Assert.Equal("kcs01", s.UserCan); Assert.Equal("kcs02", s.UserKCS); });
        }
    }

    [Fact]
    public async Task CanNoAgentCode_AndSV_OutInv_WithCanDlcException_AndBalanceDecrement()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Sứ negative: THUKHONGCO, DLKHONGCO, SERIDABAN (THU-2026-0001 đã bán)
            var badScan = string.Join("\n", "THU-NOEXIST", "DL-HN01", "THU-2026-0002", "DL-NOEXIST", "THU-2026-0001", "DL-HCM02");
            var (_, badRows) = await svc.ParseAndValidateOutInvAsync(badScan, allowBox: false);
            Assert.Equal(InvConst.ErrMapCode.ThuKhongCo, badRows[0].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.DlKhongCo, badRows[1].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriDaBan, badRows[2].ErrMapCode);

            // Sen vòi positive: xuất kết hợp Thùng (THU-2026-0003) + Hộp lẻ (B0005) cho DL-HCM02
            var beforeBalVg111 = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SV-VG111")).QtyPlanTotal;
            var svScan = string.Join("\n", "THU-2026-0003", "http://pms.viglacera.vn/BOX?QR=B0005", "DL-HCM02");
            var (_, svRows) = await svc.ParseAndValidateOutInvAsync(svScan, allowBox: true);
            Assert.Equal(2, svRows.Count);
            Assert.All(svRows, r => { Assert.Equal("1", r.InputStatus); Assert.Single(r.LstInvInvBalSerialOutInvDtls); });

            var details = svRows.SelectMany(r => r.LstInvInvBalSerialOutInvDtls).ToList();
            var (okOut, _, _, outDocNo, updated) = await svc.SaveOutInvAsync(details, "tester");
            Assert.True(okOut);
            Assert.Equal(2, updated.Count);
            Assert.True(await db.InvOutFGs.AnyAsync(o => o.IF_InvOutFGNo == outDocNo && o.IF_InvOutFGStatus == InvConst.DocStatus.Approve));

            // Tồn kho Inv_InventoryBalance giảm đúng 1 cho SV-VG111
            var afterBalVg111 = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SV-VG111")).QtyPlanTotal;
            Assert.Equal(beforeBalVg111 - 1, afterBalVg111);

            // Kiểm tra ngoại lệ Inv_InventoryCanDlc cho phép parse thùng THU-2026-0001 dù đã có serial FlagSales=1
            db.InvCanDlcs.Add(new InvInventoryCanDlc { CanNo = "THU-2026-0001", LogLUBy = "tester" });
            await db.SaveChangesAsync();
            var (_, dlcRows) = await svc.ParseAndValidateOutInvAsync("THU-2026-0001\nDL-HN01", allowBox: false);
            Assert.Single(dlcRows);
            Assert.Equal("1", dlcRows[0].InputStatus);
        }
    }

    [Fact]
    public async Task CanNoAgentCodeDC_TwoPhaseMove_GuardsAndSideEffects()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Negative 1: Kho đích khác HUNGYEN => KHODCKHONGHOPLE
            var (_, badDest) = await svc.ParseAndValidateOutInvMoveAsync("THU-TN-0001\nTIENSON");
            Assert.Single(badDest);
            Assert.Equal(InvConst.ErrMapCode.InvalidKhoDC, badDest[0].ErrMapCode);

            // Negative 2: Serial đang ở sẵn kho HUNGYEN (THU-2026-0002) -> Save bị chặn bởi InvInventoryBalanceSerial_OutInvMove_InvalidSerialNo
            var (_, alreadyAtDest) = await svc.ParseAndValidateOutInvMoveAsync("THU-2026-0002\nHUNGYEN");
            var (okSame, _, errSame, _, _, _) = await svc.SaveOutInvMoveAsync(alreadyAtDest[0].LstInvInvBalSerialOutInvDtls, "tester");
            Assert.False(okSame);
            Assert.Equal("InvInventoryBalanceSerial_OutInvMove_InvalidSerialNo", errSame);

            // Positive: Chuyển THU-TN-0001 (2 tem SU-C108) từ THUYNGUYEN -> HUNGYEN
            var (_, okRows) = await svc.ParseAndValidateOutInvMoveAsync("THU-TN-0001\nHUNGYEN");
            Assert.Single(okRows);
            Assert.Equal("1", okRows[0].InputStatus);
            Assert.Equal(2, okRows[0].LstInvInvBalSerialOutInvDtls.Count);

            var srcBefore = (await db.InvBalances.FirstAsync(x => x.InvCode == "THUYNGUYEN" && x.PartCode == "SU-C108")).QtyPlanTotal;
            var dstBefore = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108")).QtyPlanTotal;

            var (okMove, _, _, outNo, inNo, moved) = await svc.SaveOutInvMoveAsync(okRows[0].LstInvInvBalSerialOutInvDtls, "tester");
            Assert.True(okMove);
            Assert.Equal(2, moved.Count);
            Assert.All(moved, s => { Assert.Equal("HUNGYEN", s.InvCode); Assert.Equal("THUYNGUYEN", s.OriginalInvCode); Assert.Equal("0", s.FlagSales); });
            Assert.True(await db.InvOutFGs.AnyAsync(o => o.IF_InvOutFGNo == outNo && o.InvCode == "THUYNGUYEN"));
            Assert.True(await db.InvInFGs.AnyAsync(i => i.IF_InvInFGNo == inNo && i.InvCode == "HUNGYEN"));

            // Tồn kho RptInvBalanceSerial cập nhật đúng cả 2 kho
            var rptAfter = await svc.GetRptInvBalanceSerialAsync("SU-C108");
            Assert.Equal(srcBefore - 2, rptAfter.Single(x => x.InvCode == "THUYNGUYEN").QtyPlanTotal);
            Assert.Equal(dstBefore + 2, rptAfter.Single(x => x.InvCode == "HUNGYEN").QtyPlanTotal);
        }
    }

    // =========================================================================
    // WAVE 3 — 6 MÀN HÌNH MỚI + 3 GHI CHÚ AUDITOR WAVE 2
    // =========================================================================

    [Fact]
    public async Task InvFInventoryOutFG_Approve_GuardsAndBalanceSideEffect()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Negative: trống mã, không tồn tại, đã APPROVE
            var (okEmpty, _, errEmpty, _) = await svc.ApproveInvOutFGAsync("", "tester");
            Assert.False(okEmpty);
            Assert.Equal("InvF_InventoryOutFG_Approve_EmptyNo", errEmpty);

            var (ok404, _, err404, _) = await svc.ApproveInvOutFGAsync("OUT_NO_EXIST", "tester");
            Assert.False(ok404);
            Assert.Equal("InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound", err404);

            var (okAlready, _, errAlready, _) = await svc.ApproveInvOutFGAsync("OUT20260001", "tester");
            Assert.False(okAlready);
            Assert.Equal("InvF_InventoryOutFG_CheckDB_StatusNotMatched", errAlready);

            // Negative: tồn kho không đủ -> InvFInventoryOut_CheckQtyNoSerial_InvalidQty
            db.InvOutFGs.Add(new InvFInventoryOutFG
            {
                IF_InvOutFGNo = "OUT_OVER_QTY", FormOutType = InvConst.FormOutType.KhongMaVach,
                InvOutType = "FG", InvCode = "HUNGYEN", DLCode = "HUNGYEN", PMType = "SU",
                CreateDTimeSv = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), CreateBySv = "tester",
                IF_InvOutFGStatus = InvConst.DocStatus.Pending
            });
            db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl { IF_InvOutFGNo = "OUT_OVER_QTY", PartCode = "SU-C108", Qty = 9999, IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending });
            await db.SaveChangesAsync();

            var (okOver, _, errOver, _) = await svc.ApproveInvOutFGAsync("OUT_OVER_QTY", "tester");
            Assert.False(okOver);
            Assert.Equal("InvFInventoryOut_CheckQtyNoSerial_InvalidQty", errOver);

            // Positive: duyệt phiếu PENDING mẫu OUT20260002 (SU-C108 qty 3)
            var balBefore = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108")).QtyAvailOK;
            var (okAppr, _, _, apprDoc) = await svc.ApproveInvOutFGAsync("OUT20260002", "approver1");
            Assert.True(okAppr);
            Assert.NotNull(apprDoc);
            Assert.Equal(InvConst.DocStatus.Approve, apprDoc!.IF_InvOutFGStatus);
            Assert.Equal("approver1", apprDoc.ApprBy);
            Assert.False(string.IsNullOrWhiteSpace(apprDoc.ApprDTime));

            var balAfter = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108")).QtyAvailOK;
            Assert.Equal(balBefore - 3, balAfter);
            Assert.True(await db.InvTransactions.AnyAsync(t => t.RefCode00 == "OUT20260002" && t.QtyChTotalOK == -3));
        }
    }

    [Fact]
    public async Task InvFInventoryInFG_CreateUpdateApprove_NoColumnWipe_AndGuards()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Negative: không có chi tiết
            var (okNoDtl, _, errNoDtl, _) = await svc.SaveInvInFGAsync("IN_BAD1", "HUNGYEN", "SU", null, "Test", [], isUpdate: false, "creator");
            Assert.False(okNoDtl);
            Assert.Equal("InvF_InventoryInFG_Save_InvalidInputInvFInventoryInFGDtlTbl", errNoDtl);

            // Negative: lẫn PMType (SU + SV)
            var (okMixedPm, _, errMixedPm, _) = await svc.SaveInvInFGAsync("IN_BAD2", "HUNGYEN", null, null, "Test",
                [
                    new InvFInventoryInFGDtlRowVm { PartCode = "SU-C108", Qty = 2, ProductionDate = "2026-12-01" },
                    new InvFInventoryInFGDtlRowVm { PartCode = "SV-VG111", Qty = 1, ProductionDate = "2026-12-01" }
                ], isUpdate: false, "creator");
            Assert.False(okMixedPm);
            Assert.Equal("InvF_InventoryInFG_Save_InventoryInFGInputTbl_InvalidPMType", errMixedPm);

            // Positive Create PENDING
            var (okCr, _, _, created) = await svc.SaveInvInFGAsync("IN_W3_001", "HUNGYEN", null, null, "Ghi chú gốc",
                [new InvFInventoryInFGDtlRowVm { PartCode = "SU-C108", Qty = 4, ProductionDate = "2026-12-01" }],
                isUpdate: false, "creator1");
            Assert.True(okCr);
            Assert.Equal(InvConst.DocStatus.Pending, created!.IF_InvInFGStatus);
            Assert.Equal("creator1", created.CreateBySv);
            var origCreatedSv = created.CreateDTimeSv;

            // Partial PUT (remark=null, Qty=(decimal?)null, ProductionDate=null) -> KHÔNG wipe cột cũ!
            var (okPutKeep, _, _, kept) = await svc.PartialUpdateInvInFGAsync("IN_W3_001", remark: null, invCode: null,
                details: [new PartialInvInFGDtlReq { PartCode = "SU-C108", Qty = null, ProductionDate = null }], actor: "editor1");
            Assert.True(okPutKeep);
            Assert.Equal("Ghi chú gốc", kept!.Remark);
            Assert.Equal("creator1", kept.CreateBySv);
            Assert.Equal(origCreatedSv, kept.CreateDTimeSv);
            var dtlKeep = await db.InvInFGDtls.FirstAsync(x => x.IF_InvInFGNo == "IN_W3_001" && x.PartCode == "SU-C108");
            Assert.Equal(4, dtlKeep.Qty);
            Assert.Equal("2026-12-01", dtlKeep.ProductionDate);

            // Partial PUT chỉ cập nhật Qty=7m -> giữ nguyên ProductionDate & Remark
            var (okPutQty, _, _, _) = await svc.PartialUpdateInvInFGAsync("IN_W3_001", remark: null, invCode: null,
                details: [new PartialInvInFGDtlReq { PartCode = "SU-C108", Qty = 7m, ProductionDate = null }], actor: "editor2");
            Assert.True(okPutQty);
            var dtlUpd = await db.InvInFGDtls.FirstAsync(x => x.IF_InvInFGNo == "IN_W3_001" && x.PartCode == "SU-C108");
            Assert.Equal(7, dtlUpd.Qty);
            Assert.Equal("2026-12-01", dtlUpd.ProductionDate);

            // Negative: không cho sửa phiếu đã APPROVE (IN20260001)
            var (okApprEdit, _, errApprEdit, _) = await svc.PartialUpdateInvInFGAsync("IN20260001", "Hack", null, null, "hacker");
            Assert.False(okApprEdit);
            Assert.Equal("InvF_InventoryInFG_Save_InvalidStatus", errApprEdit);

            // Positive Approve IN_W3_001 -> tăng tồn kho +7
            var balBefore = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108")).QtyPlanTotal;
            var (okApprIn, _, _, apprIn) = await svc.ApproveInvInFGAsync("IN_W3_001", "approver1");
            Assert.True(okApprIn);
            Assert.Equal(InvConst.DocStatus.Approve, apprIn!.IF_InvInFGStatus);
            var balAfter = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108")).QtyPlanTotal;
            Assert.Equal(balBefore + 7, balAfter);
        }
    }

    [Fact]
    public async Task SerialNoBoxPartCode_ScanGuards_DbPriority_AndSaveSideEffects()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // Kiểm tra thứ tự ưu tiên DB canonical: BOXDACO > SERIDACO > SERIKHONGCO > SPKHONGCO
            var priorityScan = string.Join("\n",
                "INVALID-PART",
                "http://pms.viglacera.vn/pi?qr=NOTINSECRET",
                "http://pms.viglacera.vn/BOX?QR=B0001");
            var (_, priRows) = await svc.ParseAndValidateSerialBoxPartAsync(priorityScan, "kcs01");
            Assert.Single(priRows);
            Assert.Equal(InvConst.ErrMapCode.BoxDaCo, priRows[0].ErrMapCode);

            // Kiểm tra QUETSAITHUTU & QUETTHIEU
            var orderScan = string.Join("\n",
                "http://pms.viglacera.vn/pi?qr=VGC20260013",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260014");
            var (_, ordRows) = await svc.ParseAndValidateSerialBoxPartAsync(orderScan, "kcs01");
            Assert.Equal(2, ordRows.Count);
            Assert.Equal(InvConst.ErrMapCode.QuetSaiThuTu, ordRows[0].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.QuetThieu, ordRows[1].ErrMapCode);

            // Positive parse + Save
            var okScan = string.Join("\n",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260013",
                "http://pms.viglacera.vn/BOX?QR=B0011");
            var (_, okRows) = await svc.ParseAndValidateSerialBoxPartAsync(okScan, "kcs01");
            Assert.Single(okRows);
            Assert.Equal("1", okRows[0].InputStatus);

            var balBefore = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SV-VG111")).QtyPlanTotal;
            var (okSave, _, _, inDocNo, saved) = await svc.SaveSerialBoxPartAsync(okRows, "kcs01", "tester");
            Assert.True(okSave);
            Assert.Single(saved);
            Assert.Equal("1", saved[0].FlagBox);
            Assert.Equal("0", saved[0].FlagCan);
            Assert.Equal(InvConst.FormInType.Auto, saved[0].FormInType);
            Assert.True(await db.InvInFGInstSerials.AnyAsync(x => x.IF_InvInFGNo == inDocNo && x.SerialNo == saved[0].SerialNo));

            var balAfter = (await db.InvBalances.FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SV-VG111")).QtyPlanTotal;
            Assert.Equal(balBefore + 1, balAfter);
        }
    }

    [Fact]
    public async Task SerialNoCanNoPartCode_MultiSerialPerCan_DbPriority_AndAuditorFixes()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // DB Priority: THUDACO > SERIDACO > SERIKHONGCO > SPKHONGCO
            var priScan = string.Join("\n",
                "INVALID-PART",
                "http://pms.viglacera.vn/pi?qr=NOTINSECRET",
                "THU-2026-0001");
            var (_, priRows) = await svc.ParseAndValidateSerialCanPartAsync(priScan, "kcs01", "kcs02");
            Assert.Single(priRows);
            Assert.Equal(InvConst.ErrMapCode.ThuDaCo, priRows[0].ErrMapCode);

            // Multi-serial vào cùng 1 CanNo (SU-C108 + 2 serial -> THU-2026-0090)
            var okScan = string.Join("\n",
                "SU-C108",
                "http://pms.viglacera.vn/pi?qr=VGC20260015",
                "http://pms.viglacera.vn/pi?qr=VGC20260016",
                "THU-2026-0090");
            var (_, okRows) = await svc.ParseAndValidateSerialCanPartAsync(okScan, "kcs01", "kcs02");
            Assert.Equal(2, okRows.Count);
            Assert.All(okRows, r => { Assert.Equal("1", r.InputStatus); Assert.Equal("THU-2026-0090", r.CanNo); });

            var (okSave, _, _, _, saved) = await svc.SaveSerialCanPartAsync(okRows, "kcs01", "kcs02", "tester");
            Assert.True(okSave);
            Assert.Equal(2, saved.Count);
            Assert.All(saved, s => { Assert.Equal("1", s.FlagCan); Assert.Equal("0", s.FlagBox); Assert.Equal("THU-2026-0090", s.CanNo); });

            // Ghi chú Auditor Wave 2 #2: BoxNoCanNo 1 box thuộc 2 can cùng batch => InvInventoryBalanceSerial_Check_OneBoxExitOtherCan
            var dupBoxScan = new List<BoxNoCanNoRow>
            {
                new() { Idx = 0, BoxNo = $"{InvConst.PrefixBox}B0005", CanNo = "THU-NEW-A", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260005", InputStatus = "1" },
                new() { Idx = 1, BoxNo = $"{InvConst.PrefixBox}B0005", CanNo = "THU-NEW-B", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260005", InputStatus = "1" }
            };
            var (okOneBox, _, errOneBox, _) = await svc.SaveBoxNoCanNoAsync(dupBoxScan, "kcs01", "kcs02", "tester");
            Assert.False(okOneBox);
            Assert.Equal("InvInventoryBalanceSerial_Check_OneBoxExitOtherCan", errOneBox);

            // Ghi chú Auditor Wave 2 #3: SaveOutInvAsync gán FormOutType = KHONGMAVACH trên dòng serial
            var outDtls = new List<OutInvSerialDtlRow>
            {
                new() { Idx = 0, InvCode = "HUNGYEN", CanNo = "THU-2026-0002", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260003", AgentCode = "DL-HN01" }
            };
            var (okOut, _, _, _, outUpdated) = await svc.SaveOutInvAsync(outDtls, "tester");
            Assert.True(okOut);
            Assert.Equal(InvConst.FormOutType.KhongMaVach, outUpdated[0].FormOutType);
        }
    }
}
