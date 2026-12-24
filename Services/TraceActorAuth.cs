using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniTrace.Data;
using MiniTrace.Models;
using VinaCore.Core.Copilot;

namespace MiniTrace.Services;

/// <summary>
/// Signed HttpOnly actor session helper and role resolver for MiniTrace TraceCopilot & RBAC.
/// </summary>
public static class TraceActorAuth
{
    public const string SchemeName = "TraceActorCookie";
    public const string CookieName = "vc_trace_actor";

    public const string SecretName = "VINACORE_ACTOR_SECRET";
    public const string MissingKeyMessage = "Máy chủ chưa cấu hình khóa ký phiên. Quản trị viên cần đặt biến môi trường " + SecretName + ".";

    /// <summary>Khóa ký phiên; null khi máy chủ chưa cấu hình. Mã nguồn công khai nên khóa viết sẵn chỉ dùng khi phát triển.</summary>
    public static byte[]? ResolveKey(Func<string, string?> env)
    {
        var raw = env(SecretName);
        // Chuỗi kết nối chỉ thay được khóa khi có mật khẩu trong đó; đường dẫn tệp SQLite thì ai cũng đoán ra.
        if (string.IsNullOrWhiteSpace(raw))
            raw = new[] { env("CONNECTION_STRING"), env("DATABASE_URL") }.FirstOrDefault(s => s is not null && Regex.IsMatch(s, @"(password|pwd)\s*=\s*[^;\s]+|://[^:/@]+:[^@]+@", RegexOptions.IgnoreCase));
        if (string.IsNullOrWhiteSpace(raw) && string.Equals(env("ASPNETCORE_ENVIRONMENT") ?? env("DOTNET_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase))
            raw = "minitrace-development-only";
        return string.IsNullOrWhiteSpace(raw) ? null : SHA256.HashData(Encoding.UTF8.GetBytes($"MiniTrace|{raw}"));
    }

    private static byte[]? Key(HttpContext? http)
    {
        var key = ResolveKey(Environment.GetEnvironmentVariable);
        if (key is null)
            http?.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger(nameof(TraceActorAuth)).LogError("Từ chối phiên đăng nhập nội bộ: thiếu biến môi trường {Variable}.", SecretName);
        return key;
    }

    private sealed record SignedSessionPayload(
        string UserId,
        string? Email,
        string? FullName,
        string[] Roles,
        long ExpiresAtUnix);

    public static async Task<string[]> ResolveRolesForUserAsync(AppDbContext db, SysUser user, CancellationToken ct = default)
    {
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (user.SysAdmin || string.Equals(user.UserType, "ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            roles.Add("Admin");
            roles.Add("QA/QC");
            roles.Add("QL NCC");
        }

        var groups = await db.SysUserInGroups.AsNoTracking()
            .Where(g => g.UserCode == user.Code)
            .Select(g => g.GroupCode)
            .ToListAsync(ct);

        foreach (var g in groups)
        {
            if (g.Contains("ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("Admin");
                roles.Add("QA/QC");
                roles.Add("QL NCC");
            }
            else if (g.Contains("KCS", StringComparison.OrdinalIgnoreCase) || g.Contains("QA", StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("QA/QC");
            }
            else if (g.Contains("NCC", StringComparison.OrdinalIgnoreCase) || g.Contains("SUP", StringComparison.OrdinalIgnoreCase) || g.Contains("DL", StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("QL NCC");
            }
        }

        if (user.Code.StartsWith("kcs", StringComparison.OrdinalIgnoreCase))
        {
            roles.Add("QA/QC");
        }
        else if (user.Code.StartsWith("dl", StringComparison.OrdinalIgnoreCase) || user.Code.StartsWith("ncc", StringComparison.OrdinalIgnoreCase))
        {
            roles.Add("QL NCC");
        }

        if (roles.Count == 0)
        {
            roles.Add("QL NCC");
        }

        return roles.ToArray();
    }

    /// <summary>Trả về false, không cấp cookie, khi máy chủ chưa có khóa ký phiên.</summary>
    public static bool IssueCookie(HttpResponse response, string userId, string? email, string? fullName, IEnumerable<string> roles, bool rememberMe = true)
    {
        var key = Key(response.HttpContext);
        if (key is null) return false;

        var payload = new SignedSessionPayload(
            UserId: userId,
            Email: email,
            FullName: fullName,
            Roles: roles.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            ExpiresAtUnix: DateTimeOffset.UtcNow.Add(rememberMe ? TimeSpan.FromDays(14) : TimeSpan.FromHours(8)).ToUnixTimeSeconds());

        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        var b64 = Base64UrlEncode(jsonBytes);
        var sig = ComputeSignature(key, b64);

        response.Cookies.Append(CookieName, $"{b64}.{sig}", new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = rememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8)
        });
        return true;
    }

    public static void ClearCookie(HttpResponse response)
    {
        response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
    }

    public static CopilotActorContext ResolveActor(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            return VinaCopilotEndpoints.DefaultResolveActor(http, null);
        }

        if (http.Request.Cookies.TryGetValue(CookieName, out var rawToken) && TryVerifyToken(http, rawToken, out var parsed) && parsed is not null)
        {
            return new CopilotActorContext(
                UserId: parsed.UserId,
                Email: parsed.Email,
                FullName: parsed.FullName,
                Roles: parsed.Roles.Length > 0 ? parsed.Roles : ["QL NCC"],
                IpAddress: http.Connection.RemoteIpAddress?.ToString());
        }

        return new CopilotActorContext(
            UserId: "guest",
            Email: null,
            FullName: "Khách truy cập",
            Roles: ["Guest"],
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    }

    public static bool TryAuthenticatePrincipal(HttpRequest request, out ClaimsPrincipal? principal)
    {
        principal = null;
        if (!request.Cookies.TryGetValue(CookieName, out var rawToken) || !TryVerifyToken(request.HttpContext, rawToken, out var parsed) || parsed is null)
            return false;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, parsed.UserId),
            new("sub", parsed.UserId),
            new("preferred_username", parsed.UserId),
            new("name", string.IsNullOrWhiteSpace(parsed.FullName) ? parsed.UserId : parsed.FullName),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(parsed.FullName) ? parsed.UserId : parsed.FullName),
            new("auth_method", "local_cookie")
        };

        if (!string.IsNullOrWhiteSpace(parsed.Email))
        {
            claims.Add(new Claim("email", parsed.Email));
            claims.Add(new Claim(ClaimTypes.Email, parsed.Email));
        }

        foreach (var role in parsed.Roles.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            claims.Add(new Claim("role", role));
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var identity = new ClaimsIdentity(claims, SchemeName, "name", "role");
        principal = new ClaimsPrincipal(identity);
        return true;
    }

    private static bool TryVerifyToken(HttpContext http, string? rawToken, out SignedSessionPayload? payload)
    {
        payload = null;
        if (string.IsNullOrWhiteSpace(rawToken)) return false;

        var parts = rawToken.Split('.', 2);
        if (parts.Length != 2) return false;

        var key = Key(http);
        if (key is null) return false;
        var expectedSig = ComputeSignature(key, parts[0]);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(parts[1]), Encoding.ASCII.GetBytes(expectedSig)))
        {
            return false;
        }

        try
        {
            var json = Base64UrlDecode(parts[0]);
            var parsed = JsonSerializer.Deserialize<SignedSessionPayload>(json);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.UserId)) return false;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > parsed.ExpiresAtUnix) return false;
            payload = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ComputeSignature(byte[] key, string data)
    {
        using var hmac = new HMACSHA256(key);
        return Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string s)
    {
        var padded = s.Replace('-', '+').Replace('_', '/');
        var mod = padded.Length % 4;
        if (mod > 0) padded = padded.PadRight(padded.Length + (4 - mod), '=');
        return Convert.FromBase64String(padded);
    }
}

/// <summary>
/// ASP.NET Core authentication handler validating the HMAC-SHA256 signed <c>vc_trace_actor</c> cookie for local login sessions.
/// </summary>
public sealed class TraceActorAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.ContainsKey(TraceActorAuth.CookieName))
            return Task.FromResult(AuthenticateResult.NoResult());

        if (TraceActorAuth.TryAuthenticatePrincipal(Request, out var principal) && principal is not null)
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));

        return Task.FromResult(AuthenticateResult.Fail("Invalid or expired signed actor session cookie."));
    }
}
