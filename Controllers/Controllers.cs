using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

public class HomeController(ISystemAndGeoService sysSvc) : Controller
{
    // SPA React (admin) trực tiếp ở "/" (không redirect /index.html). Trang tra cứu công khai /Trace (Razor) giữ nguyên cho người tiêu dùng.
    public IActionResult Index([FromServices] IWebHostEnvironment env)
        => PhysicalFile(Path.Combine(env.WebRootPath, "index.html"), "text/html; charset=utf-8");

    // Port 1:1 Views/Home/About.cshtml
    [HttpGet]
    public IActionResult About() => View();

    /// <summary>Port 1:1 Views/Home/Contact.cshtml — Thông tin liên hệ &amp; gửi yêu cầu hỗ trợ.</summary>
    [HttpGet]
    public async Task<IActionResult> Contact([FromServices] IContactInquiryService contactSvc)
    {
        ViewBag.Message = "Kênh tiếp nhận hỗ trợ doanh nghiệp & người tiêu dùng MiniTrace × iNOS InBrand.";
        ViewBag.Inquiries = await contactSvc.ListInquiriesAsync();
        return View();
    }

    /// <summary>Tiếp nhận yêu cầu hỗ trợ từ trang Contact.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(ContactInquiryReq req, [FromServices] IContactInquiryService contactSvc)
    {
        var (ok, msg, _) = await contactSvc.SubmitInquiryAsync(req, User?.Identity?.Name ?? "web");
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Contact));
    }

    // Port 1:1 Views/Home/LoadDistrict.cshtml (Mst_District theo Mst_Province)
    [HttpGet]
    public async Task<IActionResult> LoadDistrict(string? provincecode = null, bool partial = false)
    {
        var provinces = await sysSvc.ListProvincesAsync(activeOnly: true);
        var selectedProvince = !string.IsNullOrWhiteSpace(provincecode)
            ? provincecode.Trim()
            : (partial ? "" : (provinces.FirstOrDefault()?.ProvinceCode ?? ""));
        var districts = string.IsNullOrWhiteSpace(selectedProvince)
            ? []
            : await sysSvc.ListDistrictsAsync(selectedProvince, activeOnly: true);
        ViewBag.Provinces = provinces;
        ViewBag.ProvinceCode = selectedProvince;
        ViewBag.IsPartial = partial;
        return partial ? PartialView("LoadDistrict", districts) : View("LoadDistrict", districts);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LoadDistrict(string? provincecode = null)
    {
        var districts = string.IsNullOrWhiteSpace(provincecode)
            ? []
            : await sysSvc.ListDistrictsAsync(provincecode.Trim(), activeOnly: true);
        ViewBag.ProvinceCode = provincecode?.Trim() ?? "";
        ViewBag.IsPartial = true;
        return PartialView("LoadDistrict", districts);
    }
}

public class LegacyController(ITraceService svc) : Controller
{
    public async Task<IActionResult> Index() { ViewBag.Dash = await svc.DashboardAsync(); return View("~/Views/Home/Index.cshtml"); }
}

public class ProductController(ITraceService svc) : Controller
{
    public async Task<IActionResult> Index() => View(await svc.ProductsAsync());
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, string? code, string? origin, string? manufacturer)
    {
        if (string.IsNullOrWhiteSpace(name)) { TempData["Error"] = "Cần tên sản phẩm."; return RedirectToAction(nameof(Index)); }
        await svc.CreateProductAsync(new Product { Name = name.Trim(), Code = code ?? "", Origin = origin, Manufacturer = manufacturer });
        TempData["Success"] = "Đã thêm sản phẩm.";
        return RedirectToAction(nameof(Index));
    }
}

public class UnitController(ITraceService svc) : Controller
{
    public async Task<IActionResult> Index(string? q) { ViewBag.Q = q; ViewBag.Products = await svc.ProductsAsync(); return View(await svc.UnitsAsync(q)); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int productId, string lotNo)
    {
        if (productId <= 0) { TempData["Error"] = "Chọn sản phẩm."; return RedirectToAction(nameof(Index)); }
        var id = await svc.CreateUnitAsync(productId, lotNo ?? "");
        TempData["Success"] = "Đã tạo đơn vị truy xuất.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    public async Task<IActionResult> Detail(int id)
    {
        var u = await svc.GetUnitAsync(id);
        if (u == null) return NotFound();
        return View(u);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddEvent(int id, EventType type, string location, string actor, string? note)
    {
        var (ok, msg) = await svc.AddEventAsync(id, type, location ?? "", actor ?? "", note);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Detail), new { id });
    }
}

/// <summary>Trang truy xuất CÔNG KHAI (người tiêu dùng quét mã) — không cần đăng nhập, xuyên tenant.</summary>
public class TraceController(ITraceService svc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? code)
    {
        ViewBag.Samples = await svc.GetPublicSamplesAsync();
        if (string.IsNullOrWhiteSpace(code)) return View((UnifiedTraceResult?)null);
        ViewBag.Code = code.Trim();
        return View(await svc.PublicUnifiedLookupAsync(code));
    }
}

public class OrgController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var orgs = await db.Orgs.IgnoreQueryFilters().OrderBy(o => o.CreatedAt).ToListAsync();
        Request.Cookies.TryGetValue(TenantContext.CookieName, out var curKey);
        ViewBag.CurrentKey = curKey ?? TenantContext.DefaultApiKey;
        return View(orgs);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) { TempData["Error"] = "Cần tên tổ chức."; return RedirectToAction(nameof(Index)); }
        var org = new Org { Name = name.Trim(), ApiKey = "trc_" + Guid.NewGuid().ToString("N") };
        db.Orgs.Add(org); await db.SaveChangesAsync();
        SetCookies(org.ApiKey, org.Name);
        TempData["Success"] = $"Đã tạo & chuyển sang \"{org.Name}\".";
        return RedirectToAction("Index", "Home");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Switch(string apiKey)
    {
        var org = await db.Orgs.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.ApiKey == apiKey);
        if (org == null) { TempData["Error"] = "Không tìm thấy."; return RedirectToAction(nameof(Index)); }
        SetCookies(org.ApiKey, org.Name);
        return RedirectToAction("Index", "Home");
    }
    public IActionResult Reset()
    {
        Response.Cookies.Delete(TenantContext.CookieName); Response.Cookies.Delete("org_name");
        return RedirectToAction("Index", "Home");
    }
    private void SetCookies(string k, string n)
    {
        var o = new CookieOptions { IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(30) };
        Response.Cookies.Append(TenantContext.CookieName, k, o); Response.Cookies.Append("org_name", n, o);
    }
}
