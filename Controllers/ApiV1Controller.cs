using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;

namespace MiniTrace.Controllers;

/// <summary>
/// API JSON cho SPA React & tích hợp 1:1 iNOS.InBrand.
/// DTO phẳng, POST/PUT lưu đủ cột & GET projection trả đủ cột (chống lỗi câm §12).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1Controller(
    ITraceService svc,
    IInventoryReportAndSerialService invSvc,
    IMasterCatalogService catSvc,
    ISystemAndGeoService sysSvc,
    AppDbContext db,
    ICache cache,
    ITenantContext tenant) : ControllerBase
{
    /// <summary>Người thực hiện lấy từ phiên đăng nhập; tên tự khai chỉ dùng cho lời gọi máy với máy không có phiên.</summary>
    private string Who(string? declared) => User?.Identity is { IsAuthenticated: true, Name: { Length: > 0 } name } ? name : declared ?? "api";

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var key = $"trace:dash:{tenant.OrgId}";
        var hit = await cache.GetAsync<DashDto>(key);
        if (hit != null) { Response.Headers["X-Cache"] = "HIT"; return Ok(hit); }
        var d = await svc.DashboardAsync();
        var dto = new DashDto(d.Products, d.Units, d.Events, d.Completed,
            d.ByStage.Select(s => new ByStageDto((int)s.Stage, Ui.Stage(s.Stage).text, s.Count)).ToList());
        await cache.SetAsync(key, dto, TimeSpan.FromSeconds(30));
        Response.Headers["X-Cache"] = "MISS";
        return Ok(dto);
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products()
        => Ok((await svc.ProductsAsync()).Select(p => new { p.Id, p.Code, p.Name, p.Origin, p.Manufacturer }));

    /// <summary>Đồng bộ danh mục sản phẩm từ MiniPIM (nguồn master data) — upsert theo mã.</summary>
    [HttpPost("products/import-pim")]
    public async Task<IActionResult> ImportFromPim()
    {
        try
        {
            var (added, updated, total) = await svc.ImportFromPimAsync();
            return Ok(new { ok = true, added, updated, total, msg = $"Đồng bộ từ PIM: +{added} mới, {updated} cập nhật ({total} SP)." });
        }
        catch (Exception ex) { return BadRequest(new { ok = false, error = "Không kết nối được MiniPIM: " + ex.Message }); }
    }

    [HttpPost("products")]
    public async Task<IActionResult> CreateProduct([FromBody] ProductReq r)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return BadRequest(new { error = "Cần tên sản phẩm." });
        var id = await svc.CreateProductAsync(new Product { Name = r.Name.Trim(), Code = r.Code ?? "", Origin = r.Origin, Manufacturer = r.Manufacturer });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { id });
    }

    [HttpPut("products/{id:int}")]
    public async Task<IActionResult> UpdateProduct(int id, [FromBody] ProductReq r)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return BadRequest(new { error = "Cần tên sản phẩm." });
        var (ok, msg) = await svc.UpdateProductAsync(id, new Product { Name = r.Name.Trim(), Code = r.Code ?? "", Origin = r.Origin, Manufacturer = r.Manufacturer });
        if (!ok) return NotFound(new { error = msg });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok, msg });
    }

    [HttpDelete("products/{id:int}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var (ok, msg) = await svc.DeleteProductAsync(id);
        if (!ok) return BadRequest(new { ok, error = msg });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok, msg });
    }

    [HttpGet("units")]
    public async Task<IActionResult> Units([FromQuery] string? q)
        => Ok((await svc.UnitsAsync(q)).Select(u => new
        {
            u.Id, u.Code, u.ProductId, productCode = u.Product?.Code, product = u.Product?.Name, u.LotNo, u.CreatedAt,
            u.FlagRecall, u.RecallReason, u.RecalledAt, u.RecalledBy,
            events = u.Events.Count,
            lastStageIndex = u.LastStage == null ? (int?)null : (int)u.LastStage.Value,
            lastStage = u.LastStage == null ? null : Ui.Stage(u.LastStage.Value).text
        }));

    [HttpGet("units/{id:int}")]
    public async Task<IActionResult> Unit(int id)
    {
        var u = await svc.GetUnitAsync(id);
        return u == null ? NotFound(new { error = "Không tìm thấy." }) : Ok(ToUnitDto(u));
    }

    [HttpPost("units")]
    public async Task<IActionResult> CreateUnit([FromBody] UnitReq r)
    {
        if (r.ProductId <= 0) return BadRequest(new { error = "Cần chọn sản phẩm." });
        var id = await svc.CreateUnitAsync(r.ProductId, r.LotNo ?? "");
        if (r.Events is { Count: > 0 })
        {
            foreach (var ev in r.Events.OrderBy(e => e.Type))
            {
                if (ev.Type == (int)EventType.Produced) continue;
                var (okEv, msgEv) = await svc.AddEventAsync(id, (EventType)ev.Type, ev.Location ?? "", ev.Actor ?? "", ev.Note);
                if (!okEv) return BadRequest(new { error = msgEv });
            }
        }
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        var created = await svc.GetUnitAsync(id);
        return Ok(new { id, code = created?.Code, lotNo = created?.LotNo });
    }

    /// <summary>Sinh hàng loạt đơn vị/lô truy xuất (batch serial/lot generation) kèm chuỗi sự kiện khởi tạo.</summary>
    [HttpPost("units/batch")]
    public async Task<IActionResult> CreateUnitsBatch([FromBody] BatchUnitsReq r)
    {
        if (r.ProductId <= 0) return BadRequest(new { error = "Cần chọn sản phẩm." });
        var count = Math.Clamp(r.Count, 1, 100);
        var startNo = Math.Max(1, r.StartNo);
        var prefix = string.IsNullOrWhiteSpace(r.LotPrefix) ? $"L{DateTime.Now:yyyyMMdd}-" : r.LotPrefix.Trim();
        var created = new List<object>();
        for (var i = 0; i < count; i++)
        {
            var lotNo = $"{prefix}{startNo + i:D3}";
            var id = await svc.CreateUnitAsync(r.ProductId, lotNo);
            if (r.Events is { Count: > 0 })
            {
                foreach (var ev in r.Events.OrderBy(e => e.Type))
                {
                    if (ev.Type == (int)EventType.Produced) continue;
                    await svc.AddEventAsync(id, (EventType)ev.Type, ev.Location ?? "", ev.Actor ?? "", ev.Note);
                }
            }
            var u = await svc.GetUnitAsync(id);
            if (u != null) created.Add(new { u.Id, u.Code, u.LotNo, events = u.Events.Count });
        }
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok = true, count = created.Count, items = created });
    }

    [HttpPost("units/{id:int}/events")]
    public async Task<IActionResult> AddEvent(int id, [FromBody] EventReq r)
    {
        var (ok, msg) = await svc.AddEventAsync(id, (EventType)r.Type, r.Location ?? "", r.Actor ?? "", r.Note);
        if (!ok) return BadRequest(new { ok, error = msg });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok, msg });
    }

    /// <summary>Ghi nhiều sự kiện nối tiếp cho một đơn vị truy xuất.</summary>
    [HttpPost("units/{id:int}/events/batch")]
    public async Task<IActionResult> AddEventsBatch(int id, [FromBody] BatchEventsReq r)
    {
        if (r.Events == null || r.Events.Count == 0)
            return BadRequest(new { ok = false, error = "Cần ít nhất 1 sự kiện." });
        var messages = new List<string>();
        foreach (var ev in r.Events.OrderBy(e => e.Type))
        {
            var (ok, msg) = await svc.AddEventAsync(id, (EventType)ev.Type, ev.Location ?? "", ev.Actor ?? "", ev.Note);
            if (!ok) return BadRequest(new { ok = false, error = msg });
            messages.Add(msg);
        }
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        var u = await svc.GetUnitAsync(id);
        return Ok(new { ok = true, msg = $"Đã ghi {messages.Count} sự kiện.", unit = u == null ? null : ToUnitDto(u) });
    }

    [HttpPost("units/{id:int}/recall")]
    public async Task<IActionResult> ToggleUnitRecall(int id, [FromBody] RecallReq r)
    {
        var recall = r.FlagRecall == "1" || string.Equals(r.FlagRecall, "true", StringComparison.OrdinalIgnoreCase);
        var (ok, msg, u) = await svc.SetUnitRecallAsync(id, recall, r.RecallReason, Who(r.Actor));
        if (!ok || u == null) return NotFound(new { ok, error = msg });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok, msg, unit = ToUnitDto(u) });
    }

    [HttpPost("serial-balance/{id:int}/recall")]
    public async Task<IActionResult> ToggleSerialRecall(int id, [FromBody] RecallReq r)
    {
        var recall = r.FlagRecall == "1" || string.Equals(r.FlagRecall, "true", StringComparison.OrdinalIgnoreCase);
        var (ok, msg, s) = await svc.SetSerialRecallAsync(id, recall, r.RecallReason, Who(r.Actor));
        if (!ok || s == null) return NotFound(new { ok, error = msg });
        return Ok(new { ok, msg, serial = ToSerialDto(s) });
    }

    [AllowAnonymous]
    [HttpGet("trace/samples")]
    public async Task<IActionResult> TraceSamples()
        => Ok(await svc.GetPublicSamplesAsync());

    [AllowAnonymous]
    [HttpGet("trace")]
    public Task<IActionResult> TraceQuery([FromQuery] string code) => Trace(code);

    // Tra cứu công khai xuyên tenant theo mã đơn vị, serial, hộp hoặc thùng.
    [AllowAnonymous]
    [HttpGet("trace/{*code}")]
    public async Task<IActionResult> Trace(string code)
    {
        var decoded = Uri.UnescapeDataString(code ?? "");
        var u = await svc.PublicUnifiedLookupAsync(decoded);
        if (u == null) return NotFound(new { error = "Không tìm thấy mã truy xuất." });
        return Ok(new
        {
            sourceType = u.SourceType,
            unitId = u.UnitId,
            serialId = u.SerialId,
            code = u.Code,
            product = u.ProductName,
            gtin = u.GtinCode,
            partCode = u.PartCode,
            origin = u.Origin,
            manufacturer = u.Manufacturer,
            lotNo = u.LotNo,
            serialNo = u.SerialNo,
            boxNo = u.BoxNo,
            canNo = u.CanNo,
            palletSscc = u.PalletSSCC,
            invCode = u.InvCode,
            invName = u.InvName,
            agentCode = u.AgentCode,
            agentName = u.AgentName,
            warrantyDateStart = u.WarrantyDateStart,
            productionDate = u.ProductionDate,
            packageDate = u.PackageDate,
            partStyle = u.PartStyle,
            mnfStandard = u.MnfStandard,
            partComponents = u.PartComponents,
            instructionForUse = u.InstructionForUse,
            partStorage = u.PartStorage,
            warrantyType = u.WarrantyType,
            partIntroduction = u.PartIntroduction,
            imageUrl = u.ImageUrl,
            flagRecall = u.FlagRecall,
            recallReason = u.RecallReason,
            recalledAt = u.RecalledAt,
            recalledBy = u.RecalledBy,
            lastStageIndex = u.LastStageIndex,
            lastStage = u.LastStageText,
            journey = u.Events.Select(e => new { stageIndex = e.Stage, stage = e.StageText, css = e.Css, location = e.Location, actor = e.Actor, occurredAt = e.OccurredAt, note = e.Note }),
            promotions = u.Promotions,
            custodyVerification = u.CustodyVerification
        });
    }

    // ===== GS1/EPCIS PALLET SSCC-18, RECALL IMPACT SIMULATION & BI REPORT =====
    [HttpGet("pallets")]
    public async Task<IActionResult> ListPallets([FromQuery] string? q = null)
        => Ok(await svc.ListPalletsAsync(q));

    [HttpGet("pallets/{sscc}")]
    public async Task<IActionResult> GetPalletTree(string sscc)
    {
        var tree = await svc.GetPalletTreeAsync(sscc);
        return tree == null ? NotFound(new { error = $"Không tìm thấy Pallet SSCC '{sscc}'." }) : Ok(tree);
    }

    [HttpPost("pallets/pack")]
    public async Task<IActionResult> PackPallet([FromBody] PackPalletReq req)
    {
        var (ok, msg, pallet, count) = await svc.PackPalletAsync(req);
        if (!ok) return BadRequest(new { ok = false, error = msg });
        return Ok(new { ok = true, msg, count, pallet });
    }

    [HttpPost("pallets/{sscc}/unpack")]
    public async Task<IActionResult> UnpackPallet(string sscc, [FromBody] UnpackPalletReq req)
    {
        var (ok, msg, pallet, count) = await svc.UnpackPalletAsync(sscc, req);
        if (!ok) return BadRequest(new { ok = false, error = msg });
        return Ok(new { ok = true, msg, count, pallet });
    }

    [HttpGet("recalls/impact-trace")]
    public async Task<IActionResult> SimulateRecallImpactGet([FromQuery] string? query = null)
        => Ok(await svc.SimulateRecallImpactAsync(query ?? ""));

    [HttpPost("recalls/impact-trace")]
    public async Task<IActionResult> SimulateRecallImpact([FromQuery] string? query = null, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RecallImpactReq? req = null)
    {
        var q = !string.IsNullOrWhiteSpace(req?.Query) ? req!.Query! : (query ?? "");
        return Ok(await svc.SimulateRecallImpactAsync(q));
    }

    [HttpPost("recalls/cascade-execute")]
    public async Task<IActionResult> ExecuteCascadeRecall([FromBody] CascadeRecallReq req)
    {
        var (ok, msg, uCnt, sCnt, pCnt) = await svc.ExecuteCascadeRecallAsync(req);
        if (!ok) return BadRequest(new { ok = false, error = msg });
        await cache.RemoveByPrefixAsync($"trace:dash:{tenant.OrgId}");
        return Ok(new { ok = true, msg, updatedUnits = uCnt, updatedSerials = sCnt, updatedPallets = pCnt });
    }

    [HttpGet("reports/traceability-bi")]
    public async Task<IActionResult> GetTraceabilityBiReport()
        => Ok(await svc.GetTraceabilityBiReportAsync());

    private static object ToUnitDto(TraceUnit u) => new
    {
        u.Id, u.Code, product = u.Product?.Name, productCode = u.Product?.Code, origin = u.Product?.Origin, manufacturer = u.Product?.Manufacturer, u.LotNo, u.CreatedAt,
        u.FlagRecall, u.RecallReason, u.RecalledAt, u.RecalledBy,
        lastStage = u.LastStage == null ? (int?)null : (int)u.LastStage.Value,
        events = u.Events.OrderBy(e => e.OccurredAt).Select(e => new { stage = (int)e.Type, stageText = Ui.Stage(e.Type).text, css = Ui.Stage(e.Type).css, e.Location, e.Actor, e.OccurredAt, e.Note })
    };

    // =========================================================================
    // WAVE 1 — PORT 1:1 5 MÀN HÌNH BÁO CÁO TỒN KHO & SERIAL/THÙNG/HỘP (iNOS.InBrand)
    // =========================================================================

    /// <summary>1. Báo cáo xuất kho tổng hợp (port 1:1 RptInvFInventoryOutFGSum.cshtml).</summary>
    [HttpGet("reports/inv-out-fg-sum")]
    public async Task<IActionResult> RptInvFInventoryOutFGSum(
        [FromQuery] string? partCode, [FromQuery] string? agentCode, [FromQuery] string? fromDate, [FromQuery] string? toDate)
    {
        var rows = await invSvc.GetRptInvFInventoryOutFGSumAsync(partCode, agentCode, fromDate, toDate);
        return Ok(new
        {
            count = rows.Count,
            totalQtyOut = rows.Sum(r => r.TotalQtyOut),
            items = rows.Select(r => new
            {
                r.InvCode, r.DLCode, r.AgentCode, r.AgentName, r.PartCode, r.PartName,
                r.TotalQtyOut, r.CreateDTimeSvFrom, r.CreateDTimeSvTo
            })
        });
    }

    /// <summary>2. Báo cáo xuất - nhập - tồn theo tháng (port 1:1 RptInvInventoryBalanceMonth.cshtml).</summary>
    [HttpGet("reports/inv-balance-month")]
    public async Task<IActionResult> RptInvInventoryBalanceMonth([FromQuery] string? fmonth, [FromQuery] string? tmonth)
    {
        var rows = await invSvc.GetRptInvInventoryBalanceMonthAsync(fmonth, tmonth);
        return Ok(new
        {
            count = rows.Count,
            totalTonDau = rows.Sum(r => r.TotalQtyInvBegin),
            totalSLNhap = rows.Sum(r => r.TotalQtyIn),
            totalSLXuat = rows.Sum(r => r.TotalQtyOut),
            totalTonCuoi = rows.Sum(r => r.TotalQtyInvEnd),
            items = rows.Select(r => new
            {
                r.InvCode, r.PartCode, r.PartName, r.PartType, r.PartTypeName,
                r.TotalQtyInvBegin, r.TotalQtyIn, r.TotalQtyOut, r.TotalQtyInvEnd,
                r.StrInvBalMonthFrom, r.StrInvBalMonthTo
            })
        });
    }

    /// <summary>3. Báo cáo nhập kho tổng hợp (port 1:1 RptInvFInventoryInFGSum.cshtml).</summary>
    [HttpGet("reports/inv-in-fg-sum")]
    public async Task<IActionResult> RptInvFInventoryInFGSum(
        [FromQuery] string? partCode, [FromQuery] string? fromDate, [FromQuery] string? toDate)
    {
        var rows = await invSvc.GetRptInvFInventoryInFGSumAsync(partCode, fromDate, toDate);
        return Ok(new
        {
            count = rows.Count,
            totalQtyIn = rows.Sum(r => r.TotalQtyIn),
            items = rows.Select(r => new
            {
                r.InvCode, r.DLCode, r.PartCode, r.PartName,
                r.TotalQtyIn, r.CreateDTimeSvFrom, r.CreateDTimeSvTo
            })
        });
    }

    /// <summary>Tạo phiếu nhập kho thành phẩm (InvF_InventoryInFG + InvF_InventoryInFGDtl) — nối SaveInvInFGAsync &amp; ApproveInvInFGAsync chuẩn 2 lớp tồn kho.</summary>
    [HttpPost("inv/in-fg")]
    public async Task<IActionResult> CreateInvInFG([FromBody] CreateInvInFGReq r)
    {
        var details = (r.Details != null && r.Details.Count > 0)
            ? r.Details
            : (!string.IsNullOrWhiteSpace(r.PartCode)
                ? [new InvFInventoryInFGDtlRowVm { PartCode = r.PartCode, Qty = r.Qty, ProductionDate = r.ProductionDate ?? "" }]
                : []);
        if (details.Count == 0 || details.Any(d => d.Qty <= 0))
            return BadRequest(new { error = "Cần PartCode và Qty > 0 (hoặc danh sách Details hợp lệ)." });

        var actor = string.IsNullOrWhiteSpace(r.CreateBySv) ? "api" : r.CreateBySv.Trim();
        var formInType = string.IsNullOrWhiteSpace(r.FormInType) ? InvConst.FormInType.Manual : r.FormInType.Trim().ToUpperInvariant();
        var targetStatus = string.IsNullOrWhiteSpace(r.IF_InvInFGStatus) ? InvConst.DocStatus.Approve : r.IF_InvInFGStatus.Trim().ToUpperInvariant();

        var (ok, msg, errCode, hdr) = await invSvc.SaveInvInFGAsync(
            r.IF_InvInFGNo, r.InvCode, r.PMType, formInType, r.Remark, details, isUpdate: false, actor: actor);
        if (!ok || hdr == null)
        {
            if (errCode == "InvF_InventoryInFG_CheckDB_InvInFGNoExist") return Conflict(new { errorCode = errCode, error = msg });
            if (errCode == InvConst.ErrMapCode.SpKhongCo) return NotFound(new { errorCode = errCode, error = msg });
            return BadRequest(new { errorCode = errCode, error = msg });
        }

        if (!string.IsNullOrWhiteSpace(r.DLCode) || !string.IsNullOrWhiteSpace(r.InvInType) || !string.IsNullOrWhiteSpace(r.CreateDTimeSv))
        {
            if (!string.IsNullOrWhiteSpace(r.DLCode)) hdr.DLCode = r.DLCode.Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(r.InvInType)) hdr.InvInType = r.InvInType.Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(r.CreateDTimeSv)) hdr.CreateDTimeSv = r.CreateDTimeSv.Trim();
            await db.SaveChangesAsync();
        }

        if (string.Equals(targetStatus, InvConst.DocStatus.Approve, StringComparison.OrdinalIgnoreCase))
        {
            var (okAppr, msgAppr, errAppr, apprDoc) = await invSvc.ApproveInvInFGAsync(hdr.IF_InvInFGNo, actor);
            if (!okAppr) return BadRequest(new { errorCode = errAppr, error = msgAppr });
            hdr = apprDoc!;
        }

        var dtlRows = await db.InvInFGDtls.AsNoTracking().Where(d => d.IF_InvInFGNo == hdr.IF_InvInFGNo).OrderBy(d => d.Id).ToListAsync();
        var dtl = dtlRows.FirstOrDefault();
        return Ok(new
        {
            hdr.Id, hdr.IF_InvInFGNo, hdr.FormInType, hdr.InvInType, hdr.DLCode, hdr.InvCode, hdr.PMType,
            hdr.CreateDTimeSv, hdr.CreateBySv, hdr.ApprDTime, hdr.ApprBy, hdr.LUDTime, hdr.LUBy,
            hdr.IF_InvInFGStatus, hdr.Remark, hdr.LogLUDTime, hdr.LogLUBy, hdr.CreateBy, hdr.UpdateBy,
            detail = dtl == null ? null : new { dtl.Id, dtl.IF_InvInFGNo, dtl.PartCode, dtl.Qty, dtl.ProductionDate, dtl.IF_InvInFGStatusDtl, dtl.LogLUDTime, dtl.LogLUBy, dtl.CreateBy, dtl.UpdateBy },
            details = dtlRows.Select(x => new { x.Id, x.IF_InvInFGNo, x.PartCode, x.Qty, x.ProductionDate, x.IF_InvInFGStatusDtl })
        });
    }

    /// <summary>Tạo phiếu xuất kho thành phẩm (InvF_InventoryOutFG + Dtl + gán serial xuất cho đại lý) — đủ cột.</summary>
    [HttpPost("inv/out-fg")]
    public async Task<IActionResult> CreateInvOutFG([FromBody] CreateInvOutFGReq r)
    {
        if (string.IsNullOrWhiteSpace(r.PartCode) || string.IsNullOrWhiteSpace(r.AgentCode) || r.SerialNos == null || r.SerialNos.Count == 0)
            return BadRequest(new { error = "Cần PartCode, AgentCode và danh sách SerialNos." });

        var partUpper = r.PartCode.Trim().ToUpperInvariant();
        var agentUpper = r.AgentCode.Trim().ToUpperInvariant();
        var part = await db.MstParts.FirstOrDefaultAsync(p => p.PartCode.ToUpper() == partUpper);
        if (part == null) return NotFound(new { error = $"Không tìm thấy mã sản phẩm '{r.PartCode}' ({InvConst.ErrMapCode.SpKhongCo})." });
        var agent = await db.MstAgents.FirstOrDefaultAsync(a => a.AgentCode.ToUpper() == agentUpper);
        if (agent == null) return NotFound(new { error = $"Không tìm thấy đại lý '{r.AgentCode}' ({InvConst.ErrMapCode.DlKhongCo})." });

        var now = DateTime.Now;
        var nowStr = string.IsNullOrWhiteSpace(r.CreateDTimeSv) ? now.ToString("yyyy-MM-dd HH:mm:ss") : r.CreateDTimeSv.Trim();
        var docNo = string.IsNullOrWhiteSpace(r.IF_InvOutFGNo) ? $"OUT{now:yyMMddHHmmssfff}" : r.IF_InvOutFGNo.Trim().ToUpperInvariant();
        if (await db.InvOutFGs.AnyAsync(x => x.IF_InvOutFGNo.ToUpper() == docNo))
            return Conflict(new { error = $"Số phiếu xuất '{docNo}' đã tồn tại." });

        var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : r.InvCode.Trim().ToUpperInvariant();
        var dlCode = string.IsNullOrWhiteSpace(r.DLCode) ? InvConst.DefaultDlCode : r.DLCode.Trim().ToUpperInvariant();
        var status = string.IsNullOrWhiteSpace(r.IF_InvOutFGStatus) ? InvConst.DocStatus.Approve : r.IF_InvOutFGStatus.Trim().ToUpperInvariant();
        var formOut = string.IsNullOrWhiteSpace(r.FormOutType) ? InvConst.FormOutType.MaVach : r.FormOutType.Trim().ToUpperInvariant();
        var actor = string.IsNullOrWhiteSpace(r.CreateBySv) ? "api" : r.CreateBySv.Trim();

        var updatedSerials = new List<InvInventoryBalanceSerial>();
        foreach (var rawSer in r.SerialNos.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var ser = rawSer.Trim();
            var serUpper = ser.ToUpperInvariant();
            var s = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.SerialNo_Actual.ToUpper() == serUpper);
            if (s == null) return NotFound(new { error = $"Serial '{ser}' không có trong tồn kho ({InvConst.ErrMapCode.SeriKoCoKhoXT})." });
            if (s.FlagRecall == "1") return BadRequest(new { error = $"Serial '{ser}' đang áp dụng lệnh THU HỒI, cấm xuất kho!", errorCode = "SERIAL_RECALL_BLOCKED" });
            if (s.FlagNG == "1") return BadRequest(new { error = $"Serial '{ser}' đang đánh dấu lỗi NG, cấm xuất kho!", errorCode = "SERIAL_NG_BLOCKED" });
            if (s.BlockStatus != "0") return BadRequest(new { error = $"Serial '{ser}' đang bị khóa ({s.BlockStatus}), cấm xuất kho!", errorCode = "SERIAL_BLOCKED" });
            if (s.FlagSales == InvConst.Flag.Active) return BadRequest(new { error = $"Serial '{ser}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan})." });
            s.AgentCode = agent.AgentCode;
            s.FlagSales = InvConst.Flag.Active;
            s.FormOutType = formOut;
            s.IF_InvOutFGNo = docNo;
            s.OutDTime = nowStr;
            s.OutBy = actor;
            s.LUDTime = nowStr;
            s.LUBy = actor;
            s.LogLUDTime = nowStr;
            s.LogLUBy = actor;
            s.UpdateBy = actor;
            s.UpdateDTime = now;
            updatedSerials.Add(s);
        }

        var hdr = new InvFInventoryOutFG
        {
            IF_InvOutFGNo = docNo, FormOutType = formOut,
            InvOutType = string.IsNullOrWhiteSpace(r.InvOutType) ? "FG" : r.InvOutType.Trim().ToUpperInvariant(),
            InvCode = invCode, DLCode = dlCode, PMType = string.IsNullOrWhiteSpace(r.PMType) ? part.PMType : r.PMType.Trim().ToUpperInvariant(),
            CreateDTimeSv = nowStr, CreateBySv = actor,
            ApprDTime = status == InvConst.DocStatus.Approve ? nowStr : null,
            ApprBy = status == InvConst.DocStatus.Approve ? actor : null,
            LUDTime = nowStr, LUBy = actor, IF_InvOutFGStatus = status,
            Remark = r.Remark, LogLUDTime = nowStr, LogLUBy = actor, CreateBy = actor, UpdateBy = actor
        };
        var dtl = new InvFInventoryOutFGDtl
        {
            IF_InvOutFGNo = docNo, PartCode = part.PartCode, Qty = updatedSerials.Count,
            IF_InvOutFGStatusDtl = status, LogLUDTime = nowStr, LogLUBy = actor, CreateBy = actor, UpdateBy = actor
        };
        db.InvOutFGs.Add(hdr);
        db.InvOutFGDtls.Add(dtl);
        if (status == InvConst.DocStatus.Approve)
        {
            await invSvc.AdjustInventoryBalanceAsync(invCode, part.PartCode, -updatedSerials.Count, actor);
            invSvc.RecordInventoryTx(invCode, part.PartCode, -updatedSerials.Count, "InvFInventoryOutFG_Approve", "INVF_INVENTORYOUTFG", docNo, r.Remark ?? "Phiếu xuất kho đại lý", actor, nowStr);
        }
        await db.SaveChangesAsync();

        return Ok(new
        {
            hdr.Id, hdr.IF_InvOutFGNo, hdr.FormOutType, hdr.InvOutType, hdr.InvCode, hdr.DLCode, hdr.PMType,
            hdr.CreateDTimeSv, hdr.CreateBySv, hdr.ApprDTime, hdr.ApprBy, hdr.LUDTime, hdr.LUBy,
            hdr.IF_InvOutFGStatus, hdr.Remark, hdr.LogLUDTime, hdr.LogLUBy, hdr.CreateBy, hdr.UpdateBy,
            detail = new { dtl.Id, dtl.IF_InvOutFGNo, dtl.PartCode, dtl.Qty, dtl.IF_InvOutFGStatusDtl, dtl.LogLUDTime, dtl.LogLUBy, dtl.CreateBy, dtl.UpdateBy },
            serialCount = updatedSerials.Count
        });
    }

    /// <summary>Ghi/cập nhật số liệu chốt tồn kho tháng (Inv_InventoryBalanceMonthDtl) — đủ cột.</summary>
    [HttpPost("inv/balance-month")]
    public async Task<IActionResult> UpsertBalanceMonth([FromBody] UpsertBalanceMonthReq r)
    {
        if (string.IsNullOrWhiteSpace(r.InvBalMonth) || string.IsNullOrWhiteSpace(r.PartCode))
            return BadRequest(new { error = "Cần InvBalMonth (yyyy-MM hoặc yyyy-MM-01) và PartCode." });

        var monthKey = r.InvBalMonth.Trim().Length == 7 ? r.InvBalMonth.Trim() + "-01" : r.InvBalMonth.Trim();
        var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : r.InvCode.Trim().ToUpperInvariant();
        var partCode = r.PartCode.Trim().ToUpperInvariant();
        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var actor = string.IsNullOrWhiteSpace(r.LUBy) ? "api" : r.LUBy.Trim();

        var exist = await db.InvBalanceMonthDtls.FirstOrDefaultAsync(x =>
            x.InvBalMonth == monthKey && x.InvCode.ToUpper() == invCode && x.PartCode.ToUpper() == partCode);

        if (exist == null)
        {
            exist = new InvInventoryBalanceMonthDtl
            {
                InvBalMonth = monthKey, InvCode = invCode, PartCode = partCode,
                QtyInvBegin = r.QtyInvBegin, QtyIn = r.QtyIn, QtyOut = r.QtyOut,
                QtyInvEnd = r.QtyInvEnd ?? (r.QtyInvBegin + r.QtyIn - r.QtyOut),
                Remark = r.Remark, LUDTime = nowStr, LUBy = actor, LogLUDTime = nowStr, LogLUBy = actor,
                CreateDTime = now, CreateBy = actor, UpdateDTime = now, UpdateBy = actor
            };
            db.InvBalanceMonthDtls.Add(exist);
        }
        else
        {
            exist.QtyInvBegin = r.QtyInvBegin;
            exist.QtyIn = r.QtyIn;
            exist.QtyOut = r.QtyOut;
            exist.QtyInvEnd = r.QtyInvEnd ?? (r.QtyInvBegin + r.QtyIn - r.QtyOut);
            exist.Remark = r.Remark;
            exist.LUDTime = nowStr; exist.LUBy = actor;
            exist.LogLUDTime = nowStr; exist.LogLUBy = actor;
            exist.UpdateDTime = now; exist.UpdateBy = actor;
        }
        await db.SaveChangesAsync();

        return Ok(new
        {
            exist.Id, exist.InvBalMonth, exist.InvCode, exist.PartCode,
            exist.QtyInvBegin, exist.QtyIn, exist.QtyOut, exist.QtyInvEnd,
            exist.Remark, exist.LUDTime, exist.LUBy, exist.CreateDTime, exist.CreateBy, exist.UpdateDTime, exist.UpdateBy
        });
    }

    /// <summary>Tra cứu tồn kho chi tiết Serial (Inv_InventoryBalanceSerial) — trả đủ toàn bộ 45+ cột.</summary>
    [HttpGet("serial-balance")]
    public async Task<IActionResult> GetSerialBalances(
        [FromQuery] string? partCode, [FromQuery] string? serialNo, [FromQuery] string? boxNo,
        [FromQuery] string? canNo, [FromQuery] string? agentCode, [FromQuery] string? invCode)
    {
        var q = db.InvBalanceSerials.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(partCode)) { var u = partCode.Trim().ToUpperInvariant(); q = q.Where(x => x.PartCode.ToUpper() == u); }
        if (!string.IsNullOrWhiteSpace(serialNo)) q = q.Where(x => EF.Functions.Like(x.SerialNo_Actual, $"%{serialNo.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(boxNo)) q = q.Where(x => x.BoxNo != null && EF.Functions.Like(x.BoxNo, $"%{boxNo.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(canNo)) q = q.Where(x => x.CanNo != null && EF.Functions.Like(x.CanNo, $"%{canNo.Trim()}%"));
        if (!string.IsNullOrWhiteSpace(agentCode)) { var u = agentCode.Trim().ToUpperInvariant(); q = q.Where(x => x.AgentCode != null && x.AgentCode.ToUpper() == u); }
        if (!string.IsNullOrWhiteSpace(invCode)) { var u = invCode.Trim().ToUpperInvariant(); q = q.Where(x => x.InvCode.ToUpper() == u); }

        var list = await q.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToListAsync();
        return Ok(list.Select(ToSerialDto));
    }

    /// <summary>4a. Kiểm tra dữ liệu quét Serial - SP - Hộp - Thùng (port 1:1 SerialNoPartBoxCan.cshtml).</summary>
    [HttpPost("serial-balance/parse-part-box-can")]
    public async Task<IActionResult> ParsePartBoxCan([FromBody] ScanParseReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidatePartBoxCanAsync(r.RawText, r.UserBox);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>4b. Lưu ghép Serial - SP - Hộp - Thùng (port 1:1 SerialNoPartBoxCan.cshtml).</summary>
    [HttpPost("serial-balance/map-part-box-can")]
    public async Task<IActionResult> SavePartBoxCan([FromBody] SavePartBoxCanReq r)
    {
        var (ok, msg, docNo, saved) = await invSvc.SaveSerialNoPartBoxCanAsync(r.Rows ?? [], r.UserBox ?? "", Who(r.Actor));
        if (!ok) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, inDocNo = docNo, count = saved.Count, items = saved.Select(ToSerialDto) });
    }

    /// <summary>5a. Kiểm tra dữ liệu quét thay thế mã thùng / mã hộp (port 1:1 CanBoxReplace.cshtml).</summary>
    [HttpPost("serial-balance/parse-can-box-replace")]
    public async Task<IActionResult> ParseCanBoxReplace([FromBody] ScanReplaceReq r)
    {
        var vm = await invSvc.ParseAndValidateCanBoxReplaceAsync(r.RawText, r.IsSenVoi);
        return Ok(vm);
    }

    /// <summary>5b. Lưu thay thế mã thùng / mã hộp KCS (port 1:1 CanBoxReplace.cshtml).</summary>
    [HttpPost("serial-balance/can-box-replace")]
    public async Task<IActionResult> SaveCanBoxReplace([FromBody] SaveCanBoxReplaceReq r)
    {
        var vm = new CanBoxReplaceCalcVm
        {
            DTimeImport = string.IsNullOrWhiteSpace(r.DTimeImport) ? DateTime.Now.ToString("yyyyMMdd.HHmmss.fff") : r.DTimeImport,
            IsSenVoi = r.IsSenVoi,
            IsDataError = r.IsDataError,
            LstInvInventoryCanCurrents = r.CanCurrents ?? [],
            LstInvInventoryCanReplaces = r.CanReplaces ?? [],
            LstInvInventoryBoxCurrents = r.BoxCurrents ?? [],
            LstInvInventoryBoxReplaces = r.BoxReplaces ?? []
        };
        var (ok, msg, logs) = await invSvc.SaveCanBoxReplaceAsync(vm, Who(r.Actor));
        if (!ok) return BadRequest(new { ok, error = msg });
        return Ok(new
        {
            ok, msg,
            logs = logs.Select(l => new
            {
                l.Id, l.DTimeImport, l.ReplaceType, l.CodeCurr, l.CodeNew,
                l.AffectedSerialCount, l.InputStatus, l.ErrMapCode, l.ErrMapName, l.ReplacedBy, l.ReplacedAt
            })
        });
    }

    /// <summary>Danh sách nhật ký thay thế mã thùng / hộp.</summary>
    [HttpGet("serial-balance/replace-logs")]
    public async Task<IActionResult> GetReplaceLogs()
    {
        var logs = await db.InvCanBoxReplaceLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(100).ToListAsync();
        return Ok(logs.Select(l => new
        {
            l.Id, l.DTimeImport, l.ReplaceType, l.CodeCurr, l.CodeNew,
            l.AffectedSerialCount, l.InputStatus, l.ErrMapCode, l.ErrMapName, l.ReplacedBy, l.ReplacedAt
        }));
    }

    /// <summary>Lịch sử quét &amp; ghép nối Serial / Hộp / Thùng / Đại lý (tất cả 13+ luồng).</summary>
    [HttpGet("serial-balance/map-history")]
    public async Task<IActionResult> GetSerialMapHistory([FromQuery] string? flowCode, [FromQuery] string? q)
    {
        var query = db.InvSerialMapHistories.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(flowCode))
        {
            var fc = flowCode.Trim().ToUpperInvariant();
            query = query.Where(x => x.FlowCode.ToUpper() == fc);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(x =>
                (x.SerialNo_Actual != null && EF.Functions.Like(x.SerialNo_Actual, pat))
                || (x.BoxNo != null && EF.Functions.Like(x.BoxNo, pat))
                || (x.CanNo != null && EF.Functions.Like(x.CanNo, pat))
                || (x.PartCode != null && EF.Functions.Like(x.PartCode, pat))
                || (x.AgentCode != null && EF.Functions.Like(x.AgentCode, pat))
                || (x.DocNo != null && EF.Functions.Like(x.DocNo, pat)));
        }
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Take(300).ToListAsync();
        return Ok(new { count = items.Count, items });
    }

    /// <summary>Danh mục Mst_Part &amp; Mst_Agent &amp; Mst_Inventory &amp; Inv_InventorySecret &amp; Inv_InventoryBox (hỗ trợ tạo + tra cứu đủ 100% cột).</summary>
    [HttpGet("mst/parts")]
    public async Task<IActionResult> GetMstParts() =>
        Ok((await db.MstParts.AsNoTracking().OrderBy(x => x.PartCode).ToListAsync()).Select(p => new
        {
            p.Id, p.PartCode, p.PartBarCode, p.PartName, p.PartNameFS, p.PartDesc,
            p.PartType, p.PartTypeName, p.PMType, p.BrandCode, p.PartUnitCodeStd, p.PartUnitCodeDefault,
            p.QtyMaxSt, p.QtyMinSt, p.QtyEffSt, p.UPIn, p.UPOut,
            p.FilePath, p.ImagePath, p.QtyEffMonth, p.PartOrigin, p.PartComponents,
            p.InstructionForUse, p.PartStorage, p.UrlMnfSequence, p.MnfStandard, p.PartStyle, p.PartIntroduction,
            p.FlagBOM, p.FlagVirtual, p.FlagInputLot, p.FlagInputSerial, p.FlagActive,
            p.RemarkForEffUsed, p.WarrantyType, p.LogLUDTime, p.LogLUBy, p.CreateBy, p.UpdateBy
        }));

    [HttpPost("mst/parts")]
    public async Task<IActionResult> CreateMstPart([FromBody] MstPart r)
    {
        if (string.IsNullOrWhiteSpace(r.PartCode) || string.IsNullOrWhiteSpace(r.PartName))
            return BadRequest(new { error = "Cần PartCode và PartName." });
        r.PartCode = r.PartCode.Trim().ToUpperInvariant();
        if (await db.MstParts.AnyAsync(p => p.PartCode.ToUpper() == r.PartCode))
            return Conflict(new { error = $"PartCode '{r.PartCode}' đã tồn tại." });
        r.LogLUDTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        r.LogLUBy ??= "api";
        r.CreateBy ??= "api";
        r.UpdateBy ??= "api";
        db.MstParts.Add(r);
        await db.SaveChangesAsync();
        return Ok(r);
    }

    [HttpGet("mst/agents")]
    public async Task<IActionResult> GetMstAgents() =>
        Ok((await db.MstAgents.AsNoTracking().OrderBy(x => x.AgentCode).ToListAsync()).Select(a => new
        {
            a.Id, a.AgentCode, a.ProvinceCode, a.DistrictCode, a.AgentName, a.AgentAddress, a.FlagActive,
            a.LogLUDTime, a.LogLUBy, a.CreateBy, a.UpdateBy
        }));

    [HttpGet("mst/inventories")]
    public async Task<IActionResult> GetMstInventories([FromQuery] string? projection = null)
    {
        if (projection == BalanceWorkspaceRead.Projection)
        {
            Response.Headers.CacheControl = "no-store";
            var metadata = await BalanceWorkspaceRead.InventoriesAsync(db, tenant.OrgId, HttpContext.RequestAborted);
            return metadata == null ? Conflict(new { error = "Chưa xác định được danh mục kho hợp lệ." }) : Ok(metadata);
        }
        return Ok((await db.MstInventories.AsNoTracking().OrderBy(x => x.InvCode).ToListAsync()).Select(i => new
        {
            i.Id, i.InvCode, i.InvCodeParent, i.InvBUCode, i.InvBUPattern, i.InvLevel,
            i.InvLevelType, i.InvType, i.InvName, i.InvAddress,
            i.InvContactName, i.InvContactPhone, i.InvContactEmail,
            i.FlagActive, i.Remark, i.LogLUDTime, i.LogLUBy, i.CreateBy, i.UpdateBy
        }));
    }

    [HttpPost("mst/inventories")]
    public async Task<IActionResult> CreateMstInventory([FromBody] MstInventory r)
    {
        if (string.IsNullOrWhiteSpace(r.InvCode) || string.IsNullOrWhiteSpace(r.InvName))
            return BadRequest(new { error = "Cần InvCode và InvName." });
        r.InvCode = r.InvCode.Trim().ToUpperInvariant();
        if (await db.MstInventories.AnyAsync(i => i.InvCode.ToUpper() == r.InvCode))
            return Conflict(new { error = $"InvCode '{r.InvCode}' đã tồn tại." });
        r.LogLUDTime = DateTime.Now;
        r.LogLUBy ??= "api"; r.CreateBy ??= "api"; r.UpdateBy ??= "api";
        db.MstInventories.Add(r);
        await db.SaveChangesAsync();
        return Ok(r);
    }

    [HttpGet("inv/boxes")]
    public async Task<IActionResult> GetInvBoxes() =>
        Ok((await db.InvBoxes.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToListAsync()).Select(b => new
        {
            b.Id, b.BoxNo, b.SecretNo, b.Remark, b.LogLUDTime, b.LogLUBy, b.CreateBy, b.UpdateBy
        }));

    [HttpPost("inv/boxes")]
    public async Task<IActionResult> CreateInvBox([FromBody] InvInventoryBox r)
    {
        if (string.IsNullOrWhiteSpace(r.BoxNo))
            return BadRequest(new { error = "Cần BoxNo." });
        r.BoxNo = r.BoxNo.Trim();
        var boxUpper = r.BoxNo.ToUpperInvariant();
        if (await db.InvBoxes.AnyAsync(b => b.BoxNo.ToUpper() == boxUpper))
            return Conflict(new { error = $"BoxNo '{r.BoxNo}' đã tồn tại." });
        r.LogLUDTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        r.LogLUBy ??= "api"; r.CreateBy ??= "api"; r.UpdateBy ??= "api";
        db.InvBoxes.Add(r);
        await db.SaveChangesAsync();
        return Ok(new { r.Id, r.BoxNo, r.SecretNo, r.Remark, r.LogLUDTime, r.LogLUBy, r.CreateBy, r.UpdateBy });
    }

    [HttpGet("inv/can-dlcs")]
    public async Task<IActionResult> GetInvCanDlcs() =>
        Ok((await db.InvCanDlcs.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync()).Select(c => new
        {
            c.Id, c.CanNo, c.LogLUDTime, c.LogLUBy
        }));

    [HttpPost("inv/can-dlcs")]
    public async Task<IActionResult> CreateInvCanDlc([FromBody] InvInventoryCanDlc r)
    {
        if (string.IsNullOrWhiteSpace(r.CanNo))
            return BadRequest(new { error = "Cần CanNo." });
        r.CanNo = r.CanNo.Trim().ToUpperInvariant();
        if (await db.InvCanDlcs.AnyAsync(c => c.CanNo.ToUpper() == r.CanNo))
            return Conflict(new { error = $"CanNo '{r.CanNo}' đã có trong danh sách ngoại lệ DLC." });
        r.LogLUDTime = DateTime.Now;
        r.LogLUBy ??= "api";
        db.InvCanDlcs.Add(r);
        await db.SaveChangesAsync();
        return Ok(new { r.Id, r.CanNo, r.LogLUDTime, r.LogLUBy });
    }

    [HttpGet("inv/transactions")]
    public async Task<IActionResult> GetInvTransactions([FromQuery] string? invCode, [FromQuery] string? partCode)
    {
        var q = db.InvTransactions.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(invCode)) { var u = invCode.Trim().ToUpperInvariant(); q = q.Where(x => x.InvCode.ToUpper() == u); }
        if (!string.IsNullOrWhiteSpace(partCode)) { var u = partCode.Trim().ToUpperInvariant(); q = q.Where(x => x.PartCode.ToUpper() == u); }
        var list = await q.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToListAsync();
        return Ok(list.Select(t => new
        {
            t.Id, t.AutoId, t.InvCode, t.PartCode,
            t.QtyChTotalOK, t.QtyChBlockOK, t.QtyChTotalNG, t.QtyChBlockNG, t.QtyPlanChTotal, t.QtyPlanChBlock,
            t.Remark, t.CreateDTimeSv, t.CreateBySv, t.FunctionName, t.RefType,
            t.RefCode00, t.RefCode01, t.RefCode02, t.RefCode03, t.RefCode04, t.RefCode05,
            t.LogLUDTime, t.LogLUBy, t.CreateBy, t.UpdateBy, t.CreateDTime, t.UpdateDTime
        }));
    }

    // =========================================================================
    // WAVE 2 — PORT 1:1 5 MÀN HÌNH TIẾP THEO (BoxNoCanNo, CanNoAgentCode, CanNoAgentCodeSV, CanNoAgentCodeDC, RptInvBalanceSerial)
    // =========================================================================

    /// <summary>W2-5. Báo cáo tồn kho hiện tại (port 1:1 RptInvBalanceSerial.cshtml — Inv_InventoryBalance).</summary>
    [HttpGet("reports/inv-balance-serial")]
    public async Task<IActionResult> RptInvBalanceSerial([FromQuery] string? partCode, [FromQuery] string? invCode, [FromQuery] string? projection = null)
    {
        if (projection == BalanceWorkspaceRead.Projection)
        {
            Response.Headers.CacheControl = "no-store";
            var report = await BalanceWorkspaceRead.ReportAsync(db, tenant.OrgId, partCode, invCode, HttpContext.RequestAborted);
            return report == null ? Conflict(new { error = "Chưa xác định được báo cáo tồn kho duy nhất và đầy đủ." }) : Ok(report);
        }
        var rows = await invSvc.GetRptInvBalanceSerialAsync(partCode, invCode);
        return Ok(new
        {
            count = rows.Count,
            totalQtyPlanTotal = rows.Sum(r => r.QtyPlanTotal),
            items = rows.Select(r => new
            {
                r.InvCode, r.InvName, r.PartCode, r.PartName, r.PartType,
                r.QtyTotalOK, r.QtyBlockOK, r.QtyAvailOK,
                r.QtyTotalNG, r.QtyBlockNG, r.QtyAvailNG,
                r.QtyPlanTotal, r.QtyPlanBlock, r.QtyPlanAvail,
                r.CreateDTime, r.UpdateDTime
            })
        });
    }

    /// <summary>W2-1a. Parse &amp; kiểm tra quét ghép Mã hộp - Mã thùng (port 1:1 BoxNoCanNo.cshtml).</summary>
    [HttpPost("serial-balance/parse-box-can")]
    public async Task<IActionResult> ParseBoxCan([FromBody] ScanRawReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateBoxNoCanNoAsync(r.RawText);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W2-1b. Lưu ghép Mã hộp - Mã thùng (port 1:1 BoxNoCanNo.cshtml).</summary>
    [HttpPost("serial-balance/map-box-can")]
    public async Task<IActionResult> SaveBoxCan([FromBody] SaveBoxNoCanNoReq r)
    {
        var (ok, msg, errCode, updated) = await invSvc.SaveBoxNoCanNoAsync(r.Rows ?? [], r.UserCan ?? "", r.UserKCS ?? "", Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, count = updated.Count, items = updated.Select(ToSerialDto) });
    }

    /// <summary>W2-2a. Parse &amp; kiểm tra xuất hàng Sứ (port 1:1 CanNoAgentCode.cshtml).</summary>
    [HttpPost("serial-balance/parse-out-inv")]
    public async Task<IActionResult> ParseOutInv([FromBody] ScanRawReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateOutInvAsync(r.RawText, allowBox: false);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W2-2b. Lưu xuất hàng Sứ (port 1:1 CanNoAgentCode.cshtml).</summary>
    [HttpPost("serial-balance/out-inv")]
    public async Task<IActionResult> SaveOutInv([FromBody] SaveOutInvReq r)
    {
        var (ok, msg, errCode, docNo, updated) = await invSvc.SaveOutInvAsync(r.Details ?? [], Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, outDocNo = docNo, count = updated.Count, items = updated.Select(ToSerialDto) });
    }

    /// <summary>W2-3a. Parse &amp; kiểm tra xuất hàng Sen vòi — Thùng/Hộp (port 1:1 CanNoAgentCodeSV.cshtml).</summary>
    [HttpPost("serial-balance/parse-out-inv-sv")]
    public async Task<IActionResult> ParseOutInvSV([FromBody] ScanRawReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateOutInvAsync(r.RawText, allowBox: true);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W2-3b. Lưu xuất hàng Sen vòi (port 1:1 CanNoAgentCodeSV.cshtml).</summary>
    [HttpPost("serial-balance/out-inv-sv")]
    public async Task<IActionResult> SaveOutInvSV([FromBody] SaveOutInvReq r)
    {
        var (ok, msg, errCode, docNo, updated) = await invSvc.SaveOutInvAsync(r.Details ?? [], Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, outDocNo = docNo, count = updated.Count, items = updated.Select(ToSerialDto) });
    }

    /// <summary>W2-4a. Parse &amp; kiểm tra xuất kho điều chuyển về HUNGYEN (port 1:1 CanNoAgentCodeDC.cshtml).</summary>
    [HttpPost("serial-balance/parse-out-inv-dc")]
    public async Task<IActionResult> ParseOutInvDC([FromBody] ScanRawReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateOutInvMoveAsync(r.RawText);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W2-4b. Lưu xuất kho điều chuyển 2 pha OutInvMove + InInvMove (port 1:1 CanNoAgentCodeDC.cshtml).</summary>
    [HttpPost("serial-balance/out-inv-dc")]
    public async Task<IActionResult> SaveOutInvDC([FromBody] SaveOutInvReq r)
    {
        var (ok, msg, errCode, outDocNo, inDocNo, updated) = await invSvc.SaveOutInvMoveAsync(r.Details ?? [], Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, outDocNo, inDocNo, count = updated.Count, items = updated.Select(ToSerialDto) });
    }

    [HttpPost("inv/secrets")]
    public async Task<IActionResult> CreateInvSecret([FromBody] InvInventorySecret r)
    {
        if (string.IsNullOrWhiteSpace(r.SerialNo_Actual) || string.IsNullOrWhiteSpace(r.SecretNo))
            return BadRequest(new { error = "Cần SerialNo_Actual và SecretNo." });
        r.SerialNo_Actual = r.SerialNo_Actual.Trim();
        r.SecretNo = r.SecretNo.Trim();
        var serUpper = r.SerialNo_Actual.ToUpperInvariant();
        if (await db.InvSecrets.AnyAsync(s => s.SerialNo_Actual.ToUpper() == serUpper))
            return Conflict(new { error = $"Serial '{r.SerialNo_Actual}' đã có trong kho sinh số." });
        r.LogLUDTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        r.LogLUBy ??= "api"; r.CreateBy ??= "api"; r.UpdateBy ??= "api";
        db.InvSecrets.Add(r);
        await db.SaveChangesAsync();
        return Ok(new { r.Id, r.SerialNo_Actual, r.SecretNo, r.Remark, r.LogLUDTime, r.LogLUBy, r.CreateBy, r.UpdateBy });
    }

    // =========================================================================
    // WAVE 3 — PORT 1:1 6 MÀN HÌNH (About, InvF_InventoryOutFG/Approve, InvF_InventoryInFG/Create & Update, SerialNoBoxPartCode, SerialNoCanNoPartCode)
    // =========================================================================

    /// <summary>W3-1. Thông tin hệ thống (port 1:1 Home/About.cshtml).</summary>
    [HttpGet("system/about")]
    public async Task<IActionResult> SystemAbout() => Ok(new
    {
        system = "MiniTrace × iNOS InBrand V10",
        version = "3.0.0-wave3",
        standard = "GS1 CTE/KDE + 1:1 InBrand",
        counts = new
        {
            parts = await db.MstParts.CountAsync(),
            agents = await db.MstAgents.CountAsync(),
            inventories = await db.MstInventories.CountAsync(),
            serialBalances = await db.InvBalanceSerials.CountAsync(),
            inDocs = await db.InvInFGs.CountAsync(),
            outDocs = await db.InvOutFGs.CountAsync()
        }
    });

    /// <summary>W3-2a. Danh sách & chi tiết phiếu xuất kho thành phẩm (InvF_InventoryOutFG + Dtl).</summary>
    [HttpGet("inv/out-fg")]
    public async Task<IActionResult> ListInvOutFGs([FromQuery] string? status)
    {
        var list = await invSvc.ListInvOutFGsAsync(status);
        return Ok(list.Select(h => new
        {
            h.Id, h.IF_InvOutFGNo, h.FormOutType, h.InvOutType, h.InvCode, h.DLCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvOutFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime
        }));
    }

    [HttpGet("inv/out-fg/{docNo}")]
    public async Task<IActionResult> GetInvOutFG(string docNo)
    {
        var vm = await invSvc.GetInvOutFGForApproveAsync(docNo);
        if (vm == null) return NotFound(new { error = $"Không tìm thấy phiếu xuất '{docNo}'." });
        var h = vm.Header;
        return Ok(new
        {
            h.Id, h.IF_InvOutFGNo, h.FormOutType, h.InvOutType, h.InvCode, h.DLCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvOutFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime,
            details = vm.Details
        });
    }

    /// <summary>W3-2b. Duyệt phiếu xuất kho không mã vạch (port 1:1 InvF_InventoryOutFG/Approve.cshtml).</summary>
    [HttpPost("inv/out-fg/{docNo}/approve")]
    public async Task<IActionResult> ApproveInvOutFG(string docNo, [FromQuery] string? actor)
    {
        var (ok, msg, errCode, doc) = await invSvc.ApproveInvOutFGAsync(docNo, Who(actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new
        {
            ok, msg,
            doc = new
            {
                doc!.Id, doc.IF_InvOutFGNo, doc.FormOutType, doc.InvOutType, doc.InvCode, doc.DLCode, doc.PMType,
                doc.CreateDTimeSv, doc.CreateBySv, doc.ApprDTime, doc.ApprBy, doc.LUDTime, doc.LUBy,
                doc.IF_InvOutFGStatus, doc.Remark, doc.CreateBy, doc.UpdateBy, doc.CreateDTime, doc.UpdateDTime
            }
        });
    }

    /// <summary>W3-3/4a + W4-5. Danh sách &amp; tra cứu phiếu nhập kho thành phẩm (InvF_InventoryInFG/Index.cshtml).</summary>
    [HttpGet("inv/in-fg")]
    public async Task<IActionResult> ListInvInFGs(
        [FromQuery] string? status, [FromQuery] string? docNo, [FromQuery] string? partCode,
        [FromQuery] string? fromDate, [FromQuery] string? toDate)
    {
        var list = (string.IsNullOrWhiteSpace(docNo) && string.IsNullOrWhiteSpace(partCode) && string.IsNullOrWhiteSpace(fromDate) && string.IsNullOrWhiteSpace(toDate))
            ? await invSvc.ListInvInFGsAsync(status)
            : await invSvc.SearchInvInFGsAsync(docNo, partCode, fromDate, toDate, status);
        return Ok(list.Select(h => new
        {
            h.Id, h.IF_InvInFGNo, h.FormInType, h.InvInType, h.DLCode, h.InvCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvInFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime
        }));
    }

    /// <summary>W4-5b. Xóa phiếu nhập kho thành phẩm PENDING (InvF_InventoryInFG/Index.cshtml).</summary>
    [HttpDelete("inv/in-fg/{docNo}")]
    public async Task<IActionResult> DeleteInvInFG(string docNo, [FromQuery] string? actor)
    {
        var (ok, msg, errCode) = await invSvc.DeleteInvInFGAsync(docNo, Who(actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, docNo });
    }

    [HttpGet("inv/in-fg/{docNo}")]
    public async Task<IActionResult> GetInvInFG(string docNo)
    {
        var vm = await invSvc.GetInvInFGAsync(docNo);
        if (vm == null) return NotFound(new { error = $"Không tìm thấy phiếu nhập '{docNo}'." });
        var h = vm.Header;
        return Ok(new
        {
            h.Id, h.IF_InvInFGNo, h.FormInType, h.InvInType, h.DLCode, h.InvCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvInFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime,
            details = vm.Details
        });
    }

    /// <summary>W3-4b. Partial PUT cập nhật phiếu nhập kho PENDING — dùng decimal? để không wipe cột chưa truyền (Update.cshtml).</summary>
    [HttpPut("inv/in-fg/{docNo}")]
    public async Task<IActionResult> PartialUpdateInvInFG(string docNo, [FromBody] PartialUpdateInvInFGReq r)
    {
        var (ok, msg, errCode, doc) = await invSvc.PartialUpdateInvInFGAsync(docNo, r.Remark, r.InvCode, r.Details, Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        var vm = await invSvc.GetInvInFGAsync(doc!.IF_InvInFGNo);
        var h = vm!.Header;
        return Ok(new
        {
            ok, msg,
            h.Id, h.IF_InvInFGNo, h.FormInType, h.InvInType, h.DLCode, h.InvCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvInFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime,
            details = vm.Details
        });
    }

    /// <summary>Duyệt phiếu nhập kho thành phẩm PENDING.</summary>
    [HttpPost("inv/in-fg/{docNo}/approve")]
    public async Task<IActionResult> ApproveInvInFG(string docNo, [FromQuery] string? actor)
    {
        var (ok, msg, errCode, doc) = await invSvc.ApproveInvInFGAsync(docNo, Who(actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, docNo = doc!.IF_InvInFGNo, status = doc.IF_InvInFGStatus });
    }

    /// <summary>W3-5a. Parse &amp; kiểm tra ghép Serial - Hộp - SP (port 1:1 SerialNoBoxPartCode.cshtml).</summary>
    [HttpPost("serial-balance/parse-serial-box-part")]
    public async Task<IActionResult> ParseSerialBoxPart([FromBody] ScanParseReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateSerialBoxPartAsync(r.RawText, r.UserBox);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W3-5b. Lưu ghép Serial - Hộp - SP (port 1:1 SerialNoBoxPartCode.cshtml).</summary>
    [HttpPost("serial-balance/map-serial-box-part")]
    public async Task<IActionResult> SaveSerialBoxPart([FromBody] SaveSerialBoxPartReq r)
    {
        var (ok, msg, errCode, docNo, saved) = await invSvc.SaveSerialBoxPartAsync(r.Rows ?? [], r.UserBox ?? "", Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, inDocNo = docNo, count = saved.Count, items = saved.Select(ToSerialDto) });
    }

    /// <summary>W3-6a. Parse &amp; kiểm tra ghép Serial - Thùng - SP (port 1:1 SerialNoCanNoPartCode.cshtml).</summary>
    [HttpPost("serial-balance/parse-serial-can-part")]
    public async Task<IActionResult> ParseSerialCanPart([FromBody] ScanCanPartReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateSerialCanPartAsync(r.RawText, r.UserCan, r.UserKCS);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W3-6b. Lưu ghép Serial - Thùng - SP (port 1:1 SerialNoCanNoPartCode.cshtml).</summary>
    [HttpPost("serial-balance/map-serial-can-part")]
    public async Task<IActionResult> SaveSerialCanPart([FromBody] SaveSerialCanPartReq r)
    {
        var (ok, msg, errCode, docNo, saved) = await invSvc.SaveSerialCanPartAsync(r.Rows ?? [], r.UserCan ?? "", r.UserKCS ?? "", Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, inDocNo = docNo, count = saved.Count, items = saved.Select(ToSerialDto) });
    }

    // =========================================================================
    // WAVE 4 — PORT 1:1 5 MÀN HÌNH (SerialNoCanNo, SerialNoPartCode, InvF_InventoryOutFG/Create & Update, InvF_InventoryInFG/Index)
    // =========================================================================

    /// <summary>W4-1a. Parse &amp; kiểm tra ghép Serial - Mã thùng bộ (port 1:1 SerialNoCanNo.cshtml).</summary>
    [HttpPost("serial-balance/parse-serial-can")]
    public async Task<IActionResult> ParseSerialCan([FromBody] ScanCanPartReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateSerialCanNoAsync(r.RawText, r.UserCan, r.UserKCS);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W4-1b. Lưu ghép Serial - Mã thùng bộ (port 1:1 SerialNoCanNo.cshtml).</summary>
    [HttpPost("serial-balance/map-serial-can")]
    public async Task<IActionResult> SaveSerialCan([FromBody] SaveSerialCanNoReq r)
    {
        var (ok, msg, errCode, updated) = await invSvc.SaveSerialNoCanNoAsync(r.Rows ?? [], r.UserCan ?? "", r.UserKCS ?? "", Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, count = updated.Count, items = updated.Select(ToSerialDto) });
    }

    /// <summary>W4-2a. Parse &amp; kiểm tra ghép Serial - Mã sản phẩm bộ (port 1:1 SerialNoPartCode.cshtml).</summary>
    [HttpPost("serial-balance/parse-serial-part")]
    public async Task<IActionResult> ParseSerialPart([FromBody] ScanRawReq r)
    {
        var (rawLines, rows) = await invSvc.ParseAndValidateSerialPartCodeAsync(r.RawText);
        return Ok(new { rawLines, count = rows.Count, validCount = rows.Count(x => x.InputStatus == "1"), rows });
    }

    /// <summary>W4-2b. Lưu ghép Serial - Mã sản phẩm bộ (port 1:1 SerialNoPartCode.cshtml).</summary>
    [HttpPost("serial-balance/map-serial-part")]
    public async Task<IActionResult> SaveSerialPart([FromBody] SaveSerialPartCodeReq r)
    {
        var (ok, msg, errCode, saved) = await invSvc.SaveSerialNoPartCodeAsync(r.Rows ?? [], Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, count = saved.Count, items = saved.Select(ToSerialDto) });
    }

    /// <summary>W4-3. Tạo phiếu xuất kho không mã vạch PENDING (port 1:1 InvF_InventoryOutFG/Create.cshtml).</summary>
    [HttpPost("inv/out-fg/no-serial")]
    public async Task<IActionResult> CreateInvOutFGNoSerial([FromBody] CreateInvOutFGNoSerialReq r)
    {
        var (ok, msg, errCode, doc) = await invSvc.SaveInvOutFGAsync(
            r.IF_InvOutFGNo, r.InvCode, r.PMType, r.FormOutType ?? InvConst.FormOutType.KhongMaVach,
            r.Remark, r.Details ?? [], isUpdate: false, actor: Who(r.Actor));
        if (!ok || doc == null)
        {
            if (errCode == "InvF_InventoryOutFG_CheckDB_InvOutFGNoExist") return Conflict(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        var vm = await invSvc.GetInvOutFGForApproveAsync(doc.IF_InvOutFGNo);
        var h = vm!.Header;
        return Ok(new
        {
            ok, msg,
            h.Id, h.IF_InvOutFGNo, h.FormOutType, h.InvOutType, h.InvCode, h.DLCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvOutFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime,
            details = vm.Details
        });
    }

    /// <summary>W4-4a. Partial PUT cập nhật phiếu xuất kho không mã vạch PENDING — không wipe cột (port 1:1 InvF_InventoryOutFG/Update.cshtml).</summary>
    [HttpPut("inv/out-fg/{docNo}")]
    public async Task<IActionResult> PartialUpdateInvOutFG(string docNo, [FromBody] PartialUpdateInvOutFGReq r)
    {
        var (ok, msg, errCode, doc) = await invSvc.PartialUpdateInvOutFGAsync(docNo, r.Remark, r.InvCode, r.Details, Who(r.Actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        var vm = await invSvc.GetInvOutFGForApproveAsync(doc!.IF_InvOutFGNo);
        var h = vm!.Header;
        return Ok(new
        {
            ok, msg,
            h.Id, h.IF_InvOutFGNo, h.FormOutType, h.InvOutType, h.InvCode, h.DLCode, h.PMType,
            h.CreateDTimeSv, h.CreateBySv, h.ApprDTime, h.ApprBy, h.LUDTime, h.LUBy,
            h.IF_InvOutFGStatus, h.Remark, h.LogLUDTime, h.LogLUBy, h.CreateBy, h.UpdateBy, h.CreateDTime, h.UpdateDTime,
            details = vm.Details
        });
    }

    /// <summary>W4-4b. Xóa phiếu xuất kho không mã vạch PENDING.</summary>
    [HttpDelete("inv/out-fg/{docNo}")]
    public async Task<IActionResult> DeleteInvOutFG(string docNo, [FromQuery] string? actor)
    {
        var (ok, msg, errCode) = await invSvc.DeleteInvOutFGAsync(docNo, Who(actor));
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, docNo });
    }

    // =========================================================================
    // WAVE 5 — PORT 1:1 DANH MỤC Mst_Part & Mst_Dealer (100% CỘT NGUỒN)
    // =========================================================================

    [HttpGet("mst-parts")]
    public async Task<IActionResult> ListMstParts(
        [FromQuery] string? partCode, [FromQuery] string? partName, [FromQuery] string? partType,
        [FromQuery] string? pmType, [FromQuery] string? brandCode, [FromQuery] string? flagActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? projection = null)
    {
        if (projection == BalanceWorkspaceRead.Projection)
        {
            Response.Headers.CacheControl = "no-store";
            if (page != 1 || pageSize != 200 || new[] { partCode, partName, partType, pmType, brandCode, flagActive }.Any(s => !string.IsNullOrEmpty(s)))
                return BadRequest(new { error = "Phạm vi danh mục sản phẩm chưa hợp lệ." });
            var metadata = await BalanceWorkspaceRead.PartsAsync(db, tenant.OrgId, HttpContext.RequestAborted);
            return metadata == null ? Conflict(new { error = "Chưa xác định được danh mục sản phẩm hợp lệ." }) : Ok(metadata);
        }
        var res = await catSvc.SearchPartsAsync(partCode, partName, partType, pmType, brandCode, flagActive, page, pageSize);
        return Ok(new
        {
            res.TotalCount,
            res.TotalAll,
            res.TotalActive,
            res.TotalInactive,
            res.Page,
            res.PageSize,
            res.TotalPages,
            items = res.Items.Select(ToMstPartDto)
        });
    }

    [HttpGet("mst-parts/{partCode}")]
    public async Task<IActionResult> GetMstPart(string partCode)
    {
        var item = await catSvc.GetPartByCodeAsync(partCode);
        if (item == null) return NotFound(new { errorCode = "MstPart_NotFound", error = $"Sản phẩm '{partCode}' không có trong hệ thống!" });
        return Ok(ToMstPartDto(item));
    }

    [HttpPost("mst-parts")]
    public async Task<IActionResult> CreateMstPart([FromBody] MstPartSaveReq r)
    {
        var (ok, msg, errCode, entity) = await catSvc.CreatePartAsync(r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "MstPart_Add_PartCodeExist") return Conflict(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToMstPartDto(entity) });
    }

    [HttpPut("mst-parts/{partCode}")]
    public async Task<IActionResult> UpdateMstPart(string partCode, [FromBody] MstPartSaveReq r)
    {
        var (ok, msg, errCode, entity) = await catSvc.PartialUpdatePartAsync(partCode, r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "MstPart_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToMstPartDto(entity) });
    }

    [HttpDelete("mst-parts/{partCode}")]
    public async Task<IActionResult> DeleteMstPart(string partCode, [FromQuery] string? actor)
    {
        var (ok, msg, errCode) = await catSvc.DeletePartAsync(partCode, Who(actor));
        if (!ok)
        {
            if (errCode == "MstPart_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, partCode });
    }

    [HttpGet("mst-dealers")]
    public async Task<IActionResult> ListMstDealers(
        [FromQuery] string? dlCode, [FromQuery] string? dlName, [FromQuery] string? invCode,
        [FromQuery] string? pmType, [FromQuery] string? flagActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var res = await catSvc.SearchDealersAsync(dlCode, dlName, invCode, pmType, flagActive, page, pageSize);
        return Ok(new
        {
            res.TotalCount,
            res.TotalAll,
            res.TotalActive,
            res.TotalInactive,
            res.Page,
            res.PageSize,
            res.TotalPages,
            items = res.Items.Select(ToMstDealerDto)
        });
    }

    [HttpGet("mst-dealers/{dlCode}")]
    public async Task<IActionResult> GetMstDealer(string dlCode)
    {
        var item = await catSvc.GetDealerByCodeAsync(dlCode);
        if (item == null) return NotFound(new { errorCode = "MstDealer_NotFound", error = $"Mã đơn vị '{dlCode}' không có trong hệ thống!" });
        return Ok(ToMstDealerDto(item));
    }

    [HttpPost("mst-dealers")]
    public async Task<IActionResult> CreateMstDealer([FromBody] MstDealerSaveReq r)
    {
        var (ok, msg, errCode, entity) = await catSvc.CreateDealerAsync(r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "MstDealer_Add_DLCodeExist") return Conflict(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToMstDealerDto(entity) });
    }

    [HttpPut("mst-dealers/{dlCode}")]
    public async Task<IActionResult> UpdateMstDealer(string dlCode, [FromBody] MstDealerSaveReq r)
    {
        var (ok, msg, errCode, entity) = await catSvc.PartialUpdateDealerAsync(dlCode, r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "MstDealer_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToMstDealerDto(entity) });
    }

    [HttpDelete("mst-dealers/{dlCode}")]
    public async Task<IActionResult> DeleteMstDealer(string dlCode, [FromQuery] string? actor)
    {
        var (ok, msg, errCode) = await catSvc.DeleteDealerAsync(dlCode, Who(actor));
        if (!ok)
        {
            if (errCode == "MstDealer_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, dlCode });
    }

    private static object ToMstPartDto(MstPart p) => new
    {
        p.Id, p.PartCode, p.PartBarCode, p.PartName, p.PartNameFS, p.PartDesc,
        p.PartType, p.PartTypeName, p.PMType, p.BrandCode,
        p.PartUnitCodeStd, p.PartUnitCodeDefault,
        p.QtyMaxSt, p.QtyMinSt, p.QtyEffSt, p.UPIn, p.UPOut,
        p.FilePath, p.ImagePath, p.QtyEffMonth,
        p.PartOrigin, p.PartComponents, p.InstructionForUse, p.PartStorage,
        p.UrlMnfSequence, p.MnfStandard, p.PartStyle, p.PartIntroduction,
        p.FlagBOM, p.FlagVirtual, p.FlagInputLot, p.FlagInputSerial, p.FlagActive,
        p.RemarkForEffUsed, p.WarrantyType,
        p.LogLUDTime, p.LogLUBy, p.CreateBy, p.UpdateBy
    };

    private static object ToMstDealerDto(MstDealer d) => new
    {
        d.Id, d.DLCode, d.DLCodeParent, d.DLBUCode, d.DLBUPattern, d.DLLevel,
        d.InvCode, d.DLName, d.PMType, d.FlagRoot, d.SkycicSiteID,
        d.Remark, d.FlagActive, d.LogLUDTime, d.LogLUBy, d.CreateBy, d.UpdateBy
    };

    private static object ToSerialDto(InvInventoryBalanceSerial s) => new
    {
        s.Id, s.InvCode, s.PartCode, s.SerialNo, s.PMType, s.SerialNo_Actual, s.DLCode,
        s.PartLotNo, s.BoxNo, s.CanNo, s.AgentCode, s.SecretNo,
        s.WarrantyDateStart, s.PackageDate, s.ProductionDate,
        s.UserBox, s.UserCan, s.UserKCS, s.UserCheckPart,
        s.BlockStatus, s.FlagNG, s.FlagMap, s.FlagUI, s.FlagSales, s.FlagBox, s.FlagCan,
        s.FormInType, s.IF_InvInFGNo, s.FormOutType, s.IF_InvOutFGNo,
        s.LUDTime, s.LUBy, s.CreateDTimeSv, s.CreateBySv,
        s.InvDTime, s.InvBy, s.BoxDTime, s.BoxBy, s.CanDTime, s.CanBy, s.OutDTime, s.OutBy,
        s.RefNo_Type, s.RefNo_PK, s.LogLUDTime, s.LogLUBy, s.CreateBy, s.UpdateBy,
        s.OriginalInvCode, s.CreateDTime, s.UpdateDTime,
        s.FlagRecall, s.RecallReason, s.RecalledAt, s.RecalledBy,
        s.FlagPallet, s.PalletSSCC, s.PalletDTime, s.PalletBy
    };

    // =========================================================================
    // WAVE 6 FINAL — SysGroup (GetSysUser, GetSysModule, ShowDetailData),
    // InvF_InventoryInFG/ImportExcel, Home/LoadDistrict, pi/ShowPopupKhuyenmai
    // =========================================================================

    [HttpGet("sys-groups")]
    public async Task<IActionResult> ListSysGroups()
    {
        var list = await sysSvc.ListGroupsAsync();
        return Ok(list.Select(ToSysGroupDto));
    }

    [HttpGet("sys-groups/{code}")]
    public async Task<IActionResult> GetSysGroup(string code)
    {
        var item = await sysSvc.GetGroupAsync(code);
        if (item == null) return NotFound(new { errorCode = "SysGroup_NotFound", error = $"Nhóm '{code}' không tồn tại!" });
        return Ok(ToSysGroupDto(item));
    }

    [HttpPost("sys-groups")]
    public async Task<IActionResult> CreateSysGroup([FromBody] SysGroupSaveReq r)
    {
        var (ok, msg, errCode, entity) = await sysSvc.CreateGroupAsync(r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "SysGroup_Add_CodeExist") return Conflict(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToSysGroupDto(entity) });
    }

    [HttpPut("sys-groups/{code}")]
    public async Task<IActionResult> UpdateSysGroup(string code, [FromBody] SysGroupSaveReq r)
    {
        var (ok, msg, errCode, entity) = await sysSvc.PartialUpdateGroupAsync(code, r, Who(r.Actor));
        if (!ok || entity == null)
        {
            if (errCode == "SysGroup_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, item = ToSysGroupDto(entity) });
    }

    [HttpDelete("sys-groups/{code}")]
    public async Task<IActionResult> DeleteSysGroup(string code)
    {
        var (ok, msg, errCode) = await sysSvc.DeleteGroupAsync(code);
        if (!ok)
        {
            if (errCode == "SysGroup_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, code });
    }

    [HttpGet("sys-groups/{code}/users")]
    public async Task<IActionResult> GetSysGroupUsers(string code)
    {
        var grp = await sysSvc.GetGroupAsync(code);
        if (grp == null) return NotFound(new { errorCode = "SysGroup_NotFound", error = $"Nhóm '{code}' không tồn tại!" });
        var users = await sysSvc.GetUsersByGroupAsync(grp.Code);
        return Ok(new { groupCode = grp.Code, count = users.Count, items = users.Select(ToSysUserDto) });
    }

    [HttpPost("sys-groups/{code}/users")]
    public async Task<IActionResult> SaveSysGroupUsers(string code, [FromBody] SysGroupUsersReq r)
    {
        var userCodes = r.UserCodes ?? r.LstSysUserInGroup?.Select(x => x.UserCode).ToList() ?? [];
        var (ok, msg, errCode, saved) = await sysSvc.SaveUsersInGroupAsync(code, userCodes, Who(r.Actor));
        if (!ok)
        {
            if (errCode == "SysGroup_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, groupCode = code, count = saved.Count, items = saved.Select(x => new { x.GroupCode, x.UserCode, x.LogLUDTime, x.LogLUBy }) });
    }

    [HttpGet("sys-groups/{code}/modules")]
    public async Task<IActionResult> GetSysGroupModules(string code)
    {
        var grp = await sysSvc.GetGroupAsync(code);
        if (grp == null) return NotFound(new { errorCode = "SysGroup_NotFound", error = $"Nhóm '{code}' không tồn tại!" });
        var accesses = await sysSvc.GetAccessByGroupAsync(grp.Code);
        var allModules = await sysSvc.GetAllModulesAsync();
        var assignedSet = accesses.Select(a => a.ModuleCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Ok(new
        {
            groupCode = grp.Code,
            assignedCount = accesses.Count,
            assignedCodes = accesses.Select(a => a.ModuleCode).ToList(),
            modules = allModules.Select(m => new
            {
                m.Id, m.Code, m.Title, m.Description, m.ModuleType, m.ParentCode,
                assigned = assignedSet.Contains(m.Code)
            })
        });
    }

    [HttpPost("sys-groups/{code}/modules")]
    public async Task<IActionResult> SaveSysGroupModules(string code, [FromBody] SysGroupModulesReq r)
    {
        var moduleCodes = r.ModuleCodes ?? r.LstSysAccess?.Select(x => x.ModuleCode).ToList() ?? [];
        var (ok, msg, errCode, saved) = await sysSvc.SaveModulesInGroupAsync(code, moduleCodes, Who(r.Actor));
        if (!ok)
        {
            if (errCode == "SysGroup_NotFound") return NotFound(new { ok, errorCode = errCode, error = msg });
            return BadRequest(new { ok, errorCode = errCode, error = msg });
        }
        return Ok(new { ok, msg, groupCode = code, count = saved.Count, items = saved.Select(x => new { x.GroupCode, x.ModuleCode, x.LogLUDTime, x.LogLUBy }) });
    }

    [HttpGet("sys-users")]
    public async Task<IActionResult> ListActiveSysUsers()
    {
        var users = await sysSvc.GetActiveUsersAsync();
        return Ok(users.Select(ToSysUserDto));
    }

    [HttpGet("sys-modules")]
    public async Task<IActionResult> ListSysModules()
    {
        var mods = await sysSvc.GetAllModulesAsync();
        return Ok(mods.Select(m => new { m.Id, m.Code, m.Title, m.Description, m.ModuleType, m.ParentCode, m.LogLUDTime, m.LogLUBy, m.CreateBy, m.UpdateBy }));
    }

    [HttpPost("inv/in-fg/import-preview")]
    public async Task<IActionResult> PreviewInvInFGImport([FromBody] InvInFGImportPreviewReq r)
    {
        var (ok, msg, errCode, rows) = await sysSvc.ParseInvInFGImportAsync(null, null, r.RawCsv);
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, count = rows.Count, validCount = rows.Count(x => x.IsValid), rows });
    }

    /// <summary>Import Excel/CSV (multipart hoặc JSON) và tạo thẳng phiếu nhập kho thành phẩm (InvF_InventoryInFG/ImportExcel).</summary>
    [HttpPost("inv/in-fg/import-excel")]
    [Consumes("application/json")]
    public async Task<IActionResult> CommitInvInFGImportJson([FromBody] InvInFGImportCommitReq r)
    {
        var (ok, msg, errCode, rows) = await sysSvc.ParseInvInFGImportAsync(null, null, r.RawCsv);
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return await CreateImportedInFGAsync(rows, r.InvCode, r.Remark, r.AutoApprove, r.Actor);
    }

    [HttpPost("inv/in-fg/import-excel-file")]
    public async Task<IActionResult> CommitInvInFGImportFile(
        IFormFile? file, [FromForm] string? invCode, [FromForm] string? remark,
        [FromForm] bool autoApprove = false, [FromForm] string? actor = "api")
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { ok = false, errorCode = "InvF_InventoryInFG_Import_Empty", error = "Cần chọn file Excel/CSV." });
        using var stream = file.OpenReadStream();
        var (ok, msg, errCode, rows) = await sysSvc.ParseInvInFGImportAsync(stream, file.FileName, null);
        if (!ok) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return await CreateImportedInFGAsync(rows, invCode, remark, autoApprove, actor);
    }

    private async Task<IActionResult> CreateImportedInFGAsync(
        List<InvInFGImportRowVm> rows, string? invCode, string? remark, bool autoApprove, string? actor)
    {
        var validRows = rows.Where(x => x.IsValid).ToList();
        if (validRows.Count == 0)
            return BadRequest(new { ok = false, errorCode = "InvF_InventoryInFG_Import_NoValidRow", error = "Không có dòng sản phẩm hợp lệ để import.", rows });

        var dtls = validRows.Select(v => new InvFInventoryInFGDtlRowVm
        {
            PartCode = v.PartCode,
            Qty = v.Qty,
            ProductionDate = v.ProductionDate
        }).ToList();

        var who = string.IsNullOrWhiteSpace(actor) ? "api" : actor.Trim();
        var (okSave, msgSave, errSave, hdr) = await invSvc.SaveInvInFGAsync(
            null, invCode, null, InvConst.FormInType.Manual,
            string.IsNullOrWhiteSpace(remark) ? "Import Excel/CSV hàng loạt" : remark.Trim(),
            dtls, isUpdate: false, actor: who);
        if (!okSave || hdr == null)
            return BadRequest(new { ok = false, errorCode = errSave, error = msgSave });

        if (autoApprove)
        {
            var (okAppr, msgAppr, errAppr, apprHdr) = await invSvc.ApproveInvInFGAsync(hdr.IF_InvInFGNo, who);
            if (!okAppr || apprHdr == null)
                return BadRequest(new { ok = false, errorCode = errAppr, error = msgAppr });
            hdr = apprHdr;
        }

        return Ok(new
        {
            ok = true,
            msg = $"Import thành công {validRows.Count} dòng -> Phiếu {hdr.IF_InvInFGNo} ({hdr.IF_InvInFGStatus}).",
            docNo = hdr.IF_InvInFGNo,
            status = hdr.IF_InvInFGStatus,
            invCode = hdr.InvCode,
            count = validRows.Count,
            rows
        });
    }

    /// <summary>Tra cứu khuyến mãi &amp; điều kiện trúng thưởng (port 1:1 pi/ShowPopupKhuyenmai.cshtml).</summary>
    [HttpGet("pi/khuyen-mai")]
    public async Task<IActionResult> LookupPromotions([FromQuery] string? q, [FromQuery] string? serialNo, [FromQuery] bool includeInactive = false)
    {
        var list = await sysSvc.ListNotificationsAsync(activeOnly: !includeInactive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = q.Trim();
            list = list.Where(n =>
                (n.NotiFSNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                || (n.NotifyDesc?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                || (n.Remark?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        InvInventoryBalanceSerial? matchedSerial = null;
        if (!string.IsNullOrWhiteSpace(serialNo))
        {
            var s = serialNo.Trim().ToUpperInvariant();
            matchedSerial = await db.InvBalanceSerials.AsNoTracking()
                .FirstOrDefaultAsync(x => x.SerialNo_Actual.ToUpper() == s || x.SerialNo_Actual.ToUpper().EndsWith(s));
        }
        return Ok(new
        {
            company = "CÔNG TY CỔ PHẦN THƯƠNG MẠI VIGLACERA",
            count = list.Count,
            eligible = list.Any(n => n.FlagActive == "1"),
            serialInfo = matchedSerial == null ? null : new
            {
                matchedSerial.SerialNo_Actual,
                matchedSerial.PartCode,
                matchedSerial.WarrantyDateStart,
                matchedSerial.FlagRecall
            },
            items = list.Select(ToNotifyDto)
        });
    }

    [HttpGet("mst/provinces")]
    public async Task<IActionResult> ListProvinces()
    {
        var list = await sysSvc.ListProvincesAsync(activeOnly: true);
        return Ok(list.Select(p => new { p.Id, p.ProvinceCode, p.ProvinceName, p.FlagActive, p.Remark, p.LogLUDTime, p.LogLUBy, p.CreateBy, p.UpdateBy }));
    }

    [HttpGet("mst/districts")]
    public async Task<IActionResult> ListDistricts([FromQuery] string? provinceCode)
    {
        var list = await sysSvc.ListDistrictsAsync(provinceCode, activeOnly: true);
        return Ok(new
        {
            provinceCode = provinceCode ?? "",
            count = list.Count,
            items = list.Select(d => new { d.Id, d.ProvinceCode, d.DistrictCode, d.DistrictName, d.FlagActive, d.Remark, d.LogLUDTime, d.LogLUBy, d.CreateBy, d.UpdateBy })
        });
    }

    [HttpPost("mst/districts")]
    public async Task<IActionResult> SaveDistrict([FromBody] MstDistrictSaveReq r)
    {
        var (ok, msg, errCode, entity) = await sysSvc.SaveDistrictAsync(r, Who(r.Actor));
        if (!ok || entity == null) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, item = new { entity.Id, entity.ProvinceCode, entity.DistrictCode, entity.DistrictName, entity.FlagActive, entity.Remark, entity.LogLUDTime, entity.LogLUBy, entity.CreateBy, entity.UpdateBy } });
    }

    [AllowAnonymous]
    [HttpGet("notify-for-search")]
    public async Task<IActionResult> ListNotifyForSearch([FromQuery] bool includeInactive = false)
    {
        var list = await sysSvc.ListNotificationsAsync(activeOnly: !includeInactive);
        return Ok(new
        {
            count = list.Count,
            items = list.Select(ToNotifyDto)
        });
    }

    [HttpPost("notify-for-search")]
    public async Task<IActionResult> SaveNotifyForSearch([FromBody] MstNotifyForSearchSaveReq r)
    {
        var (ok, msg, errCode, entity) = await sysSvc.SaveNotificationAsync(r, Who(r.Actor));
        if (!ok || entity == null) return BadRequest(new { ok, errorCode = errCode, error = msg });
        return Ok(new { ok, msg, item = ToNotifyDto(entity) });
    }

    // =========================================================================
    // SPA HELPER ENDPOINTS (Lookup, Batch Serial Secret, Balance Month, Agent, Orgs)
    // =========================================================================

    [HttpGet("inv/secrets")]
    public async Task<IActionResult> ListInvSecrets([FromQuery] string? q)
    {
        var query = db.InvSecrets.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(s => EF.Functions.Like(s.SerialNo_Actual, pat) || EF.Functions.Like(s.SecretNo, pat));
        }
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToListAsync();
        return Ok(items.Select(s => new { s.Id, s.SerialNo_Actual, s.SecretNo, s.Remark, s.LogLUDTime, s.LogLUBy, s.CreateBy, s.UpdateBy }));
    }

    [HttpPost("inv/secrets/batch")]
    public async Task<IActionResult> BatchCreateInvSecrets([FromBody] BatchSecretReq r)
    {
        var count = Math.Clamp(r.Count, 1, 100);
        var startNo = Math.Max(1, r.StartNo);
        var prefix = string.IsNullOrWhiteSpace(r.Prefix) ? $"{InvConst.PrefixSerial}VGC{DateTime.Now:yyyy}" : r.Prefix.Trim();
        var secPrefix = string.IsNullOrWhiteSpace(r.SecretPrefix) ? "SEC" : r.SecretPrefix.Trim();
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var actor = string.IsNullOrWhiteSpace(r.Actor) ? "api" : r.Actor.Trim();

        var existingSet = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync())
            .Select(x => x.ToUpperInvariant()).ToHashSet();

        var created = new List<InvInventorySecret>();
        int skipped = 0;
        for (var i = 0; i < count; i++)
        {
            var num = startNo + i;
            var ser = $"{prefix}{num:D4}";
            if (existingSet.Contains(ser.ToUpperInvariant())) { skipped++; continue; }
            var entity = new InvInventorySecret
            {
                SerialNo_Actual = ser,
                SecretNo = $"{secPrefix}{DateTime.Now:yyyy}{num:D4}",
                Remark = string.IsNullOrWhiteSpace(r.Remark) ? "Sinh dải serial tự động" : r.Remark.Trim(),
                LogLUDTime = nowStr,
                LogLUBy = actor,
                CreateBy = actor,
                UpdateBy = actor
            };
            db.InvSecrets.Add(entity);
            existingSet.Add(ser.ToUpperInvariant());
            created.Add(entity);
        }
        await db.SaveChangesAsync();
        return Ok(new
        {
            ok = true,
            added = created.Count,
            skipped,
            msg = $"Đã sinh {created.Count} mã serial bí mật" + (skipped > 0 ? $" (bỏ qua {skipped} mã trùng)." : "."),
            items = created.Select(s => new { s.Id, s.SerialNo_Actual, s.SecretNo, s.Remark, s.LogLUDTime, s.LogLUBy })
        });
    }

    [HttpGet("inv/err-maps")]
    public async Task<IActionResult> ListErrMaps()
    {
        var list = await db.InvErrMaps.AsNoTracking().OrderBy(e => e.ErrMapCode).ToListAsync();
        return Ok(list.Select(e => new { e.Id, e.ErrMapCode, e.ErrMapName, e.Remark, e.LogLUDTime, e.LogLUBy }));
    }

    [HttpGet("inv/balance-month")]
    public async Task<IActionResult> ListBalanceMonth([FromQuery] string? month, [FromQuery] string? invCode, [FromQuery] string? partCode)
    {
        var q = db.InvBalanceMonthDtls.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(month))
        {
            var m = month.Trim().Length == 7 ? month.Trim() + "-01" : month.Trim();
            q = q.Where(x => x.InvBalMonth == m);
        }
        if (!string.IsNullOrWhiteSpace(invCode)) { var u = invCode.Trim().ToUpperInvariant(); q = q.Where(x => x.InvCode.ToUpper() == u); }
        if (!string.IsNullOrWhiteSpace(partCode)) { var u = partCode.Trim().ToUpperInvariant(); q = q.Where(x => x.PartCode.ToUpper() == u); }
        var rows = await q.AsNoTracking().OrderByDescending(x => x.InvBalMonth).ThenBy(x => x.InvCode).ThenBy(x => x.PartCode).Take(200).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.Id, x.InvBalMonth, x.InvCode, x.PartCode, x.QtyInvBegin, x.QtyIn, x.QtyOut, x.QtyInvEnd,
            x.Remark, x.LUDTime, x.LUBy, x.CreateDTime, x.CreateBy, x.UpdateDTime, x.UpdateBy
        }));
    }

    [HttpGet("mst/part-lookups")]
    public async Task<IActionResult> GetPartLookups()
    {
        var partTypes = await catSvc.GetPartTypesAsync();
        var partUnits = await catSvc.GetPartUnitsAsync();
        var pmTypes = await catSvc.GetPartMaterialTypesAsync();
        var brands = await catSvc.GetBrandsAsync();
        var warranties = await catSvc.GetWarrantyTypesAsync();
        var inventories = await catSvc.GetInventoriesAsync();
        var dealers = await catSvc.GetActiveDealersAsync();
        return Ok(new
        {
            partTypes = partTypes.Select(x => new { x.PartType, x.PartTypeName }),
            partUnits = partUnits.Select(x => new { x.PartUnitCode, x.PartUnitName, x.FlagUnitStd }),
            partMaterialTypes = pmTypes.Select(x => new { x.PMType, x.PMTypeName }),
            brands = brands.Select(x => new { x.BrandCode, x.BrandName }),
            warrantyTypes = warranties.Select(x => new { x.WarrantyType, x.WarrantyName }),
            inventories = inventories.Select(x => new { x.InvCode, x.InvName, x.InvType }),
            dealers = dealers.Select(x => new { x.DLCode, x.DLName, x.InvCode, x.PMType })
        });
    }

    [HttpPost("mst/agents")]
    public async Task<IActionResult> CreateMstAgent([FromBody] MstAgent r)
    {
        if (string.IsNullOrWhiteSpace(r.AgentCode) || string.IsNullOrWhiteSpace(r.AgentName))
            return BadRequest(new { error = "Cần AgentCode và AgentName." });
        r.AgentCode = r.AgentCode.Trim().ToUpperInvariant();
        if (await db.MstAgents.AnyAsync(a => a.AgentCode.ToUpper() == r.AgentCode))
            return Conflict(new { error = $"AgentCode '{r.AgentCode}' đã tồn tại." });
        r.FlagActive = string.IsNullOrWhiteSpace(r.FlagActive) ? "1" : r.FlagActive.Trim();
        r.LogLUDTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        r.LogLUBy ??= "api";
        r.CreateBy ??= "api";
        r.UpdateBy ??= "api";
        db.MstAgents.Add(r);
        await db.SaveChangesAsync();
        return Ok(new { r.Id, r.AgentCode, r.ProvinceCode, r.DistrictCode, r.AgentName, r.AgentAddress, r.FlagActive, r.LogLUDTime, r.LogLUBy, r.CreateBy, r.UpdateBy });
    }

    [HttpGet("orgs")]
    public async Task<IActionResult> ListOrgs()
    {
        // Khóa kết nối của tổ chức là bí mật: chỉ quản trị thấy danh sách, khóa luôn được che.
        var all = User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
        var orgs = await db.Orgs.IgnoreQueryFilters().AsNoTracking().Where(o => all || o.Id == tenant.OrgId).OrderBy(o => o.CreatedAt).ToListAsync();
        return Ok(new
        {
            currentOrgId = tenant.OrgId,
            canSwitch = all,
            items = orgs.Select(o => new { o.Id, o.Name, apiKey = MaskKey(o.ApiKey), o.CreatedAt, isCurrent = o.Id == tenant.OrgId })
        });
    }

    private static string MaskKey(string? k) => string.IsNullOrWhiteSpace(k) ? "" : k.Length <= 6 ? "****" : $"{k[..6]}****";

    [HttpPost("orgs/switch")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> SwitchOrg([FromBody] SwitchOrgReq r)
    {
        if (r.OrgId == null && string.IsNullOrWhiteSpace(r.ApiKey))
        {
            Response.Cookies.Delete(TenantContext.CookieName);
            Response.Cookies.Delete("org_name");
            return Ok(new { ok = true, apiKey = MaskKey(TenantContext.DefaultApiKey), msg = "Đã đặt lại về tổ chức mặc định." });
        }
        var org = await db.Orgs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(o => r.OrgId != null ? o.Id == r.OrgId : o.ApiKey == r.ApiKey!.Trim());
        if (org == null) return NotFound(new { error = "Không tìm thấy tổ chức." });
        var opts = new CookieOptions { IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(30) };
        Response.Cookies.Append(TenantContext.CookieName, org.ApiKey, opts);
        Response.Cookies.Append("org_name", org.Name, opts);
        return Ok(new { ok = true, orgId = org.Id, name = org.Name, apiKey = MaskKey(org.ApiKey), msg = $"Đã chuyển sang \"{org.Name}\"." });
    }

    private static object ToSysGroupDto(SysGroup g) => new
    {
        g.Id, g.Code, g.DLCode, g.Description, g.Enable, g.FlagActive, g.LogLUDTime, g.LogLUBy, g.CreateBy, g.UpdateBy
    };

    private static object ToSysUserDto(SysUser u) => new
    {
        u.Id, u.Code, u.UserType, u.DLCode, u.Email, u.FullName, u.PhoneNo,
        u.SysAdmin, u.Enable, u.Lockout, u.LockoutDate, u.Language, u.Avatar,
        u.LogLUDTime, u.LogLUBy, u.CreateBy, u.UpdateBy
    };

    private static object ToNotifyDto(MstNotifyForSearch n) => new
    {
        n.Id, n.NotiFSNo, n.NetworkID, n.OrgID, n.NotifyDesc, n.EffDateStart, n.EffDateEnd,
        n.ESNotifyID, n.CreateDTimeUTC, n.CreateBy, n.LUDTimeUTC, n.LUBy, n.FlagActive,
        n.Remark, n.LogLUDTimeUTC, n.LogLUBy, n.FunctionActionType, n.ELTSObjectId
    };
}

public record DashDto(int Products, int Units, int Events, int Completed, List<ByStageDto> ByStage);
public record ByStageDto(int Stage, string StageText, int Count);

public class ProductReq { public string Name { get; set; } = ""; public string? Code { get; set; } public string? Origin { get; set; } public string? Manufacturer { get; set; } }
public class UnitReq { public int ProductId { get; set; } public string? LotNo { get; set; } public List<EventReq>? Events { get; set; } }
public class BatchUnitsReq { public int ProductId { get; set; } public string? LotPrefix { get; set; } public int StartNo { get; set; } = 1; public int Count { get; set; } = 5; public List<EventReq>? Events { get; set; } }
public class EventReq { public int Type { get; set; } public string? Location { get; set; } public string? Actor { get; set; } public string? Note { get; set; } }
public class BatchEventsReq { public List<EventReq>? Events { get; set; } }
public class BatchSecretReq { public string? Prefix { get; set; } public string? SecretPrefix { get; set; } public int StartNo { get; set; } = 100; public int Count { get; set; } = 10; public string? Remark { get; set; } public string? Actor { get; set; } }
public class SwitchOrgReq { public Guid? OrgId { get; set; } public string? ApiKey { get; set; } }

public class CreateInvInFGReq
{
    public string? IF_InvInFGNo { get; set; }
    public string? FormInType { get; set; }
    public string? InvInType { get; set; }
    public string? DLCode { get; set; }
    public string? InvCode { get; set; }
    public string? PMType { get; set; }
    public string? CreateDTimeSv { get; set; }
    public string? CreateBySv { get; set; }
    public string? IF_InvInFGStatus { get; set; }
    public string? Remark { get; set; }
    public string PartCode { get; set; } = "";
    public double Qty { get; set; }
    public string? ProductionDate { get; set; }
    public List<InvFInventoryInFGDtlRowVm>? Details { get; set; }
}

public class CreateInvOutFGReq
{
    public string? IF_InvOutFGNo { get; set; }
    public string? FormOutType { get; set; }
    public string? InvOutType { get; set; }
    public string? InvCode { get; set; }
    public string? DLCode { get; set; }
    public string? PMType { get; set; }
    public string? CreateDTimeSv { get; set; }
    public string? CreateBySv { get; set; }
    public string? IF_InvOutFGStatus { get; set; }
    public string? Remark { get; set; }
    public string PartCode { get; set; } = "";
    public string AgentCode { get; set; } = "";
    public List<string> SerialNos { get; set; } = [];
}

public class UpsertBalanceMonthReq
{
    public string InvBalMonth { get; set; } = "";
    public string? InvCode { get; set; }
    public string PartCode { get; set; } = "";
    public double QtyInvBegin { get; set; }
    public double QtyIn { get; set; }
    public double QtyOut { get; set; }
    public double? QtyInvEnd { get; set; }
    public string? Remark { get; set; }
    public string? LUBy { get; set; }
}

public class ScanParseReq { public string? RawText { get; set; } public string? UserBox { get; set; } }
public class SavePartBoxCanReq { public string? UserBox { get; set; } public string? Actor { get; set; } public List<SerialNoPartBoxCanRow>? Rows { get; set; } }
public class ScanReplaceReq { public string? RawText { get; set; } public bool IsSenVoi { get; set; } = true; }
public class SaveCanBoxReplaceReq
{
    public string? DTimeImport { get; set; }
    public bool IsSenVoi { get; set; } = true;
    public bool IsDataError { get; set; }
    public string? Actor { get; set; }
    public List<CanReplaceItem>? CanCurrents { get; set; }
    public List<CanReplaceItem>? CanReplaces { get; set; }
    public List<BoxReplaceItem>? BoxCurrents { get; set; }
    public List<BoxReplaceItem>? BoxReplaces { get; set; }
}
public class ScanRawReq { public string? RawText { get; set; } }
public class SaveBoxNoCanNoReq { public string? UserCan { get; set; } public string? UserKCS { get; set; } public string? Actor { get; set; } public List<BoxNoCanNoRow>? Rows { get; set; } }
public class SaveOutInvReq { public string? Actor { get; set; } public List<OutInvSerialDtlRow>? Details { get; set; } }
public class PartialUpdateInvInFGReq { public string? Remark { get; set; } public string? InvCode { get; set; } public string? Actor { get; set; } public List<PartialInvInFGDtlReq>? Details { get; set; } }
public class SaveSerialBoxPartReq { public string? UserBox { get; set; } public string? Actor { get; set; } public List<SerialNoBoxPartRow>? Rows { get; set; } }
public class ScanCanPartReq { public string? RawText { get; set; } public string? UserCan { get; set; } public string? UserKCS { get; set; } }
public class SaveSerialCanPartReq { public string? UserCan { get; set; } public string? UserKCS { get; set; } public string? Actor { get; set; } public List<SerialNoCanPartRow>? Rows { get; set; } }
public class SaveSerialCanNoReq { public string? UserCan { get; set; } public string? UserKCS { get; set; } public string? Actor { get; set; } public List<SerialNoCanNoRow>? Rows { get; set; } }
public class SaveSerialPartCodeReq { public string? Actor { get; set; } public List<SerialNoPartCodeRow>? Rows { get; set; } }
public class CreateInvOutFGNoSerialReq
{
    public string? IF_InvOutFGNo { get; set; }
    public string? FormOutType { get; set; }
    public string? InvCode { get; set; }
    public string? PMType { get; set; }
    public string? Remark { get; set; }
    public string? Actor { get; set; }
    public List<InvFInventoryOutFGDtlRowVm>? Details { get; set; }
}
public class PartialUpdateInvOutFGReq { public string? Remark { get; set; } public string? InvCode { get; set; } public string? Actor { get; set; } public List<PartialInvOutFGDtlReq>? Details { get; set; } }
public class InvInFGImportPreviewReq { public string? RawCsv { get; set; } }
public class RecallReq { public string? FlagRecall { get; set; } public string? RecallReason { get; set; } public string? Actor { get; set; } }
