using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>EF dựng model một lần rồi dùng chung: bộ lọc tổ chức của mọi bảng phải theo tổ chức của từng yêu cầu.</summary>
public class OrgFilterTests
{
    [Fact]
    public void EveryFilteredTable_FollowsTheCurrentOrg()
    {
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=:memory:").Options;
        using (var first = new AppDbContext(opt, new TenantContext())) _ = first.Model;   // tổ chức mặc định dựng model trước, như khi khởi động

        var other = Guid.NewGuid();
        using var db = new AppDbContext(opt, new TenantContext { OrgId = other });
        var query = typeof(OrgFilterTests).GetMethod(nameof(Sql), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var types = db.Model.GetEntityTypes().Where(t => t.GetQueryFilter() is not null).Select(t => t.ClrType).ToList();
        var wrong = types.Where(t => !((string)query.MakeGenericMethod(t).Invoke(null, [db])!).Contains(other.ToString(), StringComparison.OrdinalIgnoreCase))
            .Select(t => t.Name).ToList();

        Assert.NotEmpty(types);
        Assert.True(wrong.Count == 0, $"{wrong.Count}/{types.Count} bảng lọc sai tổ chức: {string.Join(", ", wrong)}");
    }

    private static string Sql<T>(AppDbContext db) where T : class => db.Set<T>().ToQueryString();
}
