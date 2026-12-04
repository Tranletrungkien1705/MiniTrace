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

            // Negative: tồn kho chưa gắn tem không đủ (Qty > QtyPlanTotal - QtyTotalOK = 10) -> InvFInventoryOut_CheckQtyNoSerial_InvalidQty
            db.InvOutFGs.Add(new InvFInventoryOutFG
            {
                IF_InvOutFGNo = "OUT_OVER_QTY", FormOutType = InvConst.FormOutType.KhongMaVach,
                InvOutType = "FG", InvCode = "HUNGYEN", DLCode = "HUNGYEN", PMType = "SU",
                CreateDTimeSv = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), CreateBySv = "tester",
                IF_InvOutFGStatus = InvConst.DocStatus.Pending
            });
            db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl { IF_InvOutFGNo = "OUT_OVER_QTY", PartCode = "SU-C108", Qty = 15, IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending });
            await db.SaveChangesAsync();

            var (okOver, _, errOver, _) = await svc.ApproveInvOutFGAsync("OUT_OVER_QTY", "tester");
            Assert.False(okOver);
            Assert.Equal("InvFInventoryOut_CheckQtyNoSerial_InvalidQty", errOver);

            // Positive: duyệt phiếu KHONGMAVACH mẫu OUT20260002 (SU-C108 qty 3) -> 2 lớp: (deltaTotalOk=0, deltaPlanTotal=-3), RefType=INVF_INVENTORYOUTDTL
            var balBefore = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            var (okAppr, _, _, apprDoc) = await svc.ApproveInvOutFGAsync("OUT20260002", "approver1");
            Assert.True(okAppr);
            Assert.NotNull(apprDoc);
            Assert.Equal(InvConst.DocStatus.Approve, apprDoc!.IF_InvOutFGStatus);
            Assert.Equal("approver1", apprDoc.ApprBy);
            Assert.False(string.IsNullOrWhiteSpace(apprDoc.ApprDTime));

            var balAfter = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balBefore.QtyTotalOK, balAfter.QtyTotalOK);
            Assert.Equal(balBefore.QtyAvailOK, balAfter.QtyAvailOK);
            Assert.Equal(balBefore.QtyPlanTotal - 3, balAfter.QtyPlanTotal);
            Assert.Equal(balBefore.QtyPlanAvail - 3, balAfter.QtyPlanAvail);
            Assert.True(await db.InvTransactions.AnyAsync(t =>
                t.RefCode00 == "OUT20260002" && t.RefType == "INVF_INVENTORYOUTDTL" && t.QtyChTotalOK == 0 && t.QtyPlanChTotal == -3));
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

            // Positive Approve IN_W3_001 (MANUAL) -> 2 lớp: QtyPlanTotal += 7, QtyTotalOK giữ nguyên, RefType=INVF_INVENTORYINFGDTL
            var balBefore = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            var (okApprIn, _, _, apprIn) = await svc.ApproveInvInFGAsync("IN_W3_001", "approver1");
            Assert.True(okApprIn);
            Assert.Equal(InvConst.DocStatus.Approve, apprIn!.IF_InvInFGStatus);
            var balAfter = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balBefore.QtyPlanTotal + 7, balAfter.QtyPlanTotal);
            Assert.Equal(balBefore.QtyTotalOK, balAfter.QtyTotalOK);
            Assert.True(await db.InvTransactions.AnyAsync(t =>
                t.RefCode00 == "IN_W3_001" && t.RefType == "INVF_INVENTORYINFGDTL" && t.QtyChTotalOK == 0 && t.QtyPlanChTotal == 7));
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

    // =========================================================================
    // WAVE 3 AUDIT FIXES — MÔ HÌNH 2 LỚP, ALIAS ROUTES, GUARDS & BLOCK PARSE
    // =========================================================================

    [Fact]
    public async Task AuditW3_TwoLayerBalance_InAutoVsManual_OutMaVach_AndSerialCanPartNoDoubleCount()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. InvF_InventoryInFG AUTO: tăng cả 2 lớp (+Qty, +Qty) với RefType = INVF_INVENTORYINFGDTL
            var balBefore = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            var (okAutoCr, _, _, _) = await svc.SaveInvInFGAsync("IN_AUTO_01", "HUNGYEN", "SU", InvConst.FormInType.Auto, "Auto test",
                [new InvFInventoryInFGDtlRowVm { PartCode = "SU-C108", Qty = 4, ProductionDate = "2026-12-01" }], isUpdate: false, "tester");
            Assert.True(okAutoCr);
            var (okAutoAppr, _, _, _) = await svc.ApproveInvInFGAsync("IN_AUTO_01", "tester");
            Assert.True(okAutoAppr);
            var balAfterAuto = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balBefore.QtyTotalOK + 4, balAfterAuto.QtyTotalOK);
            Assert.Equal(balBefore.QtyPlanTotal + 4, balAfterAuto.QtyPlanTotal);
            Assert.True(await db.InvTransactions.AnyAsync(t => t.RefCode00 == "IN_AUTO_01" && t.RefType == "INVF_INVENTORYINFGDTL" && t.QtyChTotalOK == 4 && t.QtyPlanChTotal == 4));

            // 2. InvF_InventoryOutFG MAVACH: trừ cả 2 lớp (-Qty, -Qty) với RefType = INVF_INVENTORYOUTDTL
            var (okOutCr, _, _, _) = await svc.SaveInvOutFGAsync("OUT_MV_01", "HUNGYEN", "SU", InvConst.FormOutType.MaVach, "MaVach test",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 2 }], isUpdate: false, "tester");
            Assert.True(okOutCr);
            var (okOutAppr, _, _, _) = await svc.ApproveInvOutFGAsync("OUT_MV_01", "tester");
            Assert.True(okOutAppr);
            var balAfterMv = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balAfterAuto.QtyTotalOK - 2, balAfterMv.QtyTotalOK);
            Assert.Equal(balAfterAuto.QtyPlanTotal - 2, balAfterMv.QtyPlanTotal);
            Assert.True(await db.InvTransactions.AnyAsync(t => t.RefCode00 == "OUT_MV_01" && t.RefType == "INVF_INVENTORYOUTDTL" && t.QtyChTotalOK == -2 && t.QtyPlanChTotal == -2));

            // 3. SaveSerialCanPartAsync: KHÔNG tạo InvF_InventoryInFG thừa, chỉ chuyển (+cnt, 0), chặn QtyMapOnverQtyInInv
            var inCountBefore = await db.InvInFGs.CountAsync();
            var (_, canPartRows) = await svc.ParseAndValidateSerialCanPartAsync(
                "SU-C108\nhttp://pms.viglacera.vn/pi?qr=VGC20260015\nhttp://pms.viglacera.vn/pi?qr=VGC20260016\nTHU-2026-0911", "kcs01", "kcs02");
            var (okCp, _, _, inDocNo, savedCp) = await svc.SaveSerialCanPartAsync(canPartRows, "kcs01", "kcs02", "tester");
            Assert.True(okCp);
            Assert.Null(inDocNo);
            Assert.Equal(inCountBefore, await db.InvInFGs.CountAsync());
            Assert.All(savedCp, s => { Assert.Null(s.IF_InvInFGNo); Assert.Equal(InvConst.FormInType.Manual, s.FormInType); });

            var balAfterCp = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balAfterMv.QtyTotalOK + 2, balAfterCp.QtyTotalOK);
            Assert.Equal(balAfterMv.QtyPlanTotal, balAfterCp.QtyPlanTotal);
            Assert.True(await db.InvTransactions.AnyAsync(t => t.RefCode00 == "THU-2026-0911" && t.RefType == "INV_INVENTORYBALANCESERIAL" && t.QtyChTotalOK == 2 && t.QtyPlanChTotal == 0));

            // Guard QtyMapOnverQtyInInv: SV-VG111 có QtyPlanAvail=2, QtyAvailOK=2 (availMap=0) -> phải bị chặn
            var (_, overRows) = await svc.ParseAndValidateSerialCanPartAsync(
                "SV-VG111\nhttp://pms.viglacera.vn/pi?qr=VGC20260017\nTHU-2026-0912", "kcs01", "kcs02");
            var (okOverMap, _, errOverMap, _, _) = await svc.SaveSerialCanPartAsync(overRows, "kcs01", "kcs02", "tester");
            Assert.False(okOverMap);
            Assert.Equal("InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv", errOverMap);
        }
    }

    [Fact]
    public async Task AuditW3_Guards_InvalidPMType_CurPartBlockIsolation_DupPartialPut_AndAliasViewNames()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. SaveSerialBoxPartAsync: trộn PMType (SV + SU) => InvalidPMType
            var mixedBoxRows = new List<SerialNoBoxPartRow>
            {
                new() { Idx = 0, InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260013", BoxNo = $"{InvConst.PrefixBox}B0011", InputStatus = "1" },
                new() { Idx = 1, InvCode = "HUNGYEN", PartCode = "SU-C108", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260014", BoxNo = $"{InvConst.PrefixBox}B0012", InputStatus = "1" }
            };
            var (okMixBox, _, errMixBox, _, _) = await svc.SaveSerialBoxPartAsync(mixedBoxRows, "kcs01", "tester");
            Assert.False(okMixBox);
            Assert.Equal("Inv_InventoryBalanceSerial_AddMulti_InventoryBalanceSerialTblInput_InvalidPMType", errMixBox);

            // 2. CurPart block isolation: block 1 thiếu hộp/thùng (QUETTHIEU), block 2 trùng PartCode có hộp/thùng -> KHÔNG ghi đè dòng QUETTHIEU cũ
            var boxBlockScan = string.Join("\n",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260013",
                "SV-VG111",
                "http://pms.viglacera.vn/pi?qr=VGC20260014",
                "http://pms.viglacera.vn/BOX?QR=B0011");
            var (_, boxRows) = await svc.ParseAndValidateSerialBoxPartAsync(boxBlockScan, "kcs01");
            Assert.Equal(2, boxRows.Count);
            Assert.Equal(InvConst.ErrMapCode.QuetThieu, boxRows[0].ErrMapCode);
            Assert.Equal("", boxRows[0].BoxNo);
            Assert.Equal(InvConst.ErrMapCode.TrungMa, boxRows[1].ErrMapCode);

            var canBlockScan = string.Join("\n",
                "SU-C108",
                "http://pms.viglacera.vn/pi?qr=VGC20260015",
                "SU-C108",
                "http://pms.viglacera.vn/pi?qr=VGC20260016",
                "THU-2026-0915");
            var (_, canRows) = await svc.ParseAndValidateSerialCanPartAsync(canBlockScan, "kcs01", "kcs02");
            Assert.Equal(2, canRows.Count);
            Assert.Equal(InvConst.ErrMapCode.QuetThieu, canRows[0].ErrMapCode);
            Assert.Equal("", canRows[0].CanNo);
            Assert.Equal(InvConst.ErrMapCode.TrungMa, canRows[1].ErrMapCode);

            // 3. PartialUpdateInvInFGAsync: chặn trùng PartCode trong 1 payload partial PUT => TRUNGMA
            var (okDupPut, _, errDupPut, _) = await svc.PartialUpdateInvInFGAsync("IN20260002", null, null,
                [
                    new PartialInvInFGDtlReq { PartCode = "SU-C108", Qty = 3m },
                    new PartialInvInFGDtlReq { PartCode = "SU-C108", Qty = 4m }
                ], "tester");
            Assert.False(okDupPut);
            Assert.Equal(InvConst.ErrMapCode.TrungMa, errDupPut);

            // 4. Alias routes trả tường minh tên View (không còn HTTP 500 ViewNotFound)
            var ctrl = new MiniTrace.Controllers.Inv_InventoryBalanceSerialController(svc, db);
            var vrBox = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await ctrl.MapSerialNoBoxPartCode());
            Assert.Equal("SerialNoBoxPartCode", vrBox.ViewName);
            var vrCan = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await ctrl.MapSerialNoCanNoPartCode());
            Assert.Equal("SerialNoCanNoPartCode", vrCan.ViewName);
            var vrSC = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await ctrl.MapSerialNoCanNo());
            Assert.Equal("SerialNoCanNo", vrSC.ViewName);
            var vrSP = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await ctrl.MapSerialNoPartCode());
            Assert.Equal("SerialNoPartCode", vrSP.ViewName);
        }
    }

    // =========================================================================
    // WAVE 4 — 5 MÀN HÌNH MỚI: SerialNoPartCode, SerialNoCanNo, OutFG Create/Update, InFG Index/Delete
    // =========================================================================

    [Fact]
    public async Task Wave4_SerialNoPartCode_And_SerialNoCanNo_EndToEndChain_AndGuards()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. SerialNoPartCode DB priority: SPKHONGCO > SERIKHONGCO > SERIDACO
            var priScan = string.Join("\n",
                "INVALID-PART",
                "http://pms.viglacera.vn/pi?qr=NOTINSECRET",
                "SU-C108",
                "http://pms.viglacera.vn/pi?qr=NOTINSECRET2",
                "http://pms.viglacera.vn/pi?qr=VGC20260001");
            var (_, priRows) = await svc.ParseAndValidateSerialPartCodeAsync(priScan);
            Assert.Equal(3, priRows.Count);
            Assert.Equal(InvConst.ErrMapCode.SpKhongCo, priRows[0].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriKhongCo, priRows[1].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriDaCo, priRows[2].ErrMapCode);

            // 2. SerialNoPartCode positive: map VGC20260019 + VGC20260020 -> SU-C108 (chuyển tồn (+2, 0))
            var balBefore = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            var (_, spRows) = await svc.ParseAndValidateSerialPartCodeAsync(
                "SU-C108\nhttp://pms.viglacera.vn/pi?qr=VGC20260019\nhttp://pms.viglacera.vn/pi?qr=VGC20260020");
            Assert.Equal(2, spRows.Count);
            Assert.All(spRows, r => Assert.Equal("1", r.InputStatus));

            var (okSp, _, _, savedSp) = await svc.SaveSerialNoPartCodeAsync(spRows, "tester");
            Assert.True(okSp);
            Assert.Equal(2, savedSp.Count);
            Assert.All(savedSp, s => { Assert.Equal("1", s.FlagMap); Assert.Equal("0", s.FlagCan); Assert.Null(s.IF_InvInFGNo); });

            var balAfterSp = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balBefore.QtyTotalOK + 2, balAfterSp.QtyTotalOK);
            Assert.Equal(balBefore.QtyPlanTotal, balAfterSp.QtyPlanTotal);
            Assert.True(await db.InvTransactions.AnyAsync(t =>
                t.FunctionName == "Inv_InventoryBalanceSerial_AddMulti_MapSerialPart" && t.RefType == "INV_INVENTORYBALANCESERIAL" && t.QtyChTotalOK == 2 && t.QtyPlanChTotal == 0));

            // Guard QtyMapOnverQtyInInv trên SerialNoPartCode (SV-VG111 availMap = 0)
            var (_, overSp) = await svc.ParseAndValidateSerialPartCodeAsync("SV-VG111\nhttp://pms.viglacera.vn/pi?qr=VGC20260021");
            var (okOverSp, _, errOverSp, _) = await svc.SaveSerialNoPartCodeAsync(overSp, "tester");
            Assert.False(okOverSp);
            Assert.Equal("InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv", errOverSp);

            // 3. SerialNoCanNo DB priority: THUDACO > SERIKOCOKHOXT > SERIDAMAP > SERIDABAN + THULOI
            var badCanScan = string.Join("\n",
                "http://pms.viglacera.vn/pi?qr=VGC20260019", "THU-2026-0001",
                "http://pms.viglacera.vn/pi?qr=NOEXIST999", "THU-NEW-901",
                "http://pms.viglacera.vn/pi?qr=VGC20260003", "THU-NEW-902",
                "http://pms.viglacera.vn/pi?qr=VGC20260020", "BADPREFIX99");
            var (_, badCanRows) = await svc.ParseAndValidateSerialCanNoAsync(badCanScan, "kcs01", "kcs02");
            Assert.Equal(InvConst.ErrMapCode.ThuDaCo, badCanRows[0].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriKoCoKhoXT, badCanRows[1].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.SeriDaMap, badCanRows[2].ErrMapCode);
            Assert.Equal(InvConst.ErrMapCode.ThuLoi, badCanRows[3].ErrMapCode);

            // 4. SerialNoCanNo positive: đóng 2 serial vừa map ở bước 2 vào thùng THU-2026-0419 (không đổi tồn kho)
            var (_, okCanRows) = await svc.ParseAndValidateSerialCanNoAsync(
                "http://pms.viglacera.vn/pi?qr=VGC20260019\nhttp://pms.viglacera.vn/pi?qr=VGC20260020\nTHU-2026-0419", "kcs01", "kcs02");
            Assert.Equal(2, okCanRows.Count);
            Assert.All(okCanRows, r => { Assert.Equal("1", r.InputStatus); Assert.Equal("THU-2026-0419", r.CanNo); });

            // Guard UserKCS bắt buộc với FormInType = MANUAL
            var (okNoKcs, _, errNoKcs, _) = await svc.SaveSerialNoCanNoAsync(okCanRows, "kcs01", "", "tester");
            Assert.False(okNoKcs);
            Assert.Equal("Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserKCS", errNoKcs);

            var (okCanSave, _, _, canUpdated) = await svc.SaveSerialNoCanNoAsync(okCanRows, "kcs01", "kcs02", "tester");
            Assert.True(okCanSave);
            Assert.Equal(2, canUpdated.Count);
            Assert.All(canUpdated, s => { Assert.Equal("1", s.FlagCan); Assert.Equal("THU-2026-0419", s.CanNo); Assert.Equal("kcs01", s.UserCan); Assert.Equal("kcs02", s.UserKCS); });
            var balAfterCan = await db.InvBalances.AsNoTracking().FirstAsync(x => x.InvCode == "HUNGYEN" && x.PartCode == "SU-C108");
            Assert.Equal(balAfterSp.QtyTotalOK, balAfterCan.QtyTotalOK);
            Assert.Equal(balAfterSp.QtyPlanTotal, balAfterCan.QtyPlanTotal);
        }
    }

    [Fact]
    public async Task Wave4_InvFOutFG_CreateUpdateDelete_And_InvFInFG_SearchDelete()
    {
        var (db, svc, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. InvF_InventoryOutFG Create guards
            var (okEmptyOut, _, errEmptyOut, _) = await svc.SaveInvOutFGAsync("OUT_BAD1", "HUNGYEN", "SU", null, "Test", [], isUpdate: false, "tester");
            Assert.False(okEmptyOut);
            Assert.Equal("InvF_InventoryOutFG_Save_InvalidInputInvFInventoryOutFGDtlTbl", errEmptyOut);

            var (okMixOut, _, errMixOut, _) = await svc.SaveInvOutFGAsync("OUT_BAD2", "HUNGYEN", null, null, "Test",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 1 }, new InvFInventoryOutFGDtlRowVm { PartCode = "SV-VG111", Qty = 1 }],
                isUpdate: false, "tester");
            Assert.False(okMixOut);
            Assert.Equal("InvF_InventoryOutFG_Save_InventoryOutFGInputTbl_InvalidPMType", errMixOut);

            // 2. Positive Create PENDING KHONGMAVACH
            var (okCrOut, _, _, createdOut) = await svc.SaveInvOutFGAsync("OUT_W4_001", "HUNGYEN", null, null, "Ghi chú xuất gốc",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 2 }], isUpdate: false, "creator1");
            Assert.True(okCrOut);
            Assert.Equal(InvConst.FormOutType.KhongMaVach, createdOut!.FormOutType);
            Assert.Equal(InvConst.DocStatus.Pending, createdOut.IF_InvOutFGStatus);

            // 3. Partial PUT không wipe cột + chặn trùng PartCode trong payload
            var (okKeepOut, _, _, keptOut) = await svc.PartialUpdateInvOutFGAsync("OUT_W4_001", remark: null, invCode: null,
                details: [new PartialInvOutFGDtlReq { PartCode = "SU-C108", Qty = null }], actor: "editor1");
            Assert.True(okKeepOut);
            Assert.Equal("Ghi chú xuất gốc", keptOut!.Remark);
            Assert.Equal(2, (await db.InvOutFGDtls.FirstAsync(d => d.IF_InvOutFGNo == "OUT_W4_001")).Qty);

            var (okDupOutPut, _, errDupOutPut, _) = await svc.PartialUpdateInvOutFGAsync("OUT_W4_001", null, null,
                [new PartialInvOutFGDtlReq { PartCode = "SU-C108", Qty = 3m }, new PartialInvOutFGDtlReq { PartCode = "SU-C108", Qty = 4m }], "editor1");
            Assert.False(okDupOutPut);
            Assert.Equal(InvConst.ErrMapCode.TrungMa, errDupOutPut);

            var (okUpdQtyOut, _, _, _) = await svc.PartialUpdateInvOutFGAsync("OUT_W4_001", "Đã sửa ghi chú", null,
                [new PartialInvOutFGDtlReq { PartCode = "SU-C108", Qty = 4m }], "editor2");
            Assert.True(okUpdQtyOut);
            Assert.Equal(4, (await db.InvOutFGDtls.FirstAsync(d => d.IF_InvOutFGNo == "OUT_W4_001")).Qty);

            // 4. Delete OUT_W4_001 (PENDING) thành công; Delete OUT20260001 (APPROVE) bị chặn
            var (okDelApprOut, _, errDelApprOut) = await svc.DeleteInvOutFGAsync("OUT20260001", "tester");
            Assert.False(okDelApprOut);
            Assert.Equal("InvF_InventoryOutFG_Save_InvalidStatus", errDelApprOut);

            var (okDelOut, _, _) = await svc.DeleteInvOutFGAsync("OUT_W4_001", "tester");
            Assert.True(okDelOut);
            Assert.False(await db.InvOutFGs.AnyAsync(x => x.IF_InvOutFGNo == "OUT_W4_001"));

            // 5. InvF_InventoryInFG Search (LIKE docNo + exact PartCode + status) & Delete guards
            var foundPending = await svc.SearchInvInFGsAsync("20260002", "SU-C108", null, null, InvConst.DocStatus.Pending);
            Assert.Single(foundPending);
            Assert.Equal("IN20260002", foundPending[0].IF_InvInFGNo);

            var (okDelApprIn, _, errDelApprIn) = await svc.DeleteInvInFGAsync("IN20260001", "tester");
            Assert.False(okDelApprIn);
            Assert.Equal("InvF_InventoryInFG_Save_InvalidStatus", errDelApprIn);

            var (okDelPendIn, _, _) = await svc.DeleteInvInFGAsync("IN20260002", "tester");
            Assert.True(okDelPendIn);
            Assert.False(await db.InvInFGs.AnyAsync(x => x.IF_InvInFGNo == "IN20260002"));
        }
    }
}
