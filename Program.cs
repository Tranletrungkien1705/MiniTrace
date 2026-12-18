using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniTrace.Data;
using MiniTrace.Endpoints;
using MiniTrace.Models;
using MiniTrace.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Auth;

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minitrace");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minitrace.db";
var usePostgres = DbUtil.IsPostgres(conn);
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (usePostgres) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<ITraceService, TraceService>();
builder.Services.AddScoped<IInventoryReportAndSerialService, InventoryReportAndSerialService>();
builder.Services.AddScoped<IMasterCatalogService, MasterCatalogService>();
builder.Services.AddScoped<ISystemAndGeoService, SystemAndGeoService>();
builder.Services.AddScoped<IMediaLibraryService, MediaLibraryService>();
builder.Services.AddScoped<IContactInquiryService, ContactInquiryService>();
builder.Services.AddScoped<IAccountAuthService, AccountAuthService>();
builder.Services.AddScoped<IBrandPinService, BrandPinService>();
builder.Services.AddScoped<ITraceExportService, TraceExportService>();
builder.Services.AddScoped<IAuditTrailService, AuditTrailService>();
builder.Services.AddScoped<IApprovalWorkflowEngine, ApprovalWorkflowEngine>();
builder.Services.AddScoped<ITraceClosingService, TraceClosingService>();
builder.Services.AddScoped<ILotGenealogyService, LotGenealogyService>();
builder.Services.AddSingleton(new LotGenealogyStore(usePostgres ? DbUtil.ToNpgsql(conn) : conn));
builder.Services.AddMiniTraceVinaPlatform(conn);
builder.Services.AddHttpClient();   // Ä‘á»“ng bá»™ danh má»¥c tá»« MiniPIM & MiniSSO OIDC
var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY");
if (string.IsNullOrWhiteSpace(ssoAuthority))
{
    if (builder.Environment.IsProduction())
        throw new InvalidOperationException("SSO_AUTHORITY is required in Production (no default MiniSSO host).");
    ssoAuthority = "http://localhost:5099";
}
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? string.Empty;
if (string.IsNullOrEmpty(ssoClientSecret))
    Log.Warning("SSO_CLIENT_SECRET chÆ°a Ä‘Æ°á»£c cáº¥u hĂ¬nh; Ä‘Äƒng nháº­p máº­t kháº©u legacy sáº½ khĂ´ng hoáº¡t Ä‘á»™ng.");
const string authPolicyScheme = "MiniTraceAuth";
builder.Services.AddAuthentication(o =>
{
    o.DefaultScheme = authPolicyScheme;
    o.DefaultAuthenticateScheme = authPolicyScheme;
    o.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddPolicyScheme(authPolicyScheme, "JWT Bearer or Signed TraceActor Cookie", o =>
{
    o.ForwardDefaultSelector = ctx =>
    {
        var authHeader = ctx.Request.Headers.Authorization.ToString();
        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            || (ctx.Request.Cookies.TryGetValue("vc_access_token", out var jwtCookie) && !string.IsNullOrWhiteSpace(jwtCookie)))
            return JwtBearerDefaults.AuthenticationScheme;

        if (ctx.Request.Cookies.TryGetValue(TraceActorAuth.CookieName, out var actorCookie) && !string.IsNullOrWhiteSpace(actorCookie))
            return TraceActorAuth.SchemeName;

        return JwtBearerDefaults.AuthenticationScheme;
    };
})
.AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
})
.AddScheme<AuthenticationSchemeOptions, TraceActorAuthenticationHandler>(TraceActorAuth.SchemeName, _ => { });
static bool IsPublicPath(PathString p) =>
    p.StartsWithSegments("/health") || p.StartsWithSegments("/healthz")
    || p.Equals("/api/v1/auth/me", StringComparison.OrdinalIgnoreCase)
    || p.Equals("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
    || p.Equals("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase)
    || p.StartsWithSegments("/api/auth")
    || p.StartsWithSegments("/api/trace") || p.StartsWithSegments("/api/lookup");

static HttpContext? ResolveHttpContext(object? resource) => resource switch
{
    HttpContext h => h,
    Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext f => f.HttpContext,
    _ => null
};

builder.Services.AddAuthorization(o =>
{
    // Máº·c Ä‘á»‹nh: báº¯t buá»™c Ä‘Äƒng nháº­p, trá»« cĂ¡c Ä‘Æ°á»ng dáº«n cĂ´ng khai (health, auth, tra cá»©u QR).
    var defaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAssertion(c =>
        {
            if (c.User.Identity?.IsAuthenticated == true) return true;
            var h = ResolveHttpContext(c.Resource);
            return h != null && IsPublicPath(h.Request.Path);
        }).Build();
    o.FallbackPolicy = defaultPolicy;
    o.AddPolicy("AuthOrApiKey", p => p.RequireAssertion(c =>
    {
        if (c.User.Identity?.IsAuthenticated == true) return true;
        var h = ResolveHttpContext(c.Resource);
        return h != null && h.Items.ContainsKey("ValidApiKeyOrg");
    }));
});
builder.Services.AddFleetObs();
builder.Services.AddCors(o => o.AddPolicy("MiniTraceCors", p => p
    .SetIsOriginAllowed(origin =>
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var u)) return false;
        return u.Host == "localhost" || u.Host == "127.0.0.1"
            || u.Host.EndsWith(".onrender.com", StringComparison.OrdinalIgnoreCase);
    })
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddControllers(o =>
{
    var policy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAssertion(c =>
        {
            if (c.User.Identity?.IsAuthenticated == true) return true;
            var h = ResolveHttpContext(c.Resource);
            return h != null && IsPublicPath(h.Request.Path);
        }).Build();
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(policy));
});
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

static async Task InitializeDatabaseAsync(IServiceProvider services, Microsoft.Extensions.Logging.ILogger logger)
{
    using var scope = services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    await services.GetRequiredService<MiniTrace.Endpoints.LotGenealogyStore>().EnsureInitializedAsync();
    logger.LogInformation("Khởi tạo cơ sở dữ liệu MiniTrace hoàn tất.");
}

if (usePostgres && !app.Environment.IsEnvironment("Testing"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    await InitializeDatabaseAsync(app.Services, app.Logger);
                    return;
                }
                catch (Exception ex)
                {
                    app.Logger.LogError(ex, "Lá»—i khi seed dá»¯ liá»‡u PostgreSQL trĂªn ná»n (láº§n {Attempt}/2).", attempt);
                    if (attempt < 2)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(3));
                    }
                }
            }
        });
    });
}
else
{
    await InitializeDatabaseAsync(app.Services, app.Logger);
}

app.UseForwardedHeaders();
app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minitrace");
app.UseCors("MiniTraceCors");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseVinaSsoSilentRefresh();
app.UseAuthentication();

// Nháº­n diá»‡n tenant qua X-Api-Key (header) hoáº·c cookie; cháº¡y TRÆ¯á»C UseAuthorization Ä‘á»ƒ policy ApiKey Ä‘á»c Ä‘Æ°á»£c.
app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/healthz"))
    {
        var headerKey = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
        var key = headerKey;
        if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
        if (!string.IsNullOrWhiteSpace(key))
        {
            using var lookup = app.Services.CreateScope();
            var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
            var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
            if (org != null)
            {
                ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
                if (!string.IsNullOrWhiteSpace(headerKey)) ctx.Items["ValidApiKeyOrg"] = org.Id;
            }
        }
    }
    await next();
});
app.UseAuthorization();

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minitrace",
    sub = u.FindFirst("sub")?.Value,
    name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value,
    tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
});

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/" + ctx.Request.QueryString.Value, permanent: true);
        return;
    }
    await next();
});
app.MapGet("/healthz", () => "ok").AllowAnonymous();
app.MapGet("/health", () => "ok").AllowAnonymous();

// API truy xuáº¥t cĂ´ng khai theo mĂ£ (ngÆ°á»i tiĂªu dĂ¹ng/á»©ng dá»¥ng)
app.MapGet("/api/trace", async (string code, ITraceService svc) =>
{
    var u = await svc.PublicUnifiedLookupAsync(code);
    if (u == null) return Results.NotFound(new { code, found = false });
    return Results.Ok(new
    {
        code = u.Code,
        sourceType = u.SourceType,
        product = u.ProductName,
        origin = u.Origin,
        manufacturer = u.Manufacturer,
        lot = u.LotNo,
        serialNo = u.SerialNo,
        boxNo = u.BoxNo,
        canNo = u.CanNo,
        palletSscc = u.PalletSSCC,
        flagRecall = u.FlagRecall,
        recallReason = u.RecallReason,
        stage = u.LastStageText,
        custodyVerification = u.CustodyVerification,
        events = u.Events.Select(e => new { stage = e.StageText, at = e.OccurredAt.ToString("yyyy-MM-dd HH:mm"), location = e.Location, actor = e.Actor, note = e.Note })
    });
}).AllowAnonymous();

// API tĂ­ch há»£p: MiniWMS ghi sá»• phiáº¿u kho â†’ ghi sá»± kiá»‡n truy xuáº¥t cho lĂ´ hĂ ng (mĂ£ lĂ´ = sá»‘ phiáº¿u).
app.MapPost("/api/ext/wh-event", async (WhEventDto dto, ITraceService svc, AppDbContext db, HttpContext ctx) =>
{
    if (string.IsNullOrWhiteSpace(dto.Product) || string.IsNullOrWhiteSpace(dto.LotNo))
        return Results.BadRequest(new { error = "Cáº§n Product vĂ  LotNo." });
    var name = dto.Product.Trim();
    var prod = await db.Products.FirstOrDefaultAsync(p => p.Name == name);
    if (prod == null)
    {
        await svc.CreateProductAsync(new Product { Name = name, Origin = dto.Location, Manufacturer = "MiniWMS" });
        prod = await db.Products.FirstOrDefaultAsync(p => p.Name == name);
    }
    var unit = await db.Units.Include(u => u.Events).FirstOrDefaultAsync(u => u.ProductId == prod!.Id && u.LotNo == dto.LotNo);
    var unitId = unit?.Id ?? await svc.CreateUnitAsync(prod!.Id, dto.LotNo.Trim());
    var (ok, msg) = await svc.AddEventAsync(unitId, (EventType)dto.Stage, dto.Location ?? "Kho", "MiniWMS", dto.Note);
    var u2 = await svc.GetUnitAsync(unitId);
    var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    return Results.Ok(new { code = u2!.Code, ok, msg, traceUrl = $"{baseUrl}/trace?code={u2.Code}" });
}).RequireAuthorization("AuthOrApiKey");

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cáº§n Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "trc_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization();

// Import sáº£n pháº©m truy xuáº¥t tá»« Mst_Part (dedupe theo Code)
app.MapPost("/api/import/products", async (List<ImportTraceProdDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "KhĂ´ng cĂ³ dá»¯ liá»‡u." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    var existCodes = db.Products.Where(p => p.OrgId == orgId).Select(p => p.Code).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Code)) { skipped++; continue; }
        if (existCodes.Contains(row.Code.Trim())) { skipped++; continue; }
        db.Products.Add(new Product { OrgId = orgId, Code = row.Code.Trim(), Name = row.Name?.Trim() ?? row.Code.Trim(), Origin = row.Origin, Manufacturer = row.Manufacturer });
        existCodes.Add(row.Code.Trim()); added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization("AuthOrApiKey");

// Import lĂ´ hĂ ng truy xuáº¥t (dedupe theo LotNo+ProductCode), tá»± thĂªm sá»± kiá»‡n Produced
app.MapPost("/api/import/units", async (List<ImportTraceUnitDto> rows, AppDbContext db, ITraceService svc, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "KhĂ´ng cĂ³ dá»¯ liá»‡u." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.LotNo) || string.IsNullOrWhiteSpace(row.ProductCode)) { skipped++; continue; }
        var prod = await db.Products.FirstOrDefaultAsync(p => p.OrgId == orgId && p.Code == row.ProductCode.Trim());
        if (prod == null) { skipped++; continue; }
        var alreadyExists = await db.Units.AnyAsync(u => u.ProductId == prod.Id && u.LotNo == row.LotNo.Trim());
        if (alreadyExists) { skipped++; continue; }
        var unitId = await svc.CreateUnitAsync(prod.Id, row.LotNo.Trim());
        var unit = await db.Units.FindAsync(unitId);
        if (unit != null) unit.OrgId = orgId;
        if (!string.IsNullOrWhiteSpace(row.Dealer))
            await svc.AddEventAsync(unitId, EventType.Received, row.Dealer, row.Dealer, null);
        await db.SaveChangesAsync();
        added++;
    }
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization("AuthOrApiKey");

app.UseVinaCorePlatform();
app.MapLotGenealogyEndpoints();
app.MapControllers();
app.MapFallbackToFile("index.html").AllowAnonymous();
app.Run();

record RegisterOrgDto(string Name);
record WhEventDto(string Product, string LotNo, int Stage, string? Location, string? Note);
record ImportTraceProdDto(string? Code, string? Name, string? Origin, string? Manufacturer);
record ImportTraceUnitDto(string? ProductCode, string? LotNo, string? Dealer);
