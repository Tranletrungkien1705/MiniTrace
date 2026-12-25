using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

/// <summary>Người dùng thường không tự nâng quyền hay đổi mật khẩu của người khác được.</summary>
public class UserAdminGuardTests
{
    [Theory]
    [InlineData("PUT", "/api/v1/sys-groups/ADMIN", "Thủ kho", 403)]
    [InlineData("PUT", "/api/v1/sys-groups/ADMIN", "Admin", 200)]
    [InlineData("POST", "/api/v1/sys-groups/ADMIN/users", "", 403)]
    [InlineData("GET", "/api/v1/sys-groups/ADMIN", "", 200)]
    [InlineData("POST", "/api/v1/sys-groups/ADMIN/users", "Admin", 200)]
    [InlineData("POST", "/api/v1/sys-groups/ADMIN/modules", "service", 403)]
    [InlineData("GET", "/api/v1/sys-users", "User", 403)]
    [InlineData("GET", "/api/v1/sys-users", "Admin", 200)]
    [InlineData("GET", "/api/v1/sys-groups/ADMIN/users", "User", 403)]
    public async Task ChiQuanTriVienDuocQuanLyTaiKhoan(string method, string path, string role, int status)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(role == "" ? [new Claim("sub", "u1")] : [new Claim("sub", "u1"), new Claim("role", role)], "Test"));
        await UserAdminGuard.Run(ctx, () => Task.CompletedTask);
        Assert.Equal(status, ctx.Response.StatusCode);
    }

    [Theory]
    [InlineData("role=service", 403)]
    [InlineData("role=VaiLa", 403)]
    [InlineData("sub=u1", 403)]
    [InlineData("role=Admin;tenant=CHUA-GAN", 403)]
    [InlineData("role=User", 200)]
    [InlineData("role=QL NCC", 200)]
    public async Task VaiLaVaNguoiChuaGan_KhongDungDuocApiNghiepVu(string claims, int status)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/v1/dashboard";
        ctx.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()), "thử"));
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).Select(p => new Claim(p[0], p[1])), "Test"));
        await AccessRules.Run(ctx, () => Task.CompletedTask);
        Assert.Equal(status, ctx.Response.StatusCode);
    }

    // Trợ lý không phải controller nhưng vẫn đọc và soạn dữ liệu theo vai.
    [Theory]
    [InlineData("role=service", 403)]
    [InlineData("role=Admin;tenant=CHUA-GAN", 403)]
    [InlineData("role=User", 200)]
    public async Task VaiLaVaNguoiChuaGan_KhongDungDuocTroLy(string claims, int status)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/v1/copilot/chat";
        ctx.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(), "thử"));
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims.Split(';').Select(p => p.Split('=')).Select(p => new Claim(p[0], p[1])), "Test"));
        await AccessRules.Run(ctx, () => Task.CompletedTask);
        Assert.Equal(status, ctx.Response.StatusCode);
    }
}
