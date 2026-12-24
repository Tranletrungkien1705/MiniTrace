using System.Security.Claims;

namespace MiniTrace.Services;

/// <summary>Quản lý tài khoản, nhóm quyền và đặt lại mật khẩu của người khác: chỉ quản trị viên. Ai tự đổi mật khẩu phải nhập mật khẩu cũ nên không bị chặn.</summary>
public static class UserAdminGuard
{
    private static readonly string[] Lists = ["sys-users", "sys-groups", "sys-group", "sys-access", "rptsv-sys-users", "rptsv-sys-groups", "rptsv-sys-access"];
    private static readonly string[] Password = ["/users/change-password", "/sys-users/change-password", "/account/reset", "/register/reset-password", "/password-resets", "/account/forget", "/register/forget-password", "/account/complete-reset"];
    private static readonly string[] Self = [];

    public static bool RequiresAdmin(string method, string? path)
    {
        path = (path ?? "").TrimEnd('/');
        if (Self.Any(p => path.EndsWith(p, StringComparison.OrdinalIgnoreCase))) return false;
        if (Password.Any(p => path.EndsWith(p, StringComparison.OrdinalIgnoreCase))) return true;
        // Danh sách tài khoản cũng chỉ quản trị xem; nhóm quyền thì ai cũng xem được tên nhóm.
        if (path.Contains("/sys-users", StringComparison.OrdinalIgnoreCase) || (path.Contains("/sys-groups/", StringComparison.OrdinalIgnoreCase) && path.EndsWith("/users", StringComparison.OrdinalIgnoreCase))) return true;
        return !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method)
            && path.Split('/').Any(s => Lists.Contains(s, StringComparer.OrdinalIgnoreCase));
    }

    public static bool IsAdmin(ClaimsPrincipal user) =>
        user.Claims.Any(c => (c.Type is "role" or ClaimTypes.Role) && (c.Value.ToUpperInvariant() is "ADMIN" or "SUPERADMIN"));

    public static async Task Run(HttpContext ctx, Func<Task> next)
    {
        if (RequiresAdmin(ctx.Request.Method, ctx.Request.Path.Value) && ctx.User.Identity?.IsAuthenticated == true && !IsAdmin(ctx.User))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "Chỉ quản trị viên được quản lý tài khoản, nhóm quyền và đặt lại mật khẩu của người khác." });
            return;
        }
        await next();
    }
}
