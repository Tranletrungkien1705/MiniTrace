using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// Unit Tests Wave 6 Final:
/// - Audit Fix Queue Wave 5 (Mst_Part_CheckDBQty_InvalidQty, Mst_Part_CheckDBExistPartBarCode_InvalidExistPartBarCode,
///   FK active checks, Mst_DealerType_CheckInvCode_OneInvCodeOneDLCode, UpdBU hierarchy recompute).
/// - Wave 6 Final Screens: SysGroup (GetSysUser, GetSysModule, ShowDetailData), InvF_InventoryInFG/ImportExcel (CSV &amp; XLSX),
///   Home/LoadDistrict (Mst_Province / Mst_District), pi/ShowPopupKhuyenmai (Mst_NotifyForSearch).
/// </summary>
public class Wave6FinalTests
{
    private static async Task<(AppDbContext db, IMasterCatalogService catSvc, ISystemAndGeoService sysSvc, SqliteConnection conn)> NewSeededAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, new MasterCatalogService(db), new SystemAndGeoService(db), conn);
    }

    // =========================================================================
    // AUDIT FIX WAVE 5: Mst_Part & Mst_Dealer Biz LIVE Guards
    // =========================================================================

    [Fact]
    public async Task Wave5Audit_MstPart_QtyBounds_DuplicateBarCode_FkActiveChecks()
    {
        var (db, catSvc, _, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. QtyMinSt <= QtyEffSt <= QtyMaxSt trên Create & Update
            var (okQty, _, errQty, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-QTYBAD", PartName = "BadQty", PartNameFS = "BadQty",
                PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO",
                QtyMinSt = 20, QtyEffSt = 10, QtyMaxSt = 100
            }, "tester");
            Assert.False(okQty);
            Assert.Equal("Mst_Part_CheckDBQty_InvalidQty", errQty);

            var (okQtyUpd, _, errQtyUpd, _) = await catSvc.PartialUpdatePartAsync("SV-VG111", new MstPartSaveReq
            {
                QtyEffSt = 9999 // vượt QtyMaxSt = 500
            }, "tester");
            Assert.False(okQtyUpd);
            Assert.Equal("Mst_Part_CheckDBQty_InvalidQty", errQtyUpd);

            // 2. Trùng PartBarCode (SV-VG111 có 893501110001)
            var (okDupBar, _, errDupBar, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-BAR01", PartBarCode = "893501110001", PartName = "DupBar", PartNameFS = "DupBar",
                PartType = "SENVOI", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO"
            }, "tester");
            Assert.False(okDupBar);
            Assert.Equal("Mst_Part_CheckDBExistPartBarCode_InvalidExistPartBarCode", errDupBar);

            var (okUpdBar, _, errUpdBar, _) = await catSvc.PartialUpdatePartAsync("SV-VG514", new MstPartSaveReq
            {
                PartBarCode = "893501110001"
            }, "tester");
            Assert.False(okUpdBar);
            Assert.Equal("Mst_Part_CheckDBExistPartBarCode_InvalidExistPartBarCode", errUpdBar);

            // 3. FK active checks (PartType không tồn tại hoặc Inactive)
            db.MstBrands.Add(new MstBrand { BrandCode = "INACTIVE_BR", BrandName = "Inactive", FlagActive = "0" });
            await db.SaveChangesAsync();

            var (okFkType, _, errFkType, _) = await catSvc.CreatePartAsync(new MstPartSaveReq
            {
                PartCode = "SV-FK01", PartName = "FK", PartNameFS = "FK",
                PartType = "NO_SUCH_TYPE", PMType = "SV", BrandCode = "VIGLACERA",
                PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO"
            }, "tester");
            Assert.False(okFkType);
            Assert.Equal("Mst_PartType_FlagActiveNotMatch", errFkType);

            var (okFkBrand, _, errFkBrand, _) = await catSvc.PartialUpdatePartAsync("SV-VG111", new MstPartSaveReq
            {
                BrandCode = "INACTIVE_BR"
            }, "tester");
            Assert.False(okFkBrand);
            Assert.Equal("Mst_Brand_FlagActiveNotMatch", errFkBrand);
        }
    }

    [Fact]
    public async Task Wave5Audit_MstDealer_OneInvCodeOneDLCode_FkActive_UpdBURecompute()
    {
        var (db, catSvc, _, conn) = await NewSeededAsync(); using (conn)
        {
            db.MstInventories.AddRange(
                new MstInventory { InvCode = "KHO-A1", InvName = "Kho A1", FlagActive = "1" },
                new MstInventory { InvCode = "KHO-A2", InvName = "Kho A2", FlagActive = "1" },
                new MstInventory { InvCode = "KHO-OFF", InvName = "Kho Off", FlagActive = "0" }
            );
            await db.SaveChangesAsync();

            // 1. OneInvCodeOneDLCode: HUNGYEN đang gắn InvCode=HUNGYEN => gán tiếp HUNGYEN bị chặn
            var (okDupInv, _, errDupInv, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-DUPINV", DLName = "Dup Inv", DLCodeParent = "HUNGYEN", InvCode = "HUNGYEN", PMType = "SV"
            }, "tester");
            Assert.False(okDupInv);
            Assert.Equal("Mst_DealerType_CheckInvCode_OneInvCodeOneDLCode", errDupInv);

            // 2. Kho ngừng hoạt động => bị chặn
            var (okOffInv, _, errOffInv, _) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-OFFINV", DLName = "Off Inv", DLCodeParent = "HUNGYEN", InvCode = "KHO-OFF", PMType = "SV"
            }, "tester");
            Assert.False(okOffInv);
            Assert.Equal("Mst_Inventory_FlagActiveNotMatch", errOffInv);

            // 3. UpdBU() recompute đa cấp: HUNGYEN (lvl 1, VGLA) -> DL-CHA (lvl 2, VGLA.DL-CHA) -> DL-CON (lvl 3, VGLA.DL-CHA.DL-CON)
            var (okCha, _, _, cha) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-CHA", DLName = "Đơn vị cha", DLCodeParent = "HUNGYEN", InvCode = "KHO-A1", PMType = "SV"
            }, "tester");
            Assert.True(okCha);
            Assert.Equal("VGLA.DL-CHA", cha!.DLBUCode);
            Assert.Equal("VGLA.DL-CHA%", cha.DLBUPattern);
            Assert.Equal(2, cha.DLLevel);

            var (okCon, _, _, con) = await catSvc.CreateDealerAsync(new MstDealerSaveReq
            {
                DLCode = "DL-CON", DLName = "Đơn vị con", DLCodeParent = "DL-CHA", InvCode = "KHO-A2", PMType = "SV"
            }, "tester");
            Assert.True(okCon);
            Assert.Equal("VGLA.DL-CHA.DL-CON", con!.DLBUCode);
            Assert.Equal("VGLA.DL-CHA.DL-CON%", con.DLBUPattern);
            Assert.Equal(3, con.DLLevel);

            // Reparent DL-CHA sang THUYNGUYEN => cả DL-CHA và DL-CON tự recompute theo UpdBU()
            var (okReparent, _, _, _) = await catSvc.PartialUpdateDealerAsync("DL-CHA", new MstDealerSaveReq
            {
                DLCodeParent = "THUYNGUYEN"
            }, "tester");
            Assert.True(okReparent);
            var conAfter = await catSvc.GetDealerByCodeAsync("DL-CON");
            Assert.Equal("VGLA.THUYNGUYEN.DL-CHA.DL-CON", conAfter!.DLBUCode);
            Assert.Equal(4, conAfter.DLLevel);

            // Update sang InvCode đã dùng (HUNGYEN) => bị chặn
            var (okUpdDupInv, _, errUpdDupInv, _) = await catSvc.PartialUpdateDealerAsync("DL-CHA", new MstDealerSaveReq
            {
                InvCode = "HUNGYEN"
            }, "tester");
            Assert.False(okUpdDupInv);
            Assert.Equal("Mst_DealerType_CheckInvCode_OneInvCodeOneDLCode", errUpdDupInv);
        }
    }

    // =========================================================================
    // WAVE 6: SysGroup (GetSysUser, GetSysModule, ShowDetailData)
    // =========================================================================

    [Fact]
    public async Task Wave6_SysGroup_CRUD_GetSysUser_GetSysModule_ShowDetailData()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            // Seed check: ADMIN có 2 user (admin, kcs01) & 4 modules
            var adminUsers = await sysSvc.GetUsersByGroupAsync("ADMIN");
            Assert.Equal(2, adminUsers.Count);

            var activeUsers = await sysSvc.GetActiveUsersAsync();
            Assert.DoesNotContain(activeUsers, u => u.Code == "dlhn01"); // Enable=false bị lọc

            // Guards khi tạo SysGroup
            var (okBadDl, _, errBadDl, _) = await sysSvc.CreateGroupAsync(new SysGroupSaveReq
            {
                Code = "GRP_BAD", DLCode = "NO_DEALER", Description = "Test"
            }, "tester");
            Assert.False(okBadDl);
            Assert.Equal("Mst_Dealer_FlagActiveNotMatch", errBadDl);

            var (okCr, _, _, created) = await sysSvc.CreateGroupAsync(new SysGroupSaveReq
            {
                Code = "QA_TEAM", DLCode = "HUNGYEN", Description = "Nhóm kiểm định QA", Enable = true
            }, "tester");
            Assert.True(okCr);
            Assert.Equal("QA_TEAM", created!.Code);

            // Gán người dùng (GetSysUser -> SaveUserInGroup) + kiểm ShowDetailData
            var (okSaveU, _, _, savedUsers) = await sysSvc.SaveUsersInGroupAsync("QA_TEAM", ["admin", "kcs01", "admin"], "tester");
            Assert.True(okSaveU);
            Assert.Equal(2, savedUsers.Count);

            var detailUsers = await sysSvc.GetUsersByGroupAsync("QA_TEAM");
            Assert.Equal(2, detailUsers.Count);

            // Gán lại thay thế danh sách (xóa admin, giữ kcs01)
            await sysSvc.SaveUsersInGroupAsync("QA_TEAM", ["kcs01"], "tester");
            var detailAfter = await sysSvc.GetUsersByGroupAsync("QA_TEAM");
            Assert.Single(detailAfter);
            Assert.Equal("kcs01", detailAfter[0].Code);

            // Gán module (GetSysModule -> SaveModuleInGroup)
            var (okSaveM, _, _, savedMods) = await sysSvc.SaveModulesInGroupAsync("QA_TEAM", ["MNU_INV_BALANCE_SERIAL", "MNU_INV_IN_FG"], "tester");
            Assert.True(okSaveM);
            Assert.Equal(2, savedMods.Count);
            var accesses = await sysSvc.GetAccessByGroupAsync("QA_TEAM");
            Assert.Equal(2, accesses.Count);

            // Xóa nhóm => dọn sạch cả SysAccess & SysUserInGroup
            var (okDel, _, _) = await sysSvc.DeleteGroupAsync("QA_TEAM");
            Assert.True(okDel);
            Assert.Empty(await sysSvc.GetAccessByGroupAsync("QA_TEAM"));
            Assert.Empty(await sysSvc.GetUsersByGroupAsync("QA_TEAM"));
        }
    }

    [Fact]
    public async Task Wave6_SaveModulesInGroup_InactiveGroup_Returns_FlagActiveNotMatched()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            var (ok, _, errCode, saved) = await sysSvc.SaveModulesInGroupAsync("DL_VIEW", ["MNU_INV_BALANCE_SERIAL"], "tester");
            Assert.False(ok);
            Assert.Equal("Sys_Group_CheckDB_FlagActiveNotMatched", errCode);
            Assert.Empty(saved);
        }
    }

    [Fact]
    public async Task Wave6_SaveUsersInGroup_InactiveGroup_Returns_FlagActiveNotMatched()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            var (ok, _, errCode, saved) = await sysSvc.SaveUsersInGroupAsync("DL_VIEW", ["dlhn01"], "tester");
            Assert.False(ok);
            Assert.Equal("Sys_Group_CheckDB_FlagActiveNotMatched", errCode);
            Assert.Empty(saved);
        }
    }

    [Fact]
    public async Task Wave6_SaveUsersInGroup_InactiveUser_Returns_UserFlagActiveNotMatched()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            var (okCr, _, _, _) = await sysSvc.CreateGroupAsync(new SysGroupSaveReq
            {
                Code = "TS_TEAM", DLCode = "TIENSON", Description = "Nhóm Tiên Sơn hoạt động", Enable = true
            }, "tester");
            Assert.True(okCr);

            var (ok, _, errCode, saved) = await sysSvc.SaveUsersInGroupAsync("TS_TEAM", ["dlhn01"], "tester");
            Assert.False(ok);
            Assert.Equal("Sys_User_CheckDB_FlagActiveNotMatched", errCode);
            Assert.Empty(saved);
        }
    }

    [Fact]
    public async Task Wave6_SaveUsersInGroup_MismatchedDLCode_Returns_InvalidDLCode()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            var (ok, _, errCode, saved) = await sysSvc.SaveUsersInGroupAsync("ADMIN", ["kcs02"], "tester");
            Assert.False(ok);
            Assert.Equal("Sys_UserInGroup_Save_InputTblDtl_InvalidDLCode", errCode);
            Assert.Empty(saved);
        }
    }

    // =========================================================================
    // WAVE 6: InvF_InventoryInFG/ImportExcel (CSV & XLSX)
    // =========================================================================

    [Fact]
    public async Task Wave6_InvFInventoryInFG_ImportExcel_CsvAndXlsx_AndGuards()
    {
        var (_, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            // 1. CSV hợp lệ
            var csv = "PartCode,Qty,ProductionDate\nSV-VG111,12,2026-04-01\nSU-C108,8,2026-04-02\n";
            var (okCsv, _, _, rowsCsv) = await sysSvc.ParseInvInFGImportAsync(null, null, csv);
            Assert.True(okCsv);
            Assert.Equal(2, rowsCsv.Count);
            Assert.All(rowsCsv, r => Assert.True(r.IsValid));
            Assert.Equal("Vòi chậu nóng lạnh VG111", rowsCsv[0].PartName);
            Assert.Equal(12, rowsCsv[0].Qty);

            // 2. XLSX hợp lệ (ZIP+XML)
            using var xlsxStream = BuildSampleXlsxStream([
                ["PartCode", "Qty", "ProductionDate"],
                ["SV-VG514", "5", "2026-04-03"]
            ]);
            var (okXlsx, _, _, rowsXlsx) = await sysSvc.ParseInvInFGImportAsync(xlsxStream, "import_in.xlsx", null);
            Assert.True(okXlsx);
            Assert.Single(rowsXlsx);
            Assert.Equal("SV-VG514", rowsXlsx[0].PartCode);
            Assert.Equal(5, rowsXlsx[0].Qty);

            // 3. Guards âm: trùng PartCode, Qty <= 0, sai định dạng ngày, sai đuôi file
            var (okDup, _, errDup, _) = await sysSvc.ParseInvInFGImportAsync(null, null, "SV-VG111,5,2026-04-01\nSV-VG111,3,2026-04-02");
            Assert.False(okDup);
            Assert.Equal("InvF_InventoryInFG_Import_DuplicatePartCode", errDup);

            var (okBadQty, _, errBadQty, _) = await sysSvc.ParseInvInFGImportAsync(null, null, "SV-VG111,0,2026-04-01");
            Assert.False(okBadQty);
            Assert.Equal("InvF_InventoryInFG_Import_QtyInvalid", errBadQty);

            var (okBadDate, _, errBadDate, _) = await sysSvc.ParseInvInFGImportAsync(null, null, "SV-VG111,5,not-a-date");
            Assert.False(okBadDate);
            Assert.Equal("InvF_InventoryInFG_Import_ProductionDateInvalid", errBadDate);

            using var badExtStream = new MemoryStream(Encoding.UTF8.GetBytes("abc"));
            var (okExt, _, errExt, _) = await sysSvc.ParseInvInFGImportAsync(badExtStream, "bad.pdf", null);
            Assert.False(okExt);
            Assert.Equal("InvF_InventoryInFG_Import_InvalidExtension", errExt);
        }
    }

    // =========================================================================
    // WAVE 6: Home/LoadDistrict & pi/ShowPopupKhuyenmai & Idempotent Restart
    // =========================================================================

    [Fact]
    public async Task Wave6_LoadDistrict_ShowPopupKhuyenmai_And_IdempotentRestart()
    {
        var (db, _, sysSvc, conn) = await NewSeededAsync(); using (conn)
        {
            // LoadDistrict exact == filter + FlagActive=1
            var provinces = await sysSvc.ListProvincesAsync();
            Assert.True(provinces.Count >= 5);

            var hnDistricts = await sysSvc.ListDistrictsAsync("HN");
            Assert.Equal(3, hnDistricts.Count);
            Assert.Empty(await sysSvc.ListDistrictsAsync("H%")); // exact == không leak wildcard

            var (okDist, _, _, savedDist) = await sysSvc.SaveDistrictAsync(new MstDistrictSaveReq
            {
                ProvinceCode = "HN", DistrictCode = "HBT", DistrictName = "Quận Hai Bà Trưng"
            }, "tester");
            Assert.True(okDist);
            Assert.Equal("HBT", savedDist!.DistrictCode);
            Assert.Equal(4, (await sysSvc.ListDistrictsAsync("HN")).Count);

            // ShowPopupKhuyenmai (Mst_NotifyForSearch)
            var activeNotis = await sysSvc.ListNotificationsAsync(activeOnly: true);
            Assert.Single(activeNotis);
            Assert.Equal("NOTI20260001", activeNotis[0].NotiFSNo);

            var (okNoti, _, _, savedNoti) = await sysSvc.SaveNotificationAsync(new MstNotifyForSearchSaveReq
            {
                NotiFSNo = "NOTI20260099",
                NotifyDesc = "Khuyến mãi Wave 6 Final",
                EffDateStart = "2026-04-01",
                EffDateEnd = "2026-12-31",
                FlagActive = "1"
            }, "tester");
            Assert.True(okNoti);
            Assert.Equal("NOTI20260099", savedNoti!.NotiFSNo);
            Assert.Equal(2, (await sysSvc.ListNotificationsAsync(activeOnly: true)).Count);

            // Restart idempotency: Seeder.SeedAsync chạy lại lần 2 không lỗi, không nhân đôi dữ liệu
            await Seeder.SeedAsync(db);
            Assert.Equal(3, await db.SysGroups.CountAsync(g => g.Code == "ADMIN" || g.Code == "KCS_SX" || g.Code == "DL_VIEW"));
            Assert.Equal(5, await db.MstProvinces.CountAsync());
        }
    }

    private static MemoryStream BuildSampleXlsxStream(string[][] rows)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            void AddEntry(string name, string content)
            {
                var e = zip.CreateEntry(name);
                using var w = new StreamWriter(e.Open(), Encoding.UTF8);
                w.Write(content);
            }

            AddEntry("[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            AddEntry("_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            AddEntry("xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            AddEntry("xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
            for (var r = 0; r < rows.Length; r++)
            {
                sb.Append($"<row r=\"{r + 1}\">");
                for (var c = 0; c < rows[r].Length; c++)
                {
                    var col = ((char)('A' + c)).ToString();
                    var val = System.Security.SecurityElement.Escape(rows[r][c]);
                    sb.Append($"<c r=\"{col}{r + 1}\" t=\"inlineStr\"><is><t>{val}</t></is></c>");
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            AddEntry("xl/worksheets/sheet1.xml", sb.ToString());
        }
        ms.Position = 0;
        return ms;
    }
}
