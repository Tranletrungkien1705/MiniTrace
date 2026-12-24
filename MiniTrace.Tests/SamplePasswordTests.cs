using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Services;
using VinaCore.Core.Security;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>Mật khẩu mẫu có chữ rõ trong mã nguồn: ở Production không đăng nhập và không đặt lại được, máy phát triển vẫn dùng để demo.</summary>
[Collection("VinaProcessEnvironment")] // đổi biến môi trường của cả tiến trình
public class SamplePasswordTests
{
    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public async Task MatKhauMau_ChiDungDuocOMayPhatTrien(string environment, bool allowed)
    {
        var old = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", environment);
        try
        {
            using var conn = new SqliteConnection("DataSource=:memory:");
            conn.Open();
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options, new TenantContext());
            await Seeder.SeedAsync(db);
            var user = await db.SysUsers.FirstAsync(u => u.Code == "admin");
            user.Password = VinaPasswordHash.HashPassword("Admin@123");
            await db.SaveChangesAsync();
            var hash = user.Password;
            var svc = new AccountAuthService(db);

            var login = await svc.AuthenticateAsync("admin", "Admin@123");
            Assert.Equal(allowed, login.Ok);
            if (!allowed) Assert.Equal(TenantContext.SamplePasswordLocked, login.Message);
            Assert.NotEqual(TenantContext.SamplePasswordLocked, (await svc.AuthenticateAsync("admin", "Kcs@123")).Message); // không khớp thì chỉ báo sai mật khẩu
            Assert.Equal(hash, (await db.SysUsers.AsNoTracking().FirstAsync(u => u.Code == "admin")).Password);
            Assert.Equal(allowed, (await svc.ChangePasswordAsync("kcs01", "Kcs@123", "Kcs@123")).Ok);
        }
        finally { Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", old); }
    }
}
