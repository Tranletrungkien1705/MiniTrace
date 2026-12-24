using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>
/// Unit Tests Wave 7 (100% Coverage 2017.A.iNOS.InBrand):
/// - NetAdvImage/Pickup (IMediaLibraryService)
/// - Home/Contact (IContactInquiryService)
/// - Account/Login (IAccountAuthService)
/// - pi/Scripts (IBrandPinService)
/// - Rich Vietnamese Enterprise Seed Data counts &amp; 8-stage GS1 coverage.
/// </summary>
public class Wave7CompleteTests
{
    private static async Task<(AppDbContext db, SqliteConnection conn)> NewSeededDbAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        return (db, conn);
    }

    [Fact]
    public async Task Wave7_RichSeedCounts_And_All8Gs1Stages_And_Idempotent()
    {
        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            Assert.True(await db.Products.CountAsync() >= 12);
            var units = await db.Units.AsNoTracking().Include(u => u.Events).ToListAsync();
            Assert.True(units.Count >= 15);
            foreach (EventType stage in Enum.GetValues(typeof(EventType)))
                Assert.Contains(units, u => u.LastStage == stage);

            Assert.True(await db.InvBalanceSerials.CountAsync() >= 15);
            var docTotal = await db.InvInFGs.CountAsync() + await db.InvOutFGs.CountAsync();
            Assert.True(docTotal >= 8);
            var dealerAgentTotal = await db.MstDealers.CountAsync() + await db.MstAgents.CountAsync();
            Assert.True(dealerAgentTotal >= 8);

            // Chạy lại Seeder lần 2 không lỗi, không nhân đôi dữ liệu
            var prodBefore = await db.Products.CountAsync();
            var unitBefore = await db.Units.CountAsync();
            await Seeder.SeedAsync(db);
            Assert.Equal(prodBefore, await db.Products.CountAsync());
            Assert.Equal(unitBefore, await db.Units.CountAsync());
        }
    }

    [Fact]
    public async Task Wave7_NetAdvImage_Pickup_FolderAndFileCrud_AndGuards()
    {
        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            var svc = new MediaLibraryService(db);
            var folders = await svc.ListFoldersAsync();
            Assert.True(folders.Count >= 4);
            var root = Assert.Single(folders, f => f.IsRoot);

            // Guard: không cho xóa hoặc đổi tên thư mục gốc
            var (okRenRoot, _, _) = await svc.RenameFolderAsync(root.Id, "HackRoot", "tester");
            Assert.False(okRenRoot);
            var (okDelRoot, _) = await svc.DeleteFolderAsync(root.Id);
            Assert.False(okDelRoot);

            // Tạo, đổi tên, lưu ảnh, xóa ảnh, xóa thư mục
            var (okCr, _, created) = await svc.CreateFolderAsync(new MediaFolderSaveReq { FolderName = "Lô ảnh Q3", ParentFolderCode = "ROOT" }, "tester");
            Assert.True(okCr);
            Assert.NotNull(created);

            var (okBadExt, _, _) = await svc.SaveFileAsync(new MediaFileSaveReq { FolderCode = created!.FolderCode, FileName = "malware.exe", Url = "https://x/y.exe" }, "tester");
            Assert.False(okBadExt);

            var (okSave, _, savedFile) = await svc.SaveFileAsync(new MediaFileSaveReq { FolderCode = created.FolderCode, FileName = "tem-qr.png", Title = "Tem QR", Url = "data:image/png;base64,AAAA" }, "tester");
            Assert.True(okSave);
            Assert.Single(await svc.ListFilesAsync(created.FolderCode));

            var (okDelFolder, _) = await svc.DeleteFolderAsync(created.Id);
            Assert.True(okDelFolder);
            Assert.Empty(await svc.ListFilesAsync(created.FolderCode));
        }
    }

    [Fact]
    public async Task Wave7_HomeContact_SubmitAndList()
    {
        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            var svc = new ContactInquiryService(db);
            Assert.True((await svc.ListInquiriesAsync()).Count >= 3);

            var (okBad, _, _) = await svc.SubmitInquiryAsync(new ContactInquiryReq { FullName = "A", Email = "invalid", Subject = "S", Message = "M" }, "tester");
            Assert.False(okBad);

            var (ok, _, item) = await svc.SubmitInquiryAsync(new ContactInquiryReq
            {
                FullName = "Đỗ Văn Hùng", Email = "hung.dv@vinacore.vn", PhoneNo = "0912345678",
                Company = "Đại lý Hưng Yên", Subject = "Yêu cầu API Webhook", Message = "Cần cấu hình webhook đồng bộ MiniWMS."
            }, "tester");
            Assert.True(ok);
            Assert.NotNull(item);
            Assert.StartsWith("CSKH-", item!.TicketNo);
        }
    }

    [Fact]
    public async Task Wave7_AccountLogin_Authenticate_AndChangePassword()
    {
        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            var svc = new AccountAuthService(db);

            // Provision test-only hashed password on isolated in-memory test DB (Seeder leaves prod passwords blank/random)
            var seededAdmin = await db.SysUsers.FirstAsync(u => u.Code == "admin");
            seededAdmin.Password = VinaCore.Core.Security.VinaPasswordHash.HashPassword("Quan-tri-Trace-9");
            await db.SaveChangesAsync();

            var (okBad, _, _) = await svc.AuthenticateAsync("admin", "WrongPass");
            Assert.False(okBad);

            var (okInactive, _, _) = await svc.AuthenticateAsync("dlhn01", "User@123");
            Assert.False(okInactive);

            var (okAdmin, _, user) = await svc.AuthenticateAsync("admin", "Quan-tri-Trace-9");
            Assert.True(okAdmin);
            Assert.Equal("HUNGYEN", user!.DLCode);

            var (okChg, _) = await svc.ChangePasswordAsync("kcs01", "NewKcs@999", "NewKcs@999");
            Assert.True(okChg);
            var (okNewLogin, _, _) = await svc.AuthenticateAsync("kcs01", "NewKcs@999");
            Assert.True(okNewLogin);
        }
    }

    [Fact]
    public async Task Wave7_BrandPinScripts_CheckAndActivateWarranty()
    {
        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            var svc = new BrandPinService(db);

            // Sai mã PIN
            var badCheck = await svc.CheckPinAsync($"{InvConst.PrefixSerial}VGC20260003", "WRONGPIN");
            Assert.False(badCheck.Success);

            // Đúng mã PIN (chưa kích hoạt)
            var okCheck = await svc.CheckPinAsync("VGC20260003", "SEC20260003");
            Assert.True(okCheck.Success);
            Assert.Equal("", okCheck.WarrantyDateStart);
            Assert.Equal("1", okCheck.FlagPromotion);

            // Guard số điện thoại sai
            var badPhone = await svc.ActivatePinAsync(new ActivatePinReq
            {
                SerialOrCode = "VGC20260003", Pin = "SEC20260003", CustomerName = "Khách Test", CustomerPhoneNo = "12345"
            });
            Assert.False(badPhone.Success);

            // Kích hoạt hợp lệ
            var okAct = await svc.ActivatePinAsync(new ActivatePinReq
            {
                SerialOrCode = "VGC20260003", Pin = "SEC20260003",
                CustomerName = "Lê Thị Lan", CustomerPhoneNo = "0912345678", CustomerAddress = "Hà Nội",
                UTCOffset = "+07.00", MapLatitude = "21.0285", MapLongitude = "105.8542"
            });
            Assert.True(okAct.Success);
            Assert.NotNull(okAct.Log);
            Assert.Equal(InvConst.ClientPrizeStampStatus.Success, okAct.PrizeStampStatus);
            var updatedSerial = await db.InvBalanceSerials.FirstAsync(s => s.SerialNo_Actual == $"{InvConst.PrefixSerial}VGC20260003");
            Assert.False(string.IsNullOrWhiteSpace(updatedSerial.WarrantyDateStart));
        }
    }

    [Fact]
    public async Task KhongConDangNhapBangMaBamVietSan_ChiTheoCoSoDuLieu()
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
        Assert.DoesNotContain(typeof(AccountAuthService).GetFields(all), f => f.FieldType == typeof(VinaCore.Core.Security.VinaGlobalAdminRoster));

        var (db, conn) = await NewSeededDbAsync();
        using (conn)
        {
            var admin = await db.SysUsers.FirstAsync(u => u.Code == "admin");
            admin.Password = VinaCore.Core.Security.VinaPasswordHash.HashPassword("Mat-khau-da-doi-9");
            admin.Lockout = true;
            admin.SysAdmin = false;
            var kcs = await db.SysUsers.FirstAsync(u => u.Code == "kcs01");
            kcs.Password = "chu-ro-ban-cu-9";
            await db.SaveChangesAsync();
            var hash = admin.Password;

            await Seeder.SeedAsync(db); // khởi động lại
            db.ChangeTracker.Clear();
            var after = await db.SysUsers.FirstAsync(u => u.Code == "admin");
            Assert.Equal((hash, true, false), (after.Password, after.Lockout, after.SysAdmin));

            var svc = new AccountAuthService(db);
            Assert.False((await svc.AuthenticateAsync("admin", "Mat-khau-da-doi-9")).Ok);
            Assert.True((await svc.AuthenticateAsync("kcs01", "chu-ro-ban-cu-9")).Ok);
            Assert.StartsWith(VinaCore.Core.Security.VinaPasswordHash.SchemePrefix, (await db.SysUsers.AsNoTracking().FirstAsync(u => u.Code == "kcs01")).Password);
            Assert.True((await svc.AuthenticateAsync("kcs01", "chu-ro-ban-cu-9")).Ok);
        }
    }
}
