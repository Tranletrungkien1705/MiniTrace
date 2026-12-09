using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniTrace.Data;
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
builder.Services.AddScoped<ITraceClosingService, TraceClosingService>();
builder.Services.AddMiniTraceVinaPlatform(conn);
builder.Services.AddHttpClient();   // đồng bộ danh mục từ MiniPIM & MiniSSO OIDC
var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "service-secret-demo";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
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
});
builder.Services.AddAuthorization();
builder.Services.AddFleetObs();
builder.Services.AddControllers();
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
                    app.Logger.LogError(ex, "Lỗi khi seed dữ liệu PostgreSQL trên nền (lần {Attempt}/2).", attempt);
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
app.UseAuthentication();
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
    if (!ctx.Request.Path.StartsWithSegments("/healthz"))
    {
        var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
        if (!string.IsNullOrWhiteSpace(key))
        {
            using var lookup = app.Services.CreateScope();
            var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
            var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
            if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
        }
    }
    await next();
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
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/healthz", () => "ok");

// API truy xuất công khai theo mã (người tiêu dùng/ứng dụng)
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
});

// API tích hợp: MiniWMS ghi sổ phiếu kho → ghi sự kiện truy xuất cho lô hàng (mã lô = số phiếu).
app.MapPost("/api/ext/wh-event", async (WhEventDto dto, ITraceService svc, AppDbContext db, HttpContext ctx) =>
{
    if (string.IsNullOrWhiteSpace(dto.Product) || string.IsNullOrWhiteSpace(dto.LotNo))
        return Results.BadRequest(new { error = "Cần Product và LotNo." });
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
});

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "trc_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
});

// Import sản phẩm truy xuất từ Mst_Part (dedupe theo Code)
app.MapPost("/api/import/products", async (List<ImportTraceProdDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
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
});

// Import lô hàng truy xuất (dedupe theo LotNo+ProductCode), tự thêm sự kiện Produced
app.MapPost("/api/import/units", async (List<ImportTraceUnitDto> rows, AppDbContext db, ITraceService svc, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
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
});

app.UseVinaCorePlatform();
app.MapControllers();
app.MapFallbackToFile("index.html");
app.Run();

record RegisterOrgDto(string Name);
record WhEventDto(string Product, string LotNo, int Stage, string? Location, string? Note);
record ImportTraceProdDto(string? Code, string? Name, string? Origin, string? Manufacturer);
record ImportTraceUnitDto(string? ProductCode, string? LotNo, string? Dealer);
