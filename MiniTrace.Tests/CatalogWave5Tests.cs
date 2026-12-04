using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// Unit Tests Wave 5 (Mst_Part &amp; Mst_Dealer CRUD, guards, partial update, search/pagination)
/// + Audit Queue Wave 4 (InvFInventoryOut_CheckQtyNoSerial ngay lúc Create/Update &amp; phân trang InvF_InventoryInFG).
/// </summary>
public class CatalogWave5Tests
{
    private static async Task<(AppDbContext db, IMasterCatalogService catSvc, IInventoryReportAndSerialService invSvc, SqliteConnection conn)> NewSeededAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, new MasterCatalogService(db), new InventoryReportAndSerialService(db), conn);
    }

    // =========================================================================
    // AUDIT FIX WAVE 4: InvFInventoryOut_CheckQtyNoSerial + InFG Pagination
    // =========================================================================

    [Fact]
    public async Task Wave4Audit_InvOutFG_NoSerial_CheckQtyNoSerial_OnCreateUpdatePartialPut_And_InFGPaged()
    {
        var (db, _, invSvc, conn) = await NewSeededAsync(); using (conn)
        {
            // SU-C108 tại HUNGYEN có QtyPlanTotal=60, QtyTotalOK=50 => availNoSerial = 10
            var (okOverCreate, _, errOverCreate, _) = await invSvc.SaveInvOutFGAsync(
                "OUT_OVER_1", "HUNGYEN", "SU", InvConst.FormOutType.KhongMaVach, "Vượt tồn khi Create",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 11 }],
                isUpdate: false, actor: "tester");
            Assert.False(okOverCreate);
            Assert.Equal("InvFInventoryOut_CheckQtyNoSerial_InvalidQty", errOverCreate);

            // Tạo hợp lệ Qty = 5 <= 10
            var (okCreate, _, _, doc) = await invSvc.SaveInvOutFGAsync(
                "OUT_W5_OK1", "HUNGYEN", "SU", InvConst.FormOutType.KhongMaVach, "Xuất hợp lệ",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 5 }],
                isUpdate: false, actor: "tester");
            Assert.True(okCreate);
            Assert.NotNull(doc);

            // Update (SaveInvOutFGAsync isUpdate=true) vượt tồn Qty = 15 > 10 => phải bị chặn ngay
            var (okOverUpd, _, errOverUpd, _) = await invSvc.SaveInvOutFGAsync(
                "OUT_W5_OK1", "HUNGYEN", "SU", InvConst.FormOutType.KhongMaVach, "Sửa vượt tồn",
                [new InvFInventoryOutFGDtlRowVm { PartCode = "SU-C108", Qty = 15 }],
                isUpdate: true, actor: "tester");
            Assert.False(okOverUpd);
            Assert.Equal("InvFInventoryOut_CheckQtyNoSerial_InvalidQty", errOverUpd);

            // PartialUpdate vượt tồn Qty = 12 > 10 => phải bị chặn ngay và không ghi đè Qty = 5 cũ
            var (okOverPartial, _, errOverPartial, _) = await invSvc.PartialUpdateInvOutFGAsync(
                "OUT_W5_OK1", null, null,
                [new PartialInvOutFGDtlReq { PartCode = "SU-C108", Qty = 12m }],
                actor: "tester");
            Assert.False(okOverPartial);
            Assert.Equal("InvFInventoryOut_CheckQtyNoSerial_InvalidQty", errOverPartial);
            Assert.Equal(5, (await db.InvOutFGDtls.FirstAsync(d => d.IF_InvOutFGNo == "OUT_W5_OK1")).Qty);

            // Phân trang thật InFG + escape wildcard
            var pagedWild = await invSvc.SearchInvInFGsPagedAsync("IN%", null, null, null, null, page: 1, pageSize: 1);
            Assert.Empty(pagedWild.Items);

            var paged1 = await invSvc.SearchInvInFGsPagedAsync(null, null, null, null, null, page: 1, pageSize: 1);
            var paged2 = await invSvc.SearchInvInFGsPagedAsync(null, null, null, null, null, page: 2, pageSize: 1);
            Assert.True(paged1.TotalCount >= 2);
            Assert.Single(paged1.Items);
            Assert.Single(paged2.Items);
            Assert.NotEqual(paged1.Items[0].IF_InvInFGNo, paged2.Items[0].IF_InvInFGNo);
        }
    }

    // =========================================================================
    // WAVE 5: Mst_Part CRUD, GUARDS, PARTIAL UPDATE, SEARCH & PAGINATION
    // =========================================================================

    [Fact]
    public async Task MstPart_CreateGuards_LotSerialConflict_NegativeRange_Duplicate()
    {
        var (_, catSvc, _, conn) = await NewSeededAsync(); using (conn)
        {
            // Thiếu PartCode
            var (okNoCode, _, errNoCode, _) = await catSvc.CreatePartAsync(new MstPartSaveReq { PartName = "A", PartNameFS = "B" }, "tester");
            Assert.False(okNoCode);
            Assert.Equal("MstPart_PartCode_Required", errNoCode);

            // Trùng PartCode đã seed (SV-VG111)
            var (okDup, _, errDup, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-VG111", PartName = "Dup", PartNameFS = "Dup",
                PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO"
            }, "tester");
            Assert.False(okDup);
            Assert.Equal("MstPart_Add_PartCodeExist", errDup);

            // Giá trị âm => InvalidValue
            var (okNeg, _, errNeg, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-NEG01", PartName = "Neg", PartNameFS = "Neg",
                PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO", UPIn = -1
            }, "tester");
            Assert.False(okNeg);
            Assert.Equal("InvalidValue", errNeg);

            // Cả FlagInputLot=1 và FlagInputSerial=1 => chặn
            var (okBoth, _, errBoth, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-BOTH01", PartName = "Both", PartNameFS = "Both",
                PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO",
                FlagInputLot = "1", FlagInputSerial = "1"
            }, "tester");
            Assert.False(okBoth);
            Assert.Equal("MstPart_FlagInputLotSerialConflict", errBoth);
        }
    }

    [Fact]
    public async Task MstPart_CreateRoundTrip_PartialUpdate_SearchExactVsLike_DeleteGuards()
    {
        var (_, catSvc, _, conn) = await NewSeededAsync(); using (conn)
        {
            // Create đủ trường nguồn (không truyền PartBarCode => tự gán = PartCode)
            var (okCr, _, _, created) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-W5TEST",
                PartName = "Rain Shower W5",
                PartNameFS = "Sen cây Wave 5",
                PartDesc = "Mô tả chi tiết",
                PartType = "SENVOI",
                PMType = "SV",
                BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO",
                PartUnitCodeDefault = "BO",
                QtyMinSt = 5,
                QtyEffSt = 25,
                QtyMaxSt = 100,
                UPIn = 1200000,
                UPOut = 1950000,
                QtyEffMonth = 36,
                PartOrigin = "Việt Nam",
                PartComponents = "Thân đồng, bát sen",
                InstructionForUse = "Áp lực nước 0.1-0.5 MPa",
                PartStorage = "Khô ráo",
                UrlMnfSequence = "https://viglacera.vn/seq/w5",
                MnfStandard = "TCVN 1234",
                PartStyle = "Hộp màu",
                PartIntroduction = "Giới thiệu dòng mới",
                FlagBOM = "1",
                FlagVirtual = "0",
                FlagInputLot = "0",
                FlagInputSerial = "1",
                FlagActive = "1",
                RemarkForEffUsed = "36 tháng từ ngày SX",
                WarrantyType = "A30"
            }, "creator1");
            Assert.True(okCr);
            Assert.NotNull(created);
            Assert.Equal("SV-W5TEST", created!.PartBarCode);
            Assert.Equal("Sen vòi", created.PartTypeName);

            // Partial Update: chỉ sửa PartName & UPOut, KHÔNG wipe các cột còn lại (PartDesc, PartOrigin, UrlMnfSequence, MnfStandard...)
            var (okUpd, _, _, updated) = await catSvc.PartialUpdatePartAsync("SV-W5TEST", new MstPartSaveReq
            {
                PartName = "Rain Shower W5 Pro",
                UPOut = 2100000
            }, "editor1");
            Assert.True(okUpd);
            Assert.Equal("Rain Shower W5 Pro", updated!.PartName);
            Assert.Equal(2100000, updated.UPOut);
            Assert.Equal(1200000, updated.UPIn);
            Assert.Equal("Sen cây Wave 5", updated.PartNameFS);
            Assert.Equal("Mô tả chi tiết", updated.PartDesc);
            Assert.Equal("Việt Nam", updated.PartOrigin);
            Assert.Equal("https://viglacera.vn/seq/w5", updated.UrlMnfSequence);
            Assert.Equal("TCVN 1234", updated.MnfStandard);
            Assert.Equal("A30", updated.WarrantyType);
            Assert.Equal("editor1", updated.UpdateBy);

            // Partial Update bật FlagInputLot=1 trong khi FlagInputSerial vẫn đang = 1 => phải bị chặn
            var (okLotConflict, _, errLotConflict, _) = await catSvc.PartialUpdatePartAsync("SV-W5TEST", new MstPartSaveReq
            {
                FlagInputLot = "1"
            }, "editor1");
            Assert.False(okLotConflict);
            Assert.Equal("MstPart_FlagInputLotSerialConflict", errLotConflict);

            // Search: mã dùng == (wildcard không leak), tên dùng EF.Functions.Like
            var exactMiss = await catSvc.SearchPartsAsync("SV-%", null, null, null, null, null);
            Assert.Equal(0, exactMiss.TotalCount);

            var exactHit = await catSvc.SearchPartsAsync("SV-W5TEST", null, null, null, null, null);
            Assert.Single(exactHit.Items);

            var likeWildcardEscaped = await catSvc.SearchPartsAsync(null, "%", null, null, null, null);
            Assert.Empty(likeWildcardEscaped.Items);

            var likeHit = await catSvc.SearchPartsAsync(null, "Wave 5", null, null, null, null);
            Assert.Single(likeHit.Items);

            // Pagination: pageSize=2 với 4 sản phẩm (3 seed + 1 mới) => 2 trang
            var page1 = await catSvc.SearchPartsAsync(null, null, null, null, null, null, page: 1, pageSize: 2);
            var page2 = await catSvc.SearchPartsAsync(null, null, null, null, null, null, page: 2, pageSize: 2);
            Assert.Equal(4, page1.TotalCount);
            Assert.Equal(2, page1.TotalPages);
            Assert.Equal(2, page1.Items.Count);
            Assert.Equal(2, page2.Items.Count);

            // Delete: SV-VG111 đang có phát sinh kho => bị chặn; SV-W5TEST chưa dùng => xóa thành công
            var (okDelInUse, _, errDelInUse) = await catSvc.DeletePartAsync("SV-VG111", "tester");
            Assert.False(okDelInUse);
            Assert.Equal("MstPart_Delete_InUse", errDelInUse);

            var (okDelNew, _, _) = await catSvc.DeletePartAsync("SV-W5TEST", "tester");
            Assert.True(okDelNew);
            Assert.Null(await catSvc.GetPartByCodeAsync("SV-W5TEST"));
        }
    }

    // =========================================================================
    // WAVE 5: Mst_Dealer CRUD, GUARDS, PARTIAL UPDATE, SEARCH & PAGINATION
    // =========================================================================

    [Fact]
    public async Task MstDealer_CreateGuards_PartialUpdate_SearchPagination_DeleteGuards()
    {
        var (db, catSvc, _, conn) = await NewSeededAsync(); using (conn)
        {
            db.MstInventories.Add(new MstInventory { InvCode = "KHO-W501", InvName = "Kho test Wave 5", FlagActive = "1" });
            await db.SaveChangesAsync();

            // Negative guards
            var (okEmpty, _, errEmpty, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq { DLCode = "", DLName = "X" }, "tester");
            Assert.False(okEmpty);
            Assert.Equal("MstDealer_DLCode_Required", errEmpty);

            var (okDup, _, errDup, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq { DLCode = "HUNGYEN", DLName = "Dup" }, "tester");
            Assert.False(okDup);
            Assert.Equal("MstDealer_Add_DLCodeExist", errDup);

            var (okRemark, _, errRemark, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-LONG", DLName = "Long", Remark = new string('A', 401)
            }, "tester");
            Assert.False(okRemark);
            Assert.Equal("MstDealer_Remark_MaxLength", errRemark);

            var (okBadParent, _, errBadParent, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-BADP", DLName = "Bad Parent", DLCodeParent = "NO_EXIST_PARENT"
            }, "tester");
            Assert.False(okBadParent);
            Assert.Equal("MstDealer_ParentNotFound", errBadParent);

            // Positive Create (con của HUNGYEN => UpdBU tính DLLevel=2, DLBUCode=VGLA.DL-W501, DLBUPattern=VGLA.DL-W501%)
            var (okCr, _, _, created) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-W501",
                DLCodeParent = "HUNGYEN",
                DLName = "Đơn vị phân phối Wave 5",
                InvCode = "KHO-W501",
                PMType = "SV",
                SkycicSiteID = "SITE-W501",
                Remark = "Ghi chú gốc Wave 5",
                FlagActive = "1"
            }, "creator1");
            Assert.True(okCr);
            Assert.NotNull(created);
            Assert.Equal(2, created!.DLLevel);
            Assert.Equal("VGLA.DL-W501", created.DLBUCode);
            Assert.Equal("VGLA.DL-W501%", created.DLBUPattern);
            Assert.Equal("0", created.FlagRoot);

            // Partial Update: chỉ sửa DLName, không truyền Remark/InvCode/PMType/SkycicSiteID => KHÔNG wipe
            var (okUpd, _, _, updated) = await catSvc.PartialUpdateDealerAsync("DL-W501", new MstDealerSaveReq
            {
                DLName = "Đơn vị phân phối Wave 5 (Updated)"
            }, "editor1");
            Assert.True(okUpd);
            Assert.Equal("Đơn vị phân phối Wave 5 (Updated)", updated!.DLName);
            Assert.Equal("Ghi chú gốc Wave 5", updated.Remark);
            Assert.Equal("KHO-W501", updated.InvCode);
            Assert.Equal("SV", updated.PMType);
            Assert.Equal("SITE-W501", updated.SkycicSiteID);
            Assert.Equal("editor1", updated.UpdateBy);

            // Search exact vs LIKE & Pagination
            var exactMiss = await catSvc.SearchDealersAsync("DL-%", null, null, null, null);
            Assert.Equal(0, exactMiss.TotalCount);

            var likeHit = await catSvc.SearchDealersAsync(null, "Wave 5 (Updated)", null, null, null);
            Assert.Single(likeHit.Items);

            var page1 = await catSvc.SearchDealersAsync(null, null, null, null, null, page: 1, pageSize: 2);
            var page2 = await catSvc.SearchDealersAsync(null, null, null, null, null, page: 2, pageSize: 2);
            Assert.Equal(4, page1.TotalCount);
            Assert.Equal(2, page1.TotalPages);
            Assert.Equal(2, page1.Items.Count);
            Assert.Equal(2, page2.Items.Count);

            // Delete guard: HUNGYEN có đơn vị con => MstDealer_Delete_HasChildren
            var (okDelParent, _, errDelParent) = await catSvc.DeleteDealerAsync("HUNGYEN", "tester");
            Assert.False(okDelParent);
            Assert.Equal("MstDealer_Delete_HasChildren", errDelParent);

            // Delete DL-W501 thành công
            var (okDelLeaf, _, _) = await catSvc.DeleteDealerAsync("DL-W501", "tester");
            Assert.True(okDelLeaf);
            Assert.Null(await catSvc.GetDealerByCodeAsync("DL-W501"));
        }
    }
}
