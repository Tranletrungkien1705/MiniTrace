using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;
using MiniTrace.Models;

namespace MiniTrace.Services;

public interface IInventoryReportAndSerialService
{
    Task<List<MstPart>> GetActivePartsAsync();
    Task<List<MstAgent>> GetActiveAgentsAsync();
    Task<List<MstInventory>> GetActiveInventoriesAsync();
    Task<List<RptInvFInventoryOutFGSumRow>> GetRptInvFInventoryOutFGSumAsync(string? partCode, string? agentCode, string? fromDate, string? toDate);
    Task<List<RptInvFInventoryInFGSumRow>> GetRptInvFInventoryInFGSumAsync(string? partCode, string? fromDate, string? toDate);
    Task<List<RptInventoryBalanceMonthRow>> GetRptInvInventoryBalanceMonthAsync(string? fmonth, string? tmonth);
    Task<List<RptInvBalanceSerialRow>> GetRptInvBalanceSerialAsync(string? partCode, string? invCode = null);
    Task AdjustInventoryBalanceAsync(string invCode, string partCode, double deltaQty, string actor);
    Task AdjustInventoryBalanceAsync(string invCode, string partCode, double deltaTotalOk, double deltaPlanTotal, string actor);
    void RecordInventoryTx(string invCode, string partCode, double qtyDelta, string functionName, string refType, string refCode, string remark, string actor, string? createDTimeSv = null);
    void RecordInventoryTx(string invCode, string partCode, double qtyChTotalOk, double qtyPlanChTotal, string functionName, string refType, string refCode, string remark, string actor, string? createDTimeSv = null);

    Task<(List<string> RawLines, List<SerialNoPartBoxCanRow> Rows)> ParseAndValidatePartBoxCanAsync(string? rawText, string? userBox);
    Task<(bool Ok, string Message, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialNoPartBoxCanAsync(List<SerialNoPartBoxCanRow> rows, string userBox, string actor);

    Task<CanBoxReplaceCalcVm> ParseAndValidateCanBoxReplaceAsync(string? rawText, bool isSenVoi);
    Task<(bool Ok, string Message, List<InvCanBoxReplaceLog> Logs)> SaveCanBoxReplaceAsync(CanBoxReplaceCalcVm vm, string actor);

    // Wave 2 — 4 màn hình quét ghép/xuất/điều chuyển Inv_InventoryBalanceSerial
    Task<(List<string> RawLines, List<BoxNoCanNoRow> Rows)> ParseAndValidateBoxNoCanNoAsync(string? rawText);
    Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Updated)> SaveBoxNoCanNoAsync(List<BoxNoCanNoRow> rows, string userCan, string userKcs, string actor);

    Task<(List<string> RawLines, List<OutInvRow> Rows)> ParseAndValidateOutInvAsync(string? rawText, bool allowBox);
    Task<(bool Ok, string Message, string? ErrorCode, string? OutDocNo, List<InvInventoryBalanceSerial> Updated)> SaveOutInvAsync(List<OutInvSerialDtlRow> details, string actor);

    Task<(List<string> RawLines, List<OutInvRow> Rows)> ParseAndValidateOutInvMoveAsync(string? rawText);
    Task<(bool Ok, string Message, string? ErrorCode, string? OutDocNo, string? InDocNo, List<InvInventoryBalanceSerial> Updated)> SaveOutInvMoveAsync(List<OutInvSerialDtlRow> details, string actor);

    // Wave 3 — InvF_InventoryOutFG/Approve, InvF_InventoryInFG/Create & Update, SerialNoBoxPartCode, SerialNoCanNoPartCode
    Task<List<InvFInventoryOutFG>> ListInvOutFGsAsync(string? status = null);
    Task<InvFInventoryOutFGVm?> GetInvOutFGForApproveAsync(string? ifInvOutFGNo);
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> ApproveInvOutFGAsync(string ifInvOutFGNo, string actor);

    Task<string> GenerateNextInvInFGNoAsync();
    Task<List<InvFInventoryInFG>> ListInvInFGsAsync(string? status = null);
    Task<InvFInventoryInFGVm?> GetInvInFGAsync(string? ifInvInFGNo);
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> SaveInvInFGAsync(string? ifInvInFGNo, string? invCode, string? pmType, string? formInType, string? remark, List<InvFInventoryInFGDtlRowVm> details, bool isUpdate, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> PartialUpdateInvInFGAsync(string ifInvInFGNo, string? remark, string? invCode, List<PartialInvInFGDtlReq>? details, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> ApproveInvInFGAsync(string ifInvInFGNo, string actor);

    Task<(List<string> RawLines, List<SerialNoBoxPartRow> Rows)> ParseAndValidateSerialBoxPartAsync(string? rawText, string? userBox);
    Task<(bool Ok, string Message, string? ErrorCode, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialBoxPartAsync(List<SerialNoBoxPartRow> rows, string userBox, string actor);

    Task<(List<string> RawLines, List<SerialNoCanPartRow> Rows)> ParseAndValidateSerialCanPartAsync(string? rawText, string? userCan, string? userKcs);
    Task<(bool Ok, string Message, string? ErrorCode, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialCanPartAsync(List<SerialNoCanPartRow> rows, string userCan, string userKcs, string actor);

    // Wave 4 — SerialNoCanNo, SerialNoPartCode, InvF_InventoryOutFG/Create & Update, InvF_InventoryInFG/Index & Delete
    Task<(List<string> RawLines, List<SerialNoCanNoRow> Rows)> ParseAndValidateSerialCanNoAsync(string? rawText, string? userCan, string? userKcs);
    Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Updated)> SaveSerialNoCanNoAsync(List<SerialNoCanNoRow> rows, string userCan, string userKcs, string actor);

    Task<(List<string> RawLines, List<SerialNoPartCodeRow> Rows)> ParseAndValidateSerialPartCodeAsync(string? rawText);
    Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Saved)> SaveSerialNoPartCodeAsync(List<SerialNoPartCodeRow> rows, string actor);

    Task<string> GenerateNextInvOutFGNoAsync();
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> SaveInvOutFGAsync(string? ifInvOutFGNo, string? invCode, string? pmType, string? formOutType, string? remark, List<InvFInventoryOutFGDtlRowVm> details, bool isUpdate, string actor);
    Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> PartialUpdateInvOutFGAsync(string ifInvOutFGNo, string? remark, string? invCode, List<PartialInvOutFGDtlReq>? details, string actor);
    Task<(bool Ok, string Message, string? ErrorCode)> DeleteInvOutFGAsync(string ifInvOutFGNo, string actor);

    Task<List<InvFInventoryInFG>> SearchInvInFGsAsync(string? docNo, string? partCode, string? fromDate, string? toDate, string? status);
    Task<PagedCatalogResult<InvFInventoryInFG>> SearchInvInFGsPagedAsync(string? docNo, string? partCode, string? fromDate, string? toDate, string? status, int page = 1, int pageSize = 20);
    Task<(bool Ok, string Message, string? ErrorCode)> DeleteInvInFGAsync(string ifInvInFGNo, string actor);

    string BuildCsv<T>(IEnumerable<T> items, (string Header, Func<T, object?> Getter)[] columns);
}

public class InventoryReportAndSerialService(AppDbContext db) : IInventoryReportAndSerialService
{
    private static int _docSeq;
    private static string U(string? s) => (s ?? "").Trim().ToUpperInvariant();
    private static string NextDocNo(string prefix)
        => $"{prefix}{DateTime.Now:yyMMddHHmmssfff}{System.Threading.Interlocked.Increment(ref _docSeq) % 1000:000}";

    public Task<List<MstPart>> GetActivePartsAsync() =>
        db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active)
            .OrderBy(p => p.PartCode).ToListAsync();

    public Task<List<MstAgent>> GetActiveAgentsAsync() =>
        db.MstAgents.AsNoTracking().Where(a => a.FlagActive == InvConst.Flag.Active)
            .OrderBy(a => a.AgentCode).ToListAsync();

    public Task<List<MstInventory>> GetActiveInventoriesAsync() =>
        db.MstInventories.AsNoTracking().Where(i => i.FlagActive == InvConst.Flag.Active)
            .OrderBy(i => i.InvCode).ToListAsync();

    public Task AdjustInventoryBalanceAsync(string invCode, string partCode, double deltaQty, string actor)
        => AdjustInventoryBalanceAsync(invCode, partCode, deltaQty, deltaQty, actor);

    /// <summary>
    /// Mô hình tồn kho 2 lớp chuẩn LIVE SQL (*_New20180120):
    /// - deltaTotalOk: biến động tồn đã gắn tem (QtyTotalOK / QtyAvailOK)
    /// - deltaPlanTotal: biến động tồn kế hoạch tổng (QtyPlanTotal / QtyPlanAvail)
    /// </summary>
    public async Task AdjustInventoryBalanceAsync(string invCode, string partCode, double deltaTotalOk, double deltaPlanTotal, string actor)
    {
        var inv = string.IsNullOrWhiteSpace(invCode) ? InvConst.DefaultInvCode : invCode.Trim().ToUpperInvariant();
        var part = (partCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(part) || (Math.Abs(deltaTotalOk) < 0.0001 && Math.Abs(deltaPlanTotal) < 0.0001)) return;

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var bal = await db.InvBalances.FirstOrDefaultAsync(x =>
            x.InvCode.ToUpper() == inv && x.PartCode.ToUpper() == part);

        if (bal == null)
        {
            var qtyOk = Math.Max(0, deltaTotalOk);
            var qtyPlan = Math.Max(0, deltaPlanTotal);
            db.InvBalances.Add(new InvInventoryBalance
            {
                InvCode = inv,
                PartCode = part,
                QtyTotalOK = qtyOk,
                QtyAvailOK = qtyOk,
                QtyPlanTotal = qtyPlan,
                QtyPlanAvail = qtyPlan,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who,
                CreateDTime = now,
                UpdateDTime = now
            });
        }
        else
        {
            bal.QtyTotalOK = Math.Max(0, bal.QtyTotalOK + deltaTotalOk);
            bal.QtyAvailOK = Math.Max(0, bal.QtyAvailOK + deltaTotalOk);
            bal.QtyPlanTotal = Math.Max(0, bal.QtyPlanTotal + deltaPlanTotal);
            bal.QtyPlanAvail = Math.Max(0, bal.QtyPlanAvail + deltaPlanTotal);
            bal.LogLUDTime = nowStr;
            bal.LogLUBy = who;
            bal.UpdateBy = who;
            bal.UpdateDTime = now;
        }
    }

    public void RecordInventoryTx(
        string invCode, string partCode, double qtyDelta, string functionName,
        string refType, string refCode, string remark, string actor, string? createDTimeSv = null)
        => RecordInventoryTx(invCode, partCode, qtyDelta, qtyDelta, functionName, refType, refCode, remark, actor, createDTimeSv);

    public void RecordInventoryTx(
        string invCode, string partCode, double qtyChTotalOk, double qtyPlanChTotal, string functionName,
        string refType, string refCode, string remark, string actor, string? createDTimeSv = null)
    {
        if (Math.Abs(qtyChTotalOk) < 0.0001 && Math.Abs(qtyPlanChTotal) < 0.0001) return;
        var now = DateTime.Now;
        var nowStr = string.IsNullOrWhiteSpace(createDTimeSv) ? now.ToString("yyyy-MM-dd HH:mm:ss") : createDTimeSv.Trim();
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        db.InvTransactions.Add(new InvInventoryTransaction
        {
            AutoId = NextDocNo("TX"),
            InvCode = string.IsNullOrWhiteSpace(invCode) ? InvConst.DefaultInvCode : invCode.Trim().ToUpperInvariant(),
            PartCode = (partCode ?? "").Trim().ToUpperInvariant(),
            QtyChTotalOK = qtyChTotalOk,
            QtyPlanChTotal = qtyPlanChTotal,
            Remark = remark,
            CreateDTimeSv = nowStr,
            CreateBySv = who,
            FunctionName = functionName,
            RefType = refType,
            RefCode00 = refCode,
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who,
            CreateDTime = now,
            UpdateDTime = now
        });
    }

    private void RecordSerialMapHistory(
        string flowCode, string screenName, string? docNo, string? invCode, string? partCode,
        string? serialActual, string? boxNo, string? canNo, string? agentCode, string actor, string? note = null)
    {
        db.InvSerialMapHistories.Add(new InvSerialMapHistory
        {
            FlowCode = flowCode,
            ScreenName = screenName,
            DocNo = docNo,
            InvCode = string.IsNullOrWhiteSpace(invCode) ? InvConst.DefaultInvCode : invCode.Trim().ToUpperInvariant(),
            PartCode = partCode,
            SerialNo_Actual = serialActual,
            BoxNo = boxNo,
            CanNo = canNo,
            AgentCode = agentCode,
            InputStatus = "1",
            Actor = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim(),
            CreatedAt = DateTime.Now,
            Note = note
        });
    }

    // =========================================================================
    // WAVE 2 — MÀN 5: Báo cáo tồn kho hiện tại (RptInvBalanceSerial.cshtml)
    // Nguồn canonical: ReportsController.cs:263-380 (Inv_InventoryBalance INNER JOIN Mst_Part)
    // =========================================================================
    public async Task<List<RptInvBalanceSerialRow>> GetRptInvBalanceSerialAsync(string? partCode, string? invCode = null)
    {
        var q = db.InvBalances.AsNoTracking().AsQueryable();
        var partUpper = U(partCode);
        var invUpper = U(invCode);
        if (!string.IsNullOrEmpty(partUpper))
            q = q.Where(x => x.PartCode.ToUpper() == partUpper);
        if (!string.IsNullOrEmpty(invUpper))
            q = q.Where(x => x.InvCode.ToUpper() == invUpper);

        var balances = await q.AsNoTracking().OrderByDescending(x => x.CreateDTime).ThenBy(x => x.InvCode).ThenBy(x => x.PartCode).ToListAsync();
        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var invs = (await db.MstInventories.AsNoTracking().ToListAsync())
            .GroupBy(i => U(i.InvCode)).ToDictionary(g => g.Key, g => g.First());

        var rows = new List<RptInvBalanceSerialRow>();
        foreach (var b in balances)
        {
            // INNER JOIN Mst_Part theo canonical SearchInput
            if (!parts.TryGetValue(U(b.PartCode), out var mp)) continue;
            invs.TryGetValue(U(b.InvCode), out var mi);
            rows.Add(new RptInvBalanceSerialRow
            {
                InvCode = b.InvCode,
                InvName = mi?.InvName ?? b.InvCode,
                PartCode = mp.PartCode,
                PartName = mp.PartName,
                PartType = mp.PartType,
                QtyTotalOK = b.QtyTotalOK,
                QtyBlockOK = b.QtyBlockOK,
                QtyAvailOK = b.QtyAvailOK,
                QtyTotalNG = b.QtyTotalNG,
                QtyBlockNG = b.QtyBlockNG,
                QtyAvailNG = b.QtyAvailNG,
                QtyPlanTotal = b.QtyPlanTotal,
                QtyPlanBlock = b.QtyPlanBlock,
                QtyPlanAvail = b.QtyPlanAvail,
                CreateDTime = b.CreateDTime,
                UpdateDTime = b.UpdateDTime
            });
        }
        return rows;
    }

    // =========================================================================
    // MÀN 1: Báo cáo xuất kho (RptInvFInventoryOutFGSum.cshtml)
    // Nguồn canonical: InvFInventoryOutFGProvider.cs:2092-2155 (INNER JOIN MstPart & MstAgent, exact match)
    // =========================================================================
    public async Task<List<RptInvFInventoryOutFGSumRow>> GetRptInvFInventoryOutFGSumAsync(
        string? partCode, string? agentCode, string? fromDate, string? toDate)
    {
        var fromCur = string.IsNullOrWhiteSpace(fromDate) ? "1900-01-01 00:00:00" : $"{fromDate.Trim()} 00:00:00";
        var toCur = string.IsNullOrWhiteSpace(toDate) ? "2100-01-01 23:59:59" : $"{toDate.Trim()} 23:59:59";
        var partUpper = U(partCode);
        var agentUpper = U(agentCode);

        var outDocs = await db.InvOutFGs.AsNoTracking()
            .Where(o => o.IF_InvOutFGStatus == InvConst.DocStatus.Approve
                     && string.Compare(o.CreateDTimeSv, fromCur) >= 0
                     && string.Compare(o.CreateDTimeSv, toCur) <= 0)
            .ToListAsync();
        if (outDocs.Count == 0) return [];

        var docMap = outDocs.ToDictionary(d => U(d.IF_InvOutFGNo), d => d);
        var docNos = outDocs.Select(d => d.IF_InvOutFGNo).ToList();

        var dtlQuery = db.InvOutFGDtls.AsNoTracking()
            .Where(d => docNos.Contains(d.IF_InvOutFGNo));
        if (!string.IsNullOrEmpty(partUpper))
            dtlQuery = dtlQuery.Where(d => d.PartCode.ToUpper() == partUpper);
        var dtls = await dtlQuery.ToListAsync();
        if (dtls.Count == 0) return [];

        var serialQuery = db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.IF_InvOutFGNo != null && docNos.Contains(s.IF_InvOutFGNo));
        if (!string.IsNullOrEmpty(partUpper))
            serialQuery = serialQuery.Where(s => s.PartCode.ToUpper() == partUpper);
        if (!string.IsNullOrEmpty(agentUpper))
            serialQuery = serialQuery.Where(s => s.AgentCode != null && s.AgentCode.ToUpper() == agentUpper);
        var serials = await serialQuery.AsNoTracking().ToListAsync();

        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var agents = (await db.MstAgents.AsNoTracking().ToListAsync())
            .GroupBy(a => U(a.AgentCode)).ToDictionary(g => g.Key, g => g.First());

        var dtlKeys = dtls.Select(d => (Doc: U(d.IF_InvOutFGNo), Part: U(d.PartCode))).ToHashSet();

        // Đúng truy vấn canonical (InvFInventoryOutFGProvider.cs:2147-2150):
        // INNER JOIN MstPart & MstAgent + COUNT(SerialNo_Actual) nhóm theo (InvCode, DLCode, PartCode, AgentCode)
        var rows = new List<RptInvFInventoryOutFGSumRow>();
        var grouped = serials
            .Where(s => !string.IsNullOrWhiteSpace(s.IF_InvOutFGNo)
                     && docMap.ContainsKey(U(s.IF_InvOutFGNo))
                     && dtlKeys.Contains((U(s.IF_InvOutFGNo), U(s.PartCode)))
                     && parts.ContainsKey(U(s.PartCode))
                     && !string.IsNullOrWhiteSpace(s.AgentCode)
                     && agents.ContainsKey(U(s.AgentCode)))
            .GroupBy(s =>
            {
                var doc = docMap[U(s.IF_InvOutFGNo)];
                return (InvCode: doc.InvCode, DLCode: doc.DLCode, PartCode: U(s.PartCode), AgentCode: U(s.AgentCode));
            });

        foreach (var g in grouped)
        {
            var mp = parts[g.Key.PartCode];
            var ma = agents[g.Key.AgentCode];
            rows.Add(new RptInvFInventoryOutFGSumRow
            {
                InvCode = g.Key.InvCode,
                DLCode = g.Key.DLCode,
                PartCode = mp.PartCode,
                PartName = mp.PartName,
                AgentCode = ma.AgentCode,
                AgentName = ma.AgentName,
                TotalQtyOut = g.Count(),
                CreateDTimeSvFrom = fromDate,
                CreateDTimeSvTo = toDate
            });
        }

        return rows.OrderBy(r => r.InvCode).ThenBy(r => r.PartCode).ThenBy(r => r.AgentCode).ToList();
    }

    // =========================================================================
    // MÀN 3: Báo cáo nhập kho (RptInvFInventoryInFGSum.cshtml)
    // Nguồn canonical: InvFInventoryInFGProvider.cs:774-775 (INNER JOIN MstPart, exact match)
    // =========================================================================
    public async Task<List<RptInvFInventoryInFGSumRow>> GetRptInvFInventoryInFGSumAsync(
        string? partCode, string? fromDate, string? toDate)
    {
        var fromCur = string.IsNullOrWhiteSpace(fromDate) ? "1900-01-01 00:00:00" : $"{fromDate.Trim()} 00:00:00";
        var toCur = string.IsNullOrWhiteSpace(toDate) ? "2100-01-01 23:59:59" : $"{toDate.Trim()} 23:59:59";
        var partUpper = U(partCode);

        var inDocs = await db.InvInFGs.AsNoTracking()
            .Where(i => i.IF_InvInFGStatus == InvConst.DocStatus.Approve
                     && string.Compare(i.CreateDTimeSv, fromCur) >= 0
                     && string.Compare(i.CreateDTimeSv, toCur) <= 0)
            .ToListAsync();
        if (inDocs.Count == 0) return [];

        var docMap = inDocs.ToDictionary(d => U(d.IF_InvInFGNo), d => d);
        var docNos = inDocs.Select(d => d.IF_InvInFGNo).ToList();

        var dtlQuery = db.InvInFGDtls.AsNoTracking()
            .Where(d => docNos.Contains(d.IF_InvInFGNo));
        if (!string.IsNullOrEmpty(partUpper))
            dtlQuery = dtlQuery.Where(d => d.PartCode.ToUpper() == partUpper);
        var dtls = await dtlQuery.ToListAsync();

        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());

        // INNER JOIN MstPart theo InvFInventoryInFGProvider.cs:774-775
        var rows = dtls
            .Where(d => docMap.ContainsKey(U(d.IF_InvInFGNo)) && parts.ContainsKey(U(d.PartCode)))
            .GroupBy(d =>
            {
                var doc = docMap[U(d.IF_InvInFGNo)];
                return (InvCode: doc.InvCode, DLCode: doc.DLCode, PartCode: U(d.PartCode));
            })
            .Select(g =>
            {
                var mp = parts[g.Key.PartCode];
                return new RptInvFInventoryInFGSumRow
                {
                    InvCode = g.Key.InvCode,
                    DLCode = g.Key.DLCode,
                    PartCode = mp.PartCode,
                    PartName = mp.PartName,
                    TotalQtyIn = g.Sum(x => x.Qty),
                    CreateDTimeSvFrom = fromDate,
                    CreateDTimeSvTo = toDate
                };
            })
            .OrderBy(r => r.InvCode).ThenBy(r => r.PartCode)
            .ToList();

        return rows;
    }

    // =========================================================================
    // MÀN 2: Báo cáo xuất - nhập - tồn theo tháng (RptInvInventoryBalanceMonth.cshtml)
    // Nguồn canonical: InvInventoryBalanceMonthProvider.cs:359-518
    // - TotalQtyInvBegin: CHỈ lấy QtyInvEnd của tháng (fmonth - 1) trong Inv_InventoryBalanceMonthDtl (không có -> 0.0)
    // - TotalQtyIn:  SUM(QtyPlanChTotal) từ Inv_InventoryTransaction với QtyPlanChTotal > 0 trong [dtimeFrom..dtimeTo]
    // - TotalQtyOut: ABS(SUM(QtyPlanChTotal)) từ Inv_InventoryTransaction với QtyPlanChTotal < 0 trong [dtimeFrom..dtimeTo]
    // - TotalQtyInvEnd = TotalQtyInvBegin + TotalQtyIn - TotalQtyOut (dòng 499)
    // - INNER JOIN Inv_InventoryBalance, Mst_Part, Mst_Inventory (dòng 500-513)
    // - Loại bỏ dòng cả 3 số liệu Begin/In/Out đều = 0 (dòng 515-517)
    // =========================================================================
    public async Task<List<RptInventoryBalanceMonthRow>> GetRptInvInventoryBalanceMonthAsync(string? fmonth, string? tmonth)
    {
        var fromMonthKey = NormalizeMonthKey(fmonth);
        var toMonthKey = NormalizeMonthKey(tmonth);
        if (string.IsNullOrEmpty(fromMonthKey))
            fromMonthKey = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-1).ToString("yyyy-MM-01");
        if (string.IsNullOrEmpty(toMonthKey))
            toMonthKey = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-01");

        var dtFrom = DateTime.ParseExact(fromMonthKey, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var dtTo = DateTime.ParseExact(toMonthKey, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var prevMonthKey = dtFrom.AddMonths(-1).ToString("yyyy-MM-01");
        var dtimeFrom = dtFrom.ToString("yyyy-MM-dd") + " 00:00:00";
        var dtimeTo = dtTo.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd") + " 23:59:59";

        // #tbl_Inv_InventoryBalanceMonthDtl_TotalBegin: CHỈ lấy QtyInvEnd của tháng (fmonth - 1)
        var prevRows = (await db.InvBalanceMonthDtls.AsNoTracking()
            .Where(m => m.InvBalMonth == prevMonthKey)
            .ToListAsync())
            .GroupBy(m => (Inv: U(m.InvCode), Part: U(m.PartCode)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtyInvEnd));

        // #tbl_Inv_InventoryTransaction_PSIN & #tbl_InvF_InventoryOutFGDtl_PSOUT: phát sinh từ Inv_InventoryTransaction
        var txs = await db.InvTransactions.AsNoTracking()
            .Where(t => string.Compare(t.CreateDTimeSv, dtimeFrom) >= 0
                     && string.Compare(t.CreateDTimeSv, dtimeTo) <= 0)
            .ToListAsync();

        var txInByKey = txs
            .Where(t => t.QtyPlanChTotal > 0)
            .GroupBy(t => (Inv: U(t.InvCode), Part: U(t.PartCode)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtyPlanChTotal));

        var txOutByKey = txs
            .Where(t => t.QtyPlanChTotal < 0)
            .GroupBy(t => (Inv: U(t.InvCode), Part: U(t.PartCode)))
            .ToDictionary(g => g.Key, g => Math.Abs(g.Sum(x => x.QtyPlanChTotal)));

        // INNER JOIN Inv_InventoryBalance, Mst_Part, Mst_Inventory theo canonical dòng 500-513
        var balances = await db.InvBalances.AsNoTracking().ToListAsync();
        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var invs = (await db.MstInventories.AsNoTracking().ToListAsync())
            .GroupBy(i => U(i.InvCode)).ToDictionary(g => g.Key, g => g.First());

        var rows = new List<RptInventoryBalanceMonthRow>();
        foreach (var bal in balances)
        {
            var invKey = U(bal.InvCode);
            var partKey = U(bal.PartCode);
            if (!parts.TryGetValue(partKey, out var mp)) continue;
            if (!invs.ContainsKey(invKey)) continue;

            var key = (Inv: invKey, Part: partKey);
            var beginQty = prevRows.TryGetValue(key, out var prevEnd) ? prevEnd : 0.0;
            var inQty = txInByKey.TryGetValue(key, out var ti) ? ti : 0.0;
            var outQty = txOutByKey.TryGetValue(key, out var to) ? to : 0.0;
            var endQty = beginQty + inQty - outQty;

            // Điều kiện lọc canonical (InvInventoryBalanceMonthProvider.cs:515-517)
            if (Math.Abs(beginQty) < 0.0001 && Math.Abs(inQty) < 0.0001 && Math.Abs(outQty) < 0.0001)
                continue;

            rows.Add(new RptInventoryBalanceMonthRow
            {
                InvCode = bal.InvCode,
                PartCode = mp.PartCode,
                PartName = mp.PartName,
                PartType = mp.PartType,
                PartTypeName = mp.PartTypeName,
                TotalQtyInvBegin = beginQty,
                TotalQtyIn = inQty,
                TotalQtyOut = outQty,
                TotalQtyInvEnd = endQty,
                StrInvBalMonthFrom = fromMonthKey,
                StrInvBalMonthTo = toMonthKey
            });
        }

        return rows.OrderBy(r => r.PartCode).ThenBy(r => r.InvCode).ToList();
    }

    private static string NormalizeMonthKey(string? ym)
    {
        var s = (ym ?? "").Trim();
        if (string.IsNullOrEmpty(s)) return "";
        if (s.Length == 7 && DateTime.TryParseExact(s + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d1))
            return d1.ToString("yyyy-MM-01");
        if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d2))
            return new DateTime(d2.Year, d2.Month, 1).ToString("yyyy-MM-01");
        return "";
    }

    // =========================================================================
    // MÀN 4: Ghép thông tin sản phẩm rời Sen vòi (SerialNoPartBoxCan.cshtml)
    // Thứ tự quét canonical: Mã sản phẩm -> Serial -> Box -> ... -> Thùng
    // =========================================================================
    public async Task<(List<string> RawLines, List<SerialNoPartBoxCanRow> Rows)> ParseAndValidatePartBoxCanAsync(string? rawText, string? userBox)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);

        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var rows = new List<SerialNoPartBoxCanRow>();
        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string curPart = "";
        bool curPartDup = false;
        string curSerial = "";
        var pendingForCan = new List<SerialNoPartBoxCanRow>();
        int idx = 0;

        foreach (var line in rawLines)
        {
            var isHttp = line.StartsWith("http", StringComparison.OrdinalIgnoreCase);
            var isBox = isHttp && (line.StartsWith(InvConst.PrefixBox, StringComparison.OrdinalIgnoreCase)
                                || line.StartsWith(InvConst.PrefixBoxNew, StringComparison.OrdinalIgnoreCase));
            var isSerial = isHttp && !isBox && line.StartsWith(InvConst.PrefixSerial, StringComparison.OrdinalIgnoreCase);
            var isCan = !isHttp && caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            var isPart = !isHttp && !isCan;

            if (isPart)
            {
                if (!string.IsNullOrEmpty(curSerial))
                {
                    rows.Add(MakeErrRow(idx++, curPart, curSerial, "", "", userBox, InvConst.ErrMapCode.QuetThieu, ErrName));
                    curSerial = "";
                }
                if (pendingForCan.Count > 0)
                {
                    foreach (var p in pendingForCan) MarkErr(p, InvConst.ErrMapCode.QuetThieu, ErrName);
                    pendingForCan.Clear();
                }
                curPart = line.ToUpperInvariant();
                // Kiểm tra trùng PartCode trong lô quét theo Controller.cs:7052-7073
                curPartDup = !seenParts.Add(curPart);
            }
            else if (isSerial)
            {
                if (string.IsNullOrEmpty(curPart))
                {
                    rows.Add(MakeErrRow(idx++, "", line, "", "", userBox, InvConst.ErrMapCode.QuetSaiThuTu, ErrName));
                    continue;
                }
                if (!string.IsNullOrEmpty(curSerial))
                {
                    rows.Add(MakeErrRow(idx++, curPart, curSerial, "", "", userBox, InvConst.ErrMapCode.QuetSaiThuTu, ErrName));
                }
                curSerial = line;
            }
            else if (isBox)
            {
                if (string.IsNullOrEmpty(curPart) || string.IsNullOrEmpty(curSerial))
                {
                    rows.Add(MakeErrRow(idx++, curPart, curSerial, line, "", userBox, InvConst.ErrMapCode.QuetSaiThuTu, ErrName));
                    curSerial = "";
                    continue;
                }
                var row = new SerialNoPartBoxCanRow
                {
                    Idx = idx++,
                    InvCode = InvConst.DefaultInvCode,
                    PartCode = curPart,
                    SerialNo_Actual = curSerial,
                    BoxNo = line,
                    CanNo = "",
                    UserBox = (userBox ?? "").Trim(),
                    InputStatus = "1",
                    Status = "1"
                };
                if (curPartDup || !seenSerials.Add(curSerial) || !seenBoxes.Add(line))
                    MarkErr(row, InvConst.ErrMapCode.TrungMa, ErrName);

                rows.Add(row);
                pendingForCan.Add(row);
                curSerial = "";
            }
            else if (isCan)
            {
                var canCode = line.ToUpperInvariant();
                if (!string.IsNullOrEmpty(curSerial))
                {
                    rows.Add(MakeErrRow(idx++, curPart, curSerial, "", canCode, userBox, InvConst.ErrMapCode.QuetSaiThuTu, ErrName));
                    curSerial = "";
                }
                if (pendingForCan.Count == 0)
                {
                    rows.Add(MakeErrRow(idx++, curPart, "", "", canCode, userBox, InvConst.ErrMapCode.QuetSaiThuTu, ErrName));
                    continue;
                }
                var dupCan = !seenCans.Add(canCode);
                foreach (var p in pendingForCan)
                {
                    p.CanNo = canCode;
                    if (dupCan && p.InputStatus == "1")
                        MarkErr(p, InvConst.ErrMapCode.TrungMa, ErrName);
                }
                pendingForCan.Clear();
            }
        }

        if (!string.IsNullOrEmpty(curSerial))
            rows.Add(MakeErrRow(idx++, curPart, curSerial, "", "", userBox, InvConst.ErrMapCode.QuetThieu, ErrName));
        foreach (var p in pendingForCan)
            MarkErr(p, InvConst.ErrMapCode.QuetThieu, ErrName);

        // Kiểm tra CSDL đúng thứ tự ưu tiên canonical (InvInvBalSerialMapSerialPartBoxCanProvider.cs:697-705):
        // 1. THUDACO -> 2. BOXDACO -> 3. SERIDACO -> 4. SERIKHONGCO -> 5. SPKHONGCO
        var validParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).Select(p => p.PartCode).ToListAsync())
            .Select(U).ToHashSet();
        var secretSet = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync())
            .Select(U).ToHashSet();
        var existSerials = (await db.InvBalanceSerials.AsNoTracking().Select(s => new { s.SerialNo_Actual, s.BoxNo, s.CanNo }).ToListAsync());
        var existSerialSet = existSerials.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existBoxSet = existSerials.Where(x => !string.IsNullOrWhiteSpace(x.BoxNo)).Select(x => U(x.BoxNo)).ToHashSet();
        var existCanSet = existSerials.Where(x => !string.IsNullOrWhiteSpace(x.CanNo)).Select(x => U(x.CanNo)).ToHashSet();

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            if (existCanSet.Contains(U(r.CanNo)))
                MarkErr(r, InvConst.ErrMapCode.ThuDaCo, ErrName);
            else if (existBoxSet.Contains(U(r.BoxNo)))
                MarkErr(r, InvConst.ErrMapCode.BoxDaCo, ErrName);
            else if (existSerialSet.Contains(U(r.SerialNo_Actual)))
                MarkErr(r, InvConst.ErrMapCode.SeriDaCo, ErrName);
            else if (!secretSet.Contains(U(r.SerialNo_Actual)))
                MarkErr(r, InvConst.ErrMapCode.SeriKhongCo, ErrName);
            else if (!validParts.Contains(U(r.PartCode)))
                MarkErr(r, InvConst.ErrMapCode.SpKhongCo, ErrName);
        }

        return (rawLines, rows);
    }

    private static SerialNoPartBoxCanRow MakeErrRow(int idx, string part, string serial, string box, string can, string? userBox, string code, Func<string, string> errName) =>
        new()
        {
            Idx = idx, InvCode = InvConst.DefaultInvCode, PartCode = part, SerialNo_Actual = serial,
            BoxNo = box, CanNo = can, UserBox = (userBox ?? "").Trim(),
            InputStatus = "0", Status = "0", ErrMapCode = code, ErrMapName = errName(code)
        };

    private static void MarkErr(SerialNoPartBoxCanRow row, string code, Func<string, string> errName)
    {
        row.InputStatus = "0";
        row.Status = "0";
        row.ErrMapCode = code;
        row.ErrMapName = errName(code);
    }

    public async Task<(bool Ok, string Message, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialNoPartBoxCanAsync(
        List<SerialNoPartBoxCanRow> rows, string userBox, string actor)
    {
        var uBox = (userBox ?? "").Trim();
        if (string.IsNullOrEmpty(uBox))
            return (false, "Người đóng hộp (UserBox) không được trống!", null, []);

        var validRows = rows.Where(r => !string.IsNullOrWhiteSpace(r.SerialNo_Actual)
                                     && !string.IsNullOrWhiteSpace(r.PartCode)
                                     && !string.IsNullOrWhiteSpace(r.BoxNo)
                                     && !string.IsNullOrWhiteSpace(r.CanNo)).ToList();
        if (validRows.Count == 0)
            return (false, "Chưa chọn dữ liệu hợp lệ (cần đủ PartCode, SerialNo_Actual, BoxNo, CanNo).", null, []);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = now.ToString("yyyy-MM-dd");
        var inDocNo = NextDocNo("IN");

        var parts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var secrets = (await db.InvSecrets.AsNoTracking().ToListAsync())
            .GroupBy(s => U(s.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        var existingRows = await db.InvBalanceSerials.AsNoTracking()
            .Select(x => new { x.SerialNo_Actual, x.BoxNo, x.CanNo }).ToListAsync();
        var existingSerials = existingRows.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existingBoxes = existingRows.Where(x => !string.IsNullOrWhiteSpace(x.BoxNo)).Select(x => U(x.BoxNo)).ToHashSet();
        var existingCans = existingRows.Where(x => !string.IsNullOrWhiteSpace(x.CanNo)).Select(x => U(x.CanNo)).ToHashSet();

        var saved = new List<InvInventoryBalanceSerial>();
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var batchBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var r in validRows)
        {
            var partKey = U(r.PartCode);
            var serialKey = U(r.SerialNo_Actual);
            var boxKey = U(r.BoxNo);
            var canKey = U(r.CanNo);
            // Đúng thứ tự kiểm tra DB canonical: THUDACO -> BOXDACO -> SERIDACO -> SERIKHONGCO -> SPKHONGCO
            if (existingCans.Contains(canKey))
                return (false, $"Mã thùng '{r.CanNo}' đã tồn tại trong kho ({InvConst.ErrMapCode.ThuDaCo}).", null, []);
            if (existingBoxes.Contains(boxKey) || !batchBoxes.Add(boxKey))
                return (false, $"Mã hộp '{r.BoxNo}' đã tồn tại trong kho ({InvConst.ErrMapCode.BoxDaCo}).", null, []);
            if (existingSerials.Contains(serialKey))
                return (false, $"Serial '{r.SerialNo_Actual}' đã tồn tại trong tồn kho ({InvConst.ErrMapCode.SeriDaCo}).", null, []);
            if (!secrets.TryGetValue(serialKey, out var sec))
                return (false, $"Serial '{r.SerialNo_Actual}' không có trong kho sinh số ({InvConst.ErrMapCode.SeriKhongCo}).", null, []);
            if (!parts.TryGetValue(partKey, out var mp))
                return (false, $"Mã sản phẩm '{r.PartCode}' không tồn tại trong Mst_Part ({InvConst.ErrMapCode.SpKhongCo}).", null, []);

            var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : r.InvCode.Trim().ToUpperInvariant();
            var entity = new InvInventoryBalanceSerial
            {
                InvCode = invCode,
                OriginalInvCode = invCode,
                DLCode = InvConst.DefaultDlCode,
                PartCode = mp.PartCode,
                PMType = string.IsNullOrWhiteSpace(mp.PMType) ? InvConst.DefaultPmType : mp.PMType,
                SerialNo = r.SerialNo_Actual.Trim(),
                SerialNo_Actual = r.SerialNo_Actual.Trim(),
                SecretNo = sec.SecretNo,
                BoxNo = r.BoxNo.Trim(),
                CanNo = r.CanNo.Trim().ToUpperInvariant(),
                // Quy tắc canonical (MapSerialNoPartBoxCan.cshtml:190): UserBox = UserCan = UserKCS
                UserBox = uBox,
                UserCan = uBox,
                UserKCS = uBox,
                PackageDate = today,
                ProductionDate = today,
                BlockStatus = "0",
                FlagNG = "0",
                FlagMap = "0",
                FlagUI = "1",
                FlagSales = "0",
                FlagBox = "1",
                FlagCan = "1",
                FormInType = InvConst.FormInType.Auto,
                IF_InvInFGNo = inDocNo,
                RefNo_Type = "INVF_INVENTORYINFG",
                RefNo_PK = inDocNo,
                CreateDTimeSv = nowStr,
                CreateBySv = who,
                InvDTime = nowStr,
                InvBy = who,
                BoxDTime = nowStr,
                BoxBy = who,
                CanDTime = nowStr,
                CanBy = who,
                LUDTime = nowStr,
                LUBy = who,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who,
                CreateDTime = now,
                UpdateDTime = now
            };
            db.InvBalanceSerials.Add(entity);
            existingSerials.Add(serialKey);
            saved.Add(entity);
        }

        // Tạo phiếu nhập kho thành phẩm tương ứng (FormInType = AUTO theo InvInventoryBalanceSerialManager.cs:6252)
        var firstInv = saved[0].InvCode;
        var firstPm = saved[0].PMType;
        db.InvInFGs.Add(new InvFInventoryInFG
        {
            IF_InvInFGNo = inDocNo,
            FormInType = InvConst.FormInType.Auto,
            InvInType = "FG",
            DLCode = InvConst.DefaultDlCode,
            InvCode = firstInv,
            PMType = firstPm,
            CreateDTimeSv = nowStr,
            CreateBySv = who,
            ApprDTime = nowStr,
            ApprBy = who,
            LUDTime = nowStr,
            LUBy = who,
            IF_InvInFGStatus = InvConst.DocStatus.Approve,
            Remark = $"Ghép Serial-SP-Hộp-Thùng ({saved.Count} tem)",
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        });

        foreach (var grp in saved.GroupBy(x => x.PartCode))
        {
            var cnt = grp.Count();
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = inDocNo,
                PartCode = grp.Key,
                Qty = cnt,
                ProductionDate = today,
                IF_InvInFGStatusDtl = InvConst.DocStatus.Approve,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            });
            await AdjustInventoryBalanceAsync(firstInv, grp.Key, cnt, who);
            RecordInventoryTx(firstInv, grp.Key, cnt, "InvInventoryBalanceSerial_CreateMultiMapSerialPartBoxCan", "INVF_INVENTORYINFG", inDocNo, $"Ghép Serial-SP-Hộp-Thùng ({cnt} tem)", who, nowStr);
        }
        foreach (var s in saved)
            RecordSerialMapHistory("SerialNoPartBoxCan", "MapSerialNoPartBoxCan.cshtml", inDocNo, s.InvCode, s.PartCode, s.SerialNo_Actual, s.BoxNo, s.CanNo, null, who, "Ghép Serial - SP - Hộp - Thùng");

        await db.SaveChangesAsync();
        return (true, $"Kết nối Serial No - MTT Sản phẩm - Mã hộp - Mã thùng thành công! (Phiếu {inDocNo}, {saved.Count} tem)", inDocNo, saved);
    }

    // =========================================================================
    // MÀN 5: Chỉnh sửa thông tin — Thay thế mã thùng / mã hộp (CanBoxReplace.cshtml)
    // =========================================================================
    public async Task<CanBoxReplaceCalcVm> ParseAndValidateCanBoxReplaceAsync(string? rawText, bool isSenVoi)
    {
        var vm = new CanBoxReplaceCalcVm
        {
            DTimeImport = DateTime.Now.ToString("yyyyMMdd.HHmmss.fff"),
            IsSenVoi = isSenVoi
        };

        var lines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim().ToUpperInvariant())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
        vm.ListDuLieuMayQuet = lines;
        if (lines.Count == 0) return vm;

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var boxPrefix = InvConst.PrefixBox.ToUpperInvariant();
        var boxPrefixNew = InvConst.PrefixBoxNew.ToUpperInvariant();

        var existingCanSet = (await db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.CanNo != null && s.CanNo != "")
            .Select(s => s.CanNo!).Distinct().ToListAsync()).Select(U).ToHashSet();
        var boxRows = await db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.BoxNo != null && s.BoxNo != "")
            .Select(s => new { BoxNo = s.BoxNo!, s.FlagSales }).ToListAsync();
        var existingBoxSet = boxRows.Select(x => U(x.BoxNo)).ToHashSet();
        var soldBoxSet = boxRows.Where(x => x.FlagSales == InvConst.Flag.Active).Select(x => U(x.BoxNo)).ToHashSet();

        bool isCanCur = true;
        bool isBoxCur = true;
        string lastCanCurr = "";
        string lastBoxCurr = "";
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int idxCan = 0, idxBox = 0;

        foreach (var line in lines)
        {
            var isBox = line.StartsWith(boxPrefix, StringComparison.OrdinalIgnoreCase)
                     || line.StartsWith(boxPrefixNew, StringComparison.OrdinalIgnoreCase);
            var isCan = !isBox && caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (isCan)
            {
                var dup = !seenCans.Add(line);
                if (isCanCur)
                {
                    var item = new CanReplaceItem { Idx = idxCan, CanNo = line, CanNo_Curr = line, InputStatus = "1", Status = "1" };
                    if (dup)
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.TrungMa; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (!existingCanSet.Contains(U(line)))
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.ThuKhongCo; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    vm.LstInvInventoryCanCurrents.Add(item);
                    lastCanCurr = line;
                    isCanCur = false;
                }
                else
                {
                    var item = new CanReplaceItem { Idx = idxCan++, CanNo = line, CanNo_Curr = lastCanCurr, InputStatus = "1", Status = "1" };
                    if (dup)
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.TrungMa; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (existingCanSet.Contains(U(line)))
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.ThuDaCo; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (vm.LstInvInventoryCanCurrents.LastOrDefault()?.InputStatus != "1")
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = vm.LstInvInventoryCanCurrents.Last().ErrMapCode;
                        item.ErrMapName = vm.LstInvInventoryCanCurrents.Last().ErrMapName;
                        vm.IsDataError = true;
                    }
                    vm.LstInvInventoryCanReplaces.Add(item);
                    isCanCur = true;
                }
            }
            else if (isBox && isSenVoi)
            {
                var dup = !seenBoxes.Add(line);
                // Nguồn canonical (Controller:5883-5950): chỉ cho phép quét Hộp khi !isCanCur (tức đã quét Thùng hiện tại, chưa quét Thùng thay thế)
                if (vm.LstInvInventoryCanCurrents.Count == 0 || isCanCur)
                {
                    var errItem = new BoxReplaceItem
                    {
                        Idx = idxBox++, BoxNo = line, BoxNo_Curr = isBoxCur ? line : lastBoxCurr,
                        InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                        ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    };
                    if (isBoxCur) { vm.LstInvInventoryBoxCurrents.Add(errItem); lastBoxCurr = line; isBoxCur = false; }
                    else { vm.LstInvInventoryBoxReplaces.Add(errItem); isBoxCur = true; }
                    vm.IsDataError = true;
                    continue;
                }

                if (isBoxCur)
                {
                    var item = new BoxReplaceItem { Idx = idxBox, BoxNo = line, BoxNo_Curr = line, InputStatus = "1", Status = "1" };
                    if (dup)
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.TrungMa; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (!existingBoxSet.Contains(U(line)))
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.BoxKhongCo; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    // Guard canonical (InvInventoryBoxCurrentProvider.cs:117-122,154,210): chặn hộp đã xuất bán (SERIDABAN)
                    else if (soldBoxSet.Contains(U(line)))
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.SeriDaBan; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    vm.LstInvInventoryBoxCurrents.Add(item);
                    lastBoxCurr = line;
                    isBoxCur = false;
                }
                else
                {
                    var item = new BoxReplaceItem { Idx = idxBox++, BoxNo = line, BoxNo_Curr = lastBoxCurr, InputStatus = "1", Status = "1" };
                    if (dup)
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.TrungMa; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (existingBoxSet.Contains(U(line)))
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = InvConst.ErrMapCode.BoxDaCo; item.ErrMapName = ErrName(item.ErrMapCode);
                        vm.IsDataError = true;
                    }
                    else if (vm.LstInvInventoryBoxCurrents.LastOrDefault()?.InputStatus != "1")
                    {
                        item.InputStatus = "0"; item.Status = "0";
                        item.ErrMapCode = vm.LstInvInventoryBoxCurrents.Last().ErrMapCode;
                        item.ErrMapName = vm.LstInvInventoryBoxCurrents.Last().ErrMapName;
                        vm.IsDataError = true;
                    }
                    vm.LstInvInventoryBoxReplaces.Add(item);
                    isBoxCur = true;
                }
            }
            else
            {
                vm.IsDataError = true;
                vm.LstInvInventoryCanCurrents.Add(new CanReplaceItem
                {
                    Idx = idxCan++, CanNo = line, CanNo_Curr = line,
                    InputStatus = "0", Status = "0",
                    ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                    ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                });
            }
        }

        return vm;
    }

    public async Task<(bool Ok, string Message, List<InvCanBoxReplaceLog> Logs)> SaveCanBoxReplaceAsync(CanBoxReplaceCalcVm vm, string actor)
    {
        // Guard all-or-nothing canonical (InvInventoryBalanceSerialManager.cs:6952-6965,7104-7117):
        // Bất kỳ dòng nào InputStatus="0" hoặc IsDataError=true => từ chối toàn bộ (InvalidInputStatus)
        var hasInvalid = vm.IsDataError
            || (vm.LstInvInventoryCanCurrents?.Any(x => x.InputStatus == "0") ?? false)
            || (vm.LstInvInventoryCanReplaces?.Any(x => x.InputStatus == "0") ?? false)
            || (vm.LstInvInventoryBoxCurrents?.Any(x => x.InputStatus == "0") ?? false)
            || (vm.LstInvInventoryBoxReplaces?.Any(x => x.InputStatus == "0") ?? false);
        if (hasInvalid)
            return (false, "Dữ liệu quét có dòng lỗi (InputStatus = 0) — không được phép lưu (InvalidInputStatus).", []);

        var canPairs = (vm.LstInvInventoryCanReplaces ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.CanNo_Curr) && !string.IsNullOrWhiteSpace(c.CanNo))
            .ToList();
        var boxPairs = (vm.LstInvInventoryBoxReplaces ?? [])
            .Where(b => !string.IsNullOrWhiteSpace(b.BoxNo_Curr) && !string.IsNullOrWhiteSpace(b.BoxNo))
            .ToList();

        if (canPairs.Count == 0 && boxPairs.Count == 0)
            return (false, "Chưa chọn dữ liệu thay thế hợp lệ!", []);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var dtimeImport = string.IsNullOrWhiteSpace(vm.DTimeImport) ? now.ToString("yyyyMMdd.HHmmss.fff") : vm.DTimeImport.Trim();
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var logs = new List<InvCanBoxReplaceLog>();

        foreach (var pair in canPairs)
        {
            var currUpper = U(pair.CanNo_Curr);
            var next = pair.CanNo.Trim().ToUpperInvariant();

            var targets = await db.InvBalanceSerials
                .Where(s => s.CanNo != null && s.CanNo.ToUpper() == currUpper && s.FlagCan == InvConst.Flag.Active)
                .ToListAsync();
            if (targets.Count == 0)
                return (false, $"Mã thùng hiện tại '{pair.CanNo_Curr}' không tồn tại hoặc chưa ghép thùng trong kho ({InvConst.ErrMapCode.ThuKhongCo}).", []);

            var dupTarget = await db.InvBalanceSerials
                .AnyAsync(s => s.CanNo != null && s.CanNo.ToUpper() == next);
            if (dupTarget)
                return (false, $"Mã thùng thay thế '{next}' đã tồn tại trong kho ({InvConst.ErrMapCode.ThuDaCo}).", []);

            foreach (var s in targets)
            {
                s.CanNo = next;
                s.CanDTime = nowStr;
                s.CanBy = who;
                s.LUDTime = nowStr;
                s.LUBy = who;
                s.LogLUDTime = nowStr;
                s.LogLUBy = who;
                s.UpdateBy = who;
                s.UpdateDTime = now;
            }

            var log = new InvCanBoxReplaceLog
            {
                DTimeImport = dtimeImport,
                ReplaceType = "CAN",
                CodeCurr = currUpper,
                CodeNew = next,
                AffectedSerialCount = targets.Count,
                InputStatus = "1",
                ReplacedBy = who,
                ReplacedAt = now
            };
            db.InvCanBoxReplaceLogs.Add(log);
            logs.Add(log);
            RecordSerialMapHistory("CanBoxReplace", "MapCanBoxReplace.cshtml", dtimeImport, targets.First().InvCode, targets.First().PartCode, targets.First().SerialNo_Actual, null, next, null, who, $"Thay thế thùng {currUpper} -> {next} ({targets.Count} tem)");
        }

        foreach (var pair in boxPairs)
        {
            var currUpper = U(pair.BoxNo_Curr);
            var next = pair.BoxNo.Trim();
            var nextUpper = U(next);

            var targets = await db.InvBalanceSerials
                .Where(s => s.BoxNo != null && s.BoxNo.ToUpper() == currUpper && s.FlagBox == InvConst.Flag.Active)
                .ToListAsync();
            if (targets.Count == 0)
                return (false, $"Mã hộp hiện tại '{pair.BoxNo_Curr}' không tồn tại hoặc chưa ghép hộp trong kho ({InvConst.ErrMapCode.BoxKhongCo}).", []);
            if (targets.Any(s => s.FlagSales == InvConst.Flag.Active))
                return (false, $"Mã hộp hiện tại '{pair.BoxNo_Curr}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan}).", []);

            var dupTarget = await db.InvBalanceSerials
                .AnyAsync(s => s.BoxNo != null && s.BoxNo.ToUpper() == nextUpper);
            if (dupTarget)
                return (false, $"Mã hộp thay thế '{next}' đã tồn tại trong kho ({InvConst.ErrMapCode.BoxDaCo}).", []);

            foreach (var s in targets)
            {
                s.BoxNo = next;
                s.BoxDTime = nowStr;
                s.BoxBy = who;
                s.LUDTime = nowStr;
                s.LUBy = who;
                s.LogLUDTime = nowStr;
                s.LogLUBy = who;
                s.UpdateBy = who;
                s.UpdateDTime = now;
            }

            var log = new InvCanBoxReplaceLog
            {
                DTimeImport = dtimeImport,
                ReplaceType = "BOX",
                CodeCurr = pair.BoxNo_Curr.Trim(),
                CodeNew = next,
                AffectedSerialCount = targets.Count,
                InputStatus = "1",
                ReplacedBy = who,
                ReplacedAt = now
            };
            db.InvCanBoxReplaceLogs.Add(log);
            logs.Add(log);
            RecordSerialMapHistory("CanBoxReplace", "MapCanBoxReplace.cshtml", dtimeImport, targets.First().InvCode, targets.First().PartCode, targets.First().SerialNo_Actual, next, targets.First().CanNo, null, who, $"Thay thế hộp {pair.BoxNo_Curr.Trim()} -> {next} ({targets.Count} tem)");
        }

        await db.SaveChangesAsync();
        var totalSerials = logs.Sum(x => x.AffectedSerialCount);
        return (true, $"Chỉnh sửa thông tin thành công! ({logs.Count} cặp thay thế, {totalSerials} tem cập nhật)", logs);
    }

    // =========================================================================
    // WAVE 2 — MÀN 1: Ghép Mã hộp - Mã thùng (BoxNoCanNo.cshtml / MapBoxNoCanNo)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:2387-3125
    //                  InvInvBalSerialMapBoxCanProvider.cs:279-551
    //                  InvInventoryBalanceSerialManager.cs:3439-3664
    // Thứ tự quét: Hộp (BOX) -> ... -> Thùng (THU|VGC)
    // =========================================================================
    public async Task<(List<string> RawLines, List<BoxNoCanNoRow> Rows)> ParseAndValidateBoxNoCanNoAsync(string? rawText)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim().ToUpperInvariant())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var boxPrefix = InvConst.PrefixBox.ToUpperInvariant();
        var boxPrefixNew = InvConst.PrefixBoxNew.ToUpperInvariant();

        var rows = new List<BoxNoCanNoRow>();
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingBoxes = new List<BoxNoCanNoRow>();
        bool lastWasCan = false;
        int idx = 0;

        foreach (var line in rawLines)
        {
            var isBox = line.StartsWith(boxPrefix, StringComparison.OrdinalIgnoreCase)
                     || line.StartsWith(boxPrefixNew, StringComparison.OrdinalIgnoreCase);
            var isCan = !isBox && caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (isBox)
            {
                var dupBox = !seenBoxes.Add(line);
                var row = new BoxNoCanNoRow
                {
                    Idx = idx++,
                    InvCode = InvConst.DefaultInvCode,
                    BoxNo = line,
                    CanNo = "",
                    InputStatus = dupBox ? "0" : "1",
                    Status = dupBox ? "0" : "1",
                    ErrMapCode = dupBox ? InvConst.ErrMapCode.TrungMa : "",
                    ErrMapName = dupBox ? ErrName(InvConst.ErrMapCode.TrungMa) : ""
                };
                rows.Add(row);
                pendingBoxes.Add(row);
                lastWasCan = false;
            }
            else if (isCan)
            {
                var dupCan = !seenCans.Add(line);
                if (pendingBoxes.Count == 0)
                {
                    // Chưa quét hộp hoặc quét 2 thùng liên tiếp -> QUETSAITHUTU
                    rows.Add(new BoxNoCanNoRow
                    {
                        Idx = idx++,
                        InvCode = InvConst.DefaultInvCode,
                        BoxNo = "",
                        CanNo = line,
                        InputStatus = "0",
                        Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                        ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    foreach (var p in pendingBoxes)
                    {
                        p.CanNo = line;
                        if (dupCan && p.InputStatus == "1")
                        {
                            p.InputStatus = "0";
                            p.Status = "0";
                            p.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                            p.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                        }
                    }
                    pendingBoxes.Clear();
                }
                lastWasCan = true;
            }
            else
            {
                // Không phải BOX cũng không bắt đầu bằng THU|VGC -> THULOI hoặc QUETSAITHUTU (Controller:2924-3034)
                var dupCan = !seenCans.Add(line);
                if (pendingBoxes.Count == 0)
                {
                    var code = lastWasCan ? InvConst.ErrMapCode.QuetSaiThuTu : InvConst.ErrMapCode.ThuLoi;
                    rows.Add(new BoxNoCanNoRow
                    {
                        Idx = idx++,
                        InvCode = InvConst.DefaultInvCode,
                        BoxNo = "",
                        CanNo = line,
                        InputStatus = "0",
                        Status = "0",
                        ErrMapCode = code,
                        ErrMapName = ErrName(code)
                    });
                }
                else
                {
                    var code = dupCan ? InvConst.ErrMapCode.TrungMa : InvConst.ErrMapCode.ThuLoi;
                    foreach (var p in pendingBoxes)
                    {
                        p.CanNo = line;
                        if (p.InputStatus == "1")
                        {
                            p.InputStatus = "0";
                            p.Status = "0";
                            p.ErrMapCode = code;
                            p.ErrMapName = ErrName(code);
                        }
                    }
                    pendingBoxes.Clear();
                }
                lastWasCan = true;
            }
        }

        // Hộp quét cuối cùng chưa có mã thùng -> QUETTHIEU
        foreach (var p in pendingBoxes)
        {
            p.InputStatus = "0";
            p.Status = "0";
            if (string.IsNullOrEmpty(p.ErrMapCode))
            {
                p.ErrMapCode = InvConst.ErrMapCode.QuetThieu;
                p.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
            }
        }

        // Kiểm tra DB theo đúng thứ tự ưu tiên InvInvBalSerialMapBoxCanProvider.cs:484-490
        // 1. THUDACO (CanNo đã tồn tại) -> 2. BOXKHONGCO (BoxNo không có) -> 3. SERIDABAN (FlagSales == 1)
        var allSerials = await db.InvBalanceSerials.AsNoTracking().ToListAsync();
        var existCanSet = allSerials.Where(s => !string.IsNullOrWhiteSpace(s.CanNo)).Select(s => U(s.CanNo)).ToHashSet();
        var byBox = allSerials
            .Where(s => !string.IsNullOrWhiteSpace(s.BoxNo))
            .GroupBy(s => U(s.BoxNo))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            byBox.TryGetValue(U(r.BoxNo), out var ser);
            if (existCanSet.Contains(U(r.CanNo)))
            {
                r.InputStatus = "0"; r.Status = "0";
                r.ErrMapCode = InvConst.ErrMapCode.ThuDaCo;
                r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (ser == null)
            {
                r.InputStatus = "0"; r.Status = "0";
                r.ErrMapCode = InvConst.ErrMapCode.BoxKhongCo;
                r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (ser.FlagSales == InvConst.Flag.Active)
            {
                r.InputStatus = "0"; r.Status = "0";
                r.ErrMapCode = InvConst.ErrMapCode.SeriDaBan;
                r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else
            {
                r.SerialNo_Actual = ser.SerialNo_Actual;
                r.PartCode = ser.PartCode;
                r.InvCode = ser.InvCode;
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Updated)> SaveBoxNoCanNoAsync(
        List<BoxNoCanNoRow> rows, string userCan, string userKcs, string actor)
    {
        var uCan = (userCan ?? "").Trim();
        var uKcs = (userKcs ?? "").Trim();
        if (string.IsNullOrEmpty(uCan))
            return (false, "Người đóng thùng (UserCan) không được trống!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserCan", []);
        if (string.IsNullOrEmpty(uKcs))
            return (false, "KCS (UserKCS) không được trống!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserKCS", []);

        var validRows = (rows ?? []).Where(r => !string.IsNullOrWhiteSpace(r.BoxNo) || !string.IsNullOrWhiteSpace(r.SerialNo_Actual)).ToList();
        if (validRows.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "EMPTY_SELECTION", []);

        // Guard Check_OneBoxExitOtherCan: 1 BoxNo không thể gán cho 2 CanNo khác nhau
        var boxToCan = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in validRows)
        {
            var can = (r.CanNo ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(can))
                return (false, "Mã thùng (CanNo) không được trống!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidCanNo", []);
            var box = (r.BoxNo ?? "").Trim();
            if (!string.IsNullOrEmpty(box))
            {
                if (boxToCan.TryGetValue(box, out var prevCan) && !string.Equals(prevCan, can, StringComparison.OrdinalIgnoreCase))
                    return (false, $"Mã hộp '{box}' không thể thuộc đồng thời 2 thùng '{prevCan}' và '{can}' (InvInventoryBalanceSerial_Check_OneBoxExitOtherCan).", "InvInventoryBalanceSerial_Check_OneBoxExitOtherCan", []);
                boxToCan[box] = can;
            }
        }

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        // Kiểm tra CanNo chưa tồn tại sẵn trong DB
        var targetCans = validRows.Select(r => U(r.CanNo)).Distinct().ToList();
        var existingCans = (await db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.CanNo != null && s.CanNo != "")
            .Select(s => s.CanNo!).Distinct().ToListAsync()).Select(U).ToHashSet();
        foreach (var c in targetCans)
        {
            if (existingCans.Contains(c))
                return (false, $"Mã thùng '{c}' đã tồn tại trong kho ({InvConst.ErrMapCode.ThuDaCo}).", InvConst.ErrMapCode.ThuDaCo, []);
        }

        var updated = new List<InvInventoryBalanceSerial>();
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var r in validRows)
        {
            InvInventoryBalanceSerial? entity = null;
            if (!string.IsNullOrWhiteSpace(r.SerialNo_Actual))
            {
                var serUpper = U(r.SerialNo_Actual);
                entity = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.SerialNo_Actual.ToUpper() == serUpper);
            }
            if (entity == null && !string.IsNullOrWhiteSpace(r.BoxNo))
            {
                var boxUpper = U(r.BoxNo);
                entity = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.BoxNo != null && x.BoxNo.ToUpper() == boxUpper);
            }

            if (entity == null)
                return (false, $"Mã hộp '{r.BoxNo}' / Serial '{r.SerialNo_Actual}' không tồn tại trong tồn kho ({InvConst.ErrMapCode.BoxKhongCo}).", InvConst.ErrMapCode.BoxKhongCo, []);
            if (!seenSerials.Add(entity.SerialNo_Actual))
                continue;
            if (entity.FlagSales == InvConst.Flag.Active)
                return (false, $"Serial '{entity.SerialNo_Actual}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan}).", InvConst.ErrMapCode.SeriDaBan, []);
            if (entity.FlagCan == InvConst.Flag.Active && !string.IsNullOrWhiteSpace(entity.CanNo))
                return (false, $"Hộp '{entity.BoxNo}' (Serial '{entity.SerialNo_Actual}') đã được ghép thùng '{entity.CanNo}' ({InvConst.ErrMapCode.SeriDaMap}).", InvConst.ErrMapCode.SeriDaMap, []);

            entity.CanNo = r.CanNo.Trim().ToUpperInvariant();
            entity.UserCan = uCan;
            entity.UserKCS = uKcs;
            entity.CanDTime = nowStr;
            entity.CanBy = who;
            entity.FlagCan = InvConst.Flag.Active;
            entity.LUDTime = nowStr;
            entity.LUBy = who;
            entity.LogLUDTime = nowStr;
            entity.LogLUBy = who;
            entity.UpdateBy = who;
            entity.UpdateDTime = now;
            updated.Add(entity);

            if (!string.IsNullOrWhiteSpace(entity.BoxNo))
            {
                var boxUpper = U(entity.BoxNo);
                var boxExist = await db.InvBoxes.AnyAsync(b => b.BoxNo.ToUpper() == boxUpper);
                if (!boxExist)
                {
                    db.InvBoxes.Add(new InvInventoryBox
                    {
                        BoxNo = entity.BoxNo,
                        SecretNo = entity.SecretNo,
                        Remark = $"Tự ghi nhận khi ghép thùng {entity.CanNo}",
                        LogLUDTime = nowStr,
                        LogLUBy = who,
                        CreateBy = who,
                        UpdateBy = who
                    });
                }
            }
        }

        foreach (var u in updated)
            RecordSerialMapHistory("BoxNoCanNo", "MapBoxNoCanNo.cshtml", u.CanNo, u.InvCode, u.PartCode, u.SerialNo_Actual, u.BoxNo, u.CanNo, null, who, "Ghép Mã hộp - Mã thùng");

        await db.SaveChangesAsync();
        return (true, $"Map Mã hộp - Mã thùng thành công! ({updated.Count} hộp/tem đã ghép thùng)", null, updated);
    }

    // =========================================================================
    // WAVE 2 — MÀN 2 & 3: Xuất hàng Sứ (CanNoAgentCode.cshtml) & Sen vòi (CanNoAgentCodeSV.cshtml)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:3806-4315 (Sứ) & 4843-5602 (Sen vòi)
    //                  InvInvBalSerialOutInvProvider.cs:1141-1625 (có ngoại lệ Inv_InventoryCanDlc)
    //                  InvInventoryBalanceSerialManager.cs:4014-4211
    // Thứ tự quét: Thùng (và Hộp nếu allowBox=true) -> ... -> Mã đại lý (AgentCode)
    // =========================================================================
    public async Task<(List<string> RawLines, List<OutInvRow> Rows)> ParseAndValidateOutInvAsync(string? rawText, bool allowBox)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim().ToUpperInvariant())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var boxPrefix = InvConst.PrefixBox.ToUpperInvariant();
        var boxPrefixNew = InvConst.PrefixBoxNew.ToUpperInvariant();

        var rows = new List<OutInvRow>();
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenAgents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingItems = new List<OutInvRow>();
        int idx = 0;

        foreach (var line in rawLines)
        {
            var isCan = caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            var isBox = !isCan && allowBox && (line.StartsWith(boxPrefix, StringComparison.OrdinalIgnoreCase)
                                            || line.StartsWith(boxPrefixNew, StringComparison.OrdinalIgnoreCase));

            if (isCan)
            {
                var dup = !seenCans.Add(line);
                var row = new OutInvRow
                {
                    Idx = idx++,
                    CanNo = line,
                    BoxNo = "",
                    AgentCode = "",
                    InvCode = InvConst.DefaultInvCode,
                    InputStatus = dup ? "0" : "1",
                    Status = dup ? "0" : "1",
                    ErrMapCode = dup ? InvConst.ErrMapCode.TrungMa : "",
                    ErrMapName = dup ? ErrName(InvConst.ErrMapCode.TrungMa) : ""
                };
                rows.Add(row);
                pendingItems.Add(row);
            }
            else if (isBox)
            {
                var dup = !seenBoxes.Add(line);
                var row = new OutInvRow
                {
                    Idx = idx++,
                    CanNo = "",
                    BoxNo = line,
                    AgentCode = "",
                    InvCode = InvConst.DefaultInvCode,
                    InputStatus = dup ? "0" : "1",
                    Status = dup ? "0" : "1",
                    ErrMapCode = dup ? InvConst.ErrMapCode.TrungMa : "",
                    ErrMapName = dup ? ErrName(InvConst.ErrMapCode.TrungMa) : ""
                };
                rows.Add(row);
                pendingItems.Add(row);
            }
            else
            {
                // Mã đại lý (AgentCode)
                var dupAgent = !seenAgents.Add(line);
                if (pendingItems.Count == 0)
                {
                    // Chưa quét thùng/hộp hoặc quét 2 đại lý liên tiếp -> QUETSAITHUTU
                    rows.Add(new OutInvRow
                    {
                        Idx = idx++,
                        CanNo = "",
                        BoxNo = "",
                        AgentCode = line,
                        InvCode = InvConst.DefaultInvCode,
                        InputStatus = "0",
                        Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                        ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    foreach (var p in pendingItems)
                    {
                        p.AgentCode = line;
                        if (dupAgent && p.InputStatus == "1")
                        {
                            p.InputStatus = "0";
                            p.Status = "0";
                            p.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                            p.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                        }
                    }
                    pendingItems.Clear();
                }
            }
        }

        // Thùng/hộp cuối lô chưa quét mã đại lý -> QUETTHIEU
        foreach (var p in pendingItems)
        {
            p.InputStatus = "0";
            p.Status = "0";
            if (string.IsNullOrEmpty(p.ErrMapCode))
            {
                p.ErrMapCode = InvConst.ErrMapCode.QuetThieu;
                p.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
            }
        }

        // Kiểm tra DB theo đúng thứ tự ưu tiên InvInvBalSerialOutInvProvider.cs:1436-1620
        var validAgents = (await db.MstAgents.AsNoTracking().ToListAsync())
            .GroupBy(a => U(a.AgentCode)).ToDictionary(g => g.Key, g => g.First());
        var canDlcSet = (await db.InvCanDlcs.AsNoTracking().Select(c => c.CanNo).ToListAsync())
            .Select(U).ToHashSet();
        var allSerials = await db.InvBalanceSerials.AsNoTracking().ToListAsync();

        var byCan = allSerials
            .Where(s => !string.IsNullOrWhiteSpace(s.CanNo))
            .GroupBy(s => U(s.CanNo))
            .ToDictionary(g => g.Key, g => g.ToList());
        var byBox = allSerials
            .Where(s => !string.IsNullOrWhiteSpace(s.BoxNo))
            .GroupBy(s => U(s.BoxNo))
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            var agentExists = validAgents.TryGetValue(U(r.AgentCode), out var ma);
            if (!string.IsNullOrWhiteSpace(r.BoxNo))
            {
                // Hộp lẻ Sen vòi: BOXKHONGCO -> SERIDABAN -> DLKHONGCO
                byBox.TryGetValue(U(r.BoxNo), out var listSer);
                if (listSer == null || listSer.Count == 0)
                {
                    MarkOutErr(r, InvConst.ErrMapCode.BoxKhongCo, ErrName);
                }
                else if (listSer.Any(s => s.FlagRecall == "1"))
                {
                    MarkOutErr(r, "SERIAL_RECALL_BLOCKED", _ => "Hộp/Serial đang trong diện THU HỒI, cấm xuất kho");
                }
                else if (listSer.Any(s => s.FlagNG == "1" || s.BlockStatus != "0"))
                {
                    MarkOutErr(r, "SERIAL_BLOCKED", _ => "Hộp/Serial đang bị khóa hoặc lỗi NG, cấm xuất kho");
                }
                else if (listSer.Any(s => s.FlagSales == InvConst.Flag.Active))
                {
                    MarkOutErr(r, InvConst.ErrMapCode.SeriDaBan, ErrName);
                }
                else if (!agentExists)
                {
                    MarkOutErr(r, InvConst.ErrMapCode.DlKhongCo, ErrName);
                }
                else
                {
                    r.AgentCode = ma!.AgentCode;
                    r.InvCode = listSer[0].InvCode;
                    r.LstInvInvBalSerialOutInvDtls = listSer.Select((s, i) => new OutInvSerialDtlRow
                    {
                        Idx = i,
                        InvCode = s.InvCode,
                        OriginalInvCode = s.OriginalInvCode ?? s.InvCode,
                        BoxNo = s.BoxNo ?? "",
                        CanNo = s.CanNo ?? "",
                        SerialNo_Actual = s.SerialNo_Actual,
                        AgentCode = ma.AgentCode
                    }).ToList();
                }
            }
            else if (!string.IsNullOrWhiteSpace(r.CanNo))
            {
                // Thùng: THUKHONGCO -> DLKHONGCO -> SERIDABAN (có ngoại lệ Inv_InventoryCanDlc)
                var canKey = U(r.CanNo);
                byCan.TryGetValue(canKey, out var listSer);
                var isCanDlc = canDlcSet.Contains(canKey);

                if (listSer == null || listSer.Count == 0)
                {
                    MarkOutErr(r, InvConst.ErrMapCode.ThuKhongCo, ErrName);
                }
                else if (!agentExists)
                {
                    MarkOutErr(r, InvConst.ErrMapCode.DlKhongCo, ErrName);
                }
                else if (listSer.Any(s => s.FlagRecall == "1"))
                {
                    MarkOutErr(r, "SERIAL_RECALL_BLOCKED", _ => "Thùng hàng đang có serial bị THU HỒI, cấm xuất kho");
                }
                else if (listSer.Any(s => s.FlagNG == "1" || s.BlockStatus != "0"))
                {
                    MarkOutErr(r, "SERIAL_BLOCKED", _ => "Thùng hàng đang bị khóa hoặc lỗi NG, cấm xuất kho");
                }
                else if (!isCanDlc && listSer.Any(s => s.FlagSales == InvConst.Flag.Active))
                {
                    MarkOutErr(r, InvConst.ErrMapCode.SeriDaBan, ErrName);
                }
                else
                {
                    List<InvInventoryBalanceSerial> eligible;
                    if (isCanDlc)
                    {
                        var latestOrigInv = listSer.OrderByDescending(s => s.CreateDTime).First().OriginalInvCode;
                        eligible = listSer.Where(s => s.FlagSales != InvConst.Flag.Active
                            || (!string.IsNullOrWhiteSpace(latestOrigInv) && string.Equals(s.OriginalInvCode, latestOrigInv, StringComparison.OrdinalIgnoreCase))).ToList();
                    }
                    else
                    {
                        eligible = listSer;
                    }

                    if (eligible.Count == 0)
                    {
                        MarkOutErr(r, InvConst.ErrMapCode.SeriDaBan, ErrName);
                        continue;
                    }

                    r.AgentCode = ma!.AgentCode;
                    r.InvCode = eligible[0].InvCode;
                    r.LstInvInvBalSerialOutInvDtls = eligible.Select((s, i) => new OutInvSerialDtlRow
                    {
                        Idx = i,
                        InvCode = s.InvCode,
                        OriginalInvCode = s.OriginalInvCode ?? s.InvCode,
                        BoxNo = s.BoxNo ?? "",
                        CanNo = s.CanNo ?? "",
                        SerialNo_Actual = s.SerialNo_Actual,
                        AgentCode = ma.AgentCode
                    }).ToList();
                }
            }
        }

        return (rawLines, rows);
    }

    private static void MarkOutErr(OutInvRow row, string code, Func<string, string> errName)
    {
        row.InputStatus = "0";
        row.Status = "0";
        row.ErrMapCode = code;
        row.ErrMapName = errName(code);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, string? OutDocNo, List<InvInventoryBalanceSerial> Updated)> SaveOutInvAsync(
        List<OutInvSerialDtlRow> details, string actor)
    {
        var items = (details ?? []).Where(d => !string.IsNullOrWhiteSpace(d.SerialNo_Actual)).ToList();
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "InvInventoryBalanceSerial_OutInv_InvalidInventoryBalanceSerial", null, []);

        var validAgents = (await db.MstAgents.AsNoTracking().ToListAsync())
            .GroupBy(a => U(a.AgentCode)).ToDictionary(g => g.Key, g => g.First());
        var canDlcSet = (await db.InvCanDlcs.AsNoTracking().Select(c => c.CanNo).ToListAsync())
            .Select(U).ToHashSet();

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var outDocNo = NextDocNo("OUT");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var updated = new List<InvInventoryBalanceSerial>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var d in items)
        {
            var serKey = d.SerialNo_Actual.Trim();
            var serUpper = U(serKey);
            if (!seen.Add(serKey)) continue;

            if (string.IsNullOrWhiteSpace(d.AgentCode) || !validAgents.TryGetValue(U(d.AgentCode), out var agent))
                return (false, $"Mã đại lý '{d.AgentCode}' không hợp lệ ({InvConst.ErrMapCode.DlKhongCo}).", "InvInventoryBalanceSerial_OutInv_InvalidAgentCode", null, []);

            var entity = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.SerialNo_Actual.ToUpper() == serUpper);
            if (entity == null)
                return (false, $"Serial '{serKey}' không có trong tồn kho ({InvConst.ErrMapCode.SeriKoCoKhoXT}).", InvConst.ErrMapCode.SeriKoCoKhoXT, null, []);
            if (entity.FlagRecall == "1")
                return (false, $"Serial '{serKey}' đang áp dụng lệnh THU HỒI ({entity.RecallReason ?? "kiểm tra chất lượng"}), cấm xuất kho!", "SERIAL_RECALL_BLOCKED", null, []);
            if (entity.FlagNG == "1")
                return (false, $"Serial '{serKey}' đang đánh dấu lỗi NG, cấm xuất kho!", "SERIAL_NG_BLOCKED", null, []);
            if (entity.BlockStatus != "0" || entity.FlagUI != InvConst.Flag.Active)
                return (false, $"Serial '{serKey}' đang bị khóa (BlockStatus={entity.BlockStatus}, FlagUI={entity.FlagUI}).", "SERIAL_BLOCKED", null, []);

            var isCanDlc = !string.IsNullOrWhiteSpace(entity.CanNo) && canDlcSet.Contains(U(entity.CanNo));
            if (!isCanDlc && entity.FlagSales == InvConst.Flag.Active)
                return (false, $"Serial '{serKey}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan}).", InvConst.ErrMapCode.SeriDaBan, null, []);

            entity.FormOutType = InvConst.FormOutType.KhongMaVach;
            entity.IF_InvOutFGNo = outDocNo;
            entity.AgentCode = agent.AgentCode;
            entity.FlagSales = InvConst.Flag.Active;
            entity.OutDTime = nowStr;
            entity.OutBy = who;
            entity.LUDTime = nowStr;
            entity.LUBy = who;
            entity.LogLUDTime = nowStr;
            entity.LogLUBy = who;
            entity.UpdateBy = who;
            entity.UpdateDTime = now;
            updated.Add(entity);
        }

        var first = updated[0];
        db.InvOutFGs.Add(new InvFInventoryOutFG
        {
            IF_InvOutFGNo = outDocNo,
            FormOutType = InvConst.FormOutType.MaVach,
            InvOutType = "FG",
            InvCode = first.InvCode,
            DLCode = string.IsNullOrWhiteSpace(first.DLCode) ? InvConst.DefaultDlCode : first.DLCode,
            PMType = string.IsNullOrWhiteSpace(first.PMType) ? InvConst.DefaultPmType : first.PMType,
            CreateDTimeSv = nowStr,
            CreateBySv = who,
            ApprDTime = nowStr,
            ApprBy = who,
            LUDTime = nowStr,
            LUBy = who,
            IF_InvOutFGStatus = InvConst.DocStatus.Approve,
            Remark = $"Xuất hàng đại lý {first.AgentCode} ({updated.Count} tem)",
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        });

        foreach (var grp in updated.GroupBy(x => (x.InvCode, x.PartCode)))
        {
            var cnt = grp.Count();
            db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
            {
                IF_InvOutFGNo = outDocNo,
                PartCode = grp.Key.PartCode,
                Qty = cnt,
                IF_InvOutFGStatusDtl = InvConst.DocStatus.Approve,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            });
            await AdjustInventoryBalanceAsync(grp.Key.InvCode, grp.Key.PartCode, -cnt, who);
            RecordInventoryTx(grp.Key.InvCode, grp.Key.PartCode, -cnt, "InvInventoryBalanceSerial_OutInv", "INVF_INVENTORYOUTFG", outDocNo, $"Xuất hàng đại lý {first.AgentCode} ({cnt} tem)", who, nowStr);
        }
        var isSvOut = updated.Any(u => !string.IsNullOrWhiteSpace(u.BoxNo) && u.FlagBox == InvConst.Flag.Active);
        foreach (var u in updated)
            RecordSerialMapHistory(isSvOut ? "CanNoAgentCodeSV" : "CanNoAgentCode", isSvOut ? "MapCanNoAgentCodeSV.cshtml" : "CanNoAgentCode.cshtml", outDocNo, u.InvCode, u.PartCode, u.SerialNo_Actual, u.BoxNo, u.CanNo, u.AgentCode, who, $"Xuất kho đại lý {u.AgentCode}");

        await db.SaveChangesAsync();
        return (true, $"Xuất hàng thành công! (Phiếu {outDocNo}, {updated.Count} tem)", null, outDocNo, updated);
    }

    // =========================================================================
    // WAVE 2 — MÀN 4: Xuất kho điều chuyển (CanNoAgentCodeDC.cshtml / MapCanNoAgentCodeDC)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:4320-4835
    //                  InvInvBalSerialOutInvProvider.cs:1627-2037 (InvInvBalSerialOutInvMove)
    //                  InvInventoryBalanceSerialManager.cs:1271-1335, 4213-4568
    // Thứ tự quét: Thùng (THU|VGC) -> ... -> Mã kho điều chuyển đến (phải là HUNGYEN)
    // =========================================================================
    public async Task<(List<string> RawLines, List<OutInvRow> Rows)> ParseAndValidateOutInvMoveAsync(string? rawText)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim().ToUpperInvariant())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);

        var rows = new List<OutInvRow>();
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenInvs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingCans = new List<OutInvRow>();
        int idx = 0;

        foreach (var line in rawLines)
        {
            var isCan = caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));
            if (isCan)
            {
                var dup = !seenCans.Add(line);
                var row = new OutInvRow
                {
                    Idx = idx++,
                    CanNo = line,
                    BoxNo = "",
                    InvCode = "",
                    AgentCode = "",
                    InputStatus = dup ? "0" : "1",
                    Status = dup ? "0" : "1",
                    ErrMapCode = dup ? InvConst.ErrMapCode.TrungMa : "",
                    ErrMapName = dup ? ErrName(InvConst.ErrMapCode.TrungMa) : ""
                };
                rows.Add(row);
                pendingCans.Add(row);
            }
            else
            {
                // Mã kho điều chuyển đến (InvCode)
                var dupInv = !seenInvs.Add(line);
                if (pendingCans.Count == 0)
                {
                    rows.Add(new OutInvRow
                    {
                        Idx = idx++,
                        CanNo = "",
                        InvCode = line,
                        AgentCode = line,
                        InputStatus = "0",
                        Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                        ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    foreach (var p in pendingCans)
                    {
                        p.InvCode = line;
                        if (dupInv && p.InputStatus == "1")
                        {
                            p.InputStatus = "0";
                            p.Status = "0";
                            p.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                            p.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                        }
                    }
                    pendingCans.Clear();
                }
            }
        }

        foreach (var p in pendingCans)
        {
            p.InputStatus = "0";
            p.Status = "0";
            if (string.IsNullOrEmpty(p.ErrMapCode))
            {
                p.ErrMapCode = InvConst.ErrMapCode.QuetThieu;
                p.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
            }
        }

        // Kiểm tra DB theo đúng InvInvBalSerialOutInvMove (Provider:1817 & 1923-1928):
        // 1. THUKHONGCO -> 2. KHODCKHONGHOPLE (mi_InvCode <> 'HUNGYEN' hoặc null) -> 3. SERIDABAN
        var validInvs = (await db.MstInventories.AsNoTracking().Select(i => i.InvCode).ToListAsync())
            .Select(U).ToHashSet();
        var allSerials = await db.InvBalanceSerials.AsNoTracking().ToListAsync();
        var byCan = allSerials
            .Where(s => !string.IsNullOrWhiteSpace(s.CanNo))
            .GroupBy(s => U(s.CanNo))
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            var canKey = U(r.CanNo);
            var destInv = U(r.InvCode);
            byCan.TryGetValue(canKey, out var listSer);

            if (listSer == null || listSer.Count == 0)
            {
                MarkOutErr(r, InvConst.ErrMapCode.ThuKhongCo, ErrName);
            }
            else if (!validInvs.Contains(destInv) || !string.Equals(destInv, InvConst.InvCodeDC, StringComparison.OrdinalIgnoreCase))
            {
                MarkOutErr(r, InvConst.ErrMapCode.InvalidKhoDC, ErrName);
            }
            else if (listSer.Any(s => s.FlagRecall == "1"))
            {
                MarkOutErr(r, "SERIAL_RECALL_BLOCKED", _ => "Thùng đang áp dụng lệnh THU HỒI, cấm điều chuyển");
            }
            else if (listSer.Any(s => s.FlagNG == "1" || s.BlockStatus != "0"))
            {
                MarkOutErr(r, "SERIAL_BLOCKED", _ => "Thùng đang bị khóa hoặc lỗi NG, cấm điều chuyển");
            }
            else if (listSer.Any(s => s.FlagSales == InvConst.Flag.Active))
            {
                MarkOutErr(r, InvConst.ErrMapCode.SeriDaBan, ErrName);
            }
            else
            {
                r.OriginalInvCode = listSer[0].InvCode;
                r.LstInvInvBalSerialOutInvDtls = listSer.Select((s, i) => new OutInvSerialDtlRow
                {
                    Idx = i,
                    InvCode = destInv,
                    OriginalInvCode = s.InvCode,
                    BoxNo = s.BoxNo ?? "",
                    CanNo = s.CanNo ?? "",
                    SerialNo_Actual = s.SerialNo_Actual,
                    AgentCode = ""
                }).ToList();
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, string? OutDocNo, string? InDocNo, List<InvInventoryBalanceSerial> Updated)> SaveOutInvMoveAsync(
        List<OutInvSerialDtlRow> details, string actor)
    {
        var items = (details ?? []).Where(d => !string.IsNullOrWhiteSpace(d.SerialNo_Actual)).ToList();
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "InvInventoryBalanceSerial_OutInvMove_InvalidInventoryBalanceSerial", null, null, []);

        var validInvs = (await db.MstInventories.AsNoTracking().Select(i => i.InvCode).ToListAsync())
            .Select(U).ToHashSet();

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = now.ToString("yyyy-MM-dd");
        var outDocNo = NextDocNo("OUTDC");
        var inDocNo = NextDocNo("INDC");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        var updated = new List<(InvInventoryBalanceSerial Entity, string SourceInv, string DestInv)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var d in items)
        {
            var serKey = d.SerialNo_Actual.Trim();
            var serUpper = U(serKey);
            if (!seen.Add(serKey)) continue;

            var destInv = U(d.InvCode);
            // Guard canonical (Manager:4457): kho điều chuyển đến bắt buộc là HUNGYEN
            if (string.IsNullOrEmpty(destInv) || !validInvs.Contains(destInv) || !string.Equals(destInv, InvConst.InvCodeDC, StringComparison.OrdinalIgnoreCase))
                return (false, $"Kho điều chuyển đến '{d.InvCode}' không hợp lệ — bắt buộc là {InvConst.InvCodeDC} ({InvConst.ErrMapCode.InvalidKhoDC}).", "InvInventoryBalanceSerial_InInvMove_InvalidInvCode", null, null, []);

            var entity = await db.InvBalanceSerials.FirstOrDefaultAsync(x => x.SerialNo_Actual.ToUpper() == serUpper);
            if (entity == null)
                return (false, $"Serial '{serKey}' không có trong tồn kho ({InvConst.ErrMapCode.SeriKoCoKhoXT}).", InvConst.ErrMapCode.SeriKoCoKhoXT, null, null, []);
            if (entity.FlagRecall == "1")
                return (false, $"Serial '{serKey}' đang áp dụng lệnh THU HỒI, cấm xuất điều chuyển!", "SERIAL_RECALL_BLOCKED", null, null, []);
            if (entity.FlagNG == "1")
                return (false, $"Serial '{serKey}' đang đánh dấu lỗi NG, cấm điều chuyển!", "SERIAL_NG_BLOCKED", null, null, []);
            if (entity.BlockStatus != "0" || entity.FlagUI != InvConst.Flag.Active)
                return (false, $"Serial '{serKey}' đang bị khóa.", "SERIAL_BLOCKED", null, null, []);
            if (entity.FlagSales == InvConst.Flag.Active)
                return (false, $"Serial '{serKey}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan}).", InvConst.ErrMapCode.SeriDaBan, null, null, []);

            // Guard canonical (Manager:4290): không cho xuất điều chuyển serial đang ở sẵn kho đích HUNGYEN
            if (string.Equals(U(entity.InvCode), InvConst.InvCodeDC, StringComparison.OrdinalIgnoreCase))
                return (false, $"Serial '{serKey}' đang ở sẵn kho {InvConst.InvCodeDC}, không được phép xuất điều chuyển (InvCodeOfSerialNotAllowExport).", "InvInventoryBalanceSerial_OutInvMove_InvalidSerialNo", null, null, []);

            var sourceInv = entity.InvCode;
            entity.OriginalInvCode = sourceInv;
            entity.InvCode = destInv;
            entity.FormOutType = InvConst.FormOutType.KhongMaVach;
            entity.IF_InvOutFGNo = outDocNo;
            entity.FormInType = InvConst.FormInType.Auto;
            entity.IF_InvInFGNo = inDocNo;
            entity.FlagSales = InvConst.Flag.No; // Điều chuyển nội bộ, chưa bán đại lý
            entity.OutDTime = nowStr;
            entity.OutBy = who;
            entity.InvDTime = nowStr;
            entity.InvBy = who;
            entity.LUDTime = nowStr;
            entity.LUBy = who;
            entity.LogLUDTime = nowStr;
            entity.LogLUBy = who;
            entity.UpdateBy = who;
            entity.UpdateDTime = now;

            updated.Add((entity, sourceInv, destInv));
        }

        // Phase 1: Phiếu xuất điều chuyển tại kho nguồn (OutInvMove)
        var firstSrc = updated[0].SourceInv;
        var firstDest = updated[0].DestInv;
        var firstEntity = updated[0].Entity;
        db.InvOutFGs.Add(new InvFInventoryOutFG
        {
            IF_InvOutFGNo = outDocNo,
            FormOutType = InvConst.FormOutType.MaVach,
            InvOutType = "MOVE",
            InvCode = firstSrc,
            DLCode = string.IsNullOrWhiteSpace(firstEntity.DLCode) ? InvConst.DefaultDlCode : firstEntity.DLCode,
            PMType = string.IsNullOrWhiteSpace(firstEntity.PMType) ? InvConst.DefaultPmType : firstEntity.PMType,
            CreateDTimeSv = nowStr,
            CreateBySv = who,
            ApprDTime = nowStr,
            ApprBy = who,
            LUDTime = nowStr,
            LUBy = who,
            IF_InvOutFGStatus = InvConst.DocStatus.Approve,
            Remark = $"Xuất kho điều chuyển {firstSrc} → {firstDest} ({updated.Count} tem)",
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        });

        // Phase 2: Phiếu nhập điều chuyển tại kho đích HUNGYEN (InInvMove)
        db.InvInFGs.Add(new InvFInventoryInFG
        {
            IF_InvInFGNo = inDocNo,
            FormInType = InvConst.FormInType.Auto,
            InvInType = "MOVE",
            DLCode = string.IsNullOrWhiteSpace(firstEntity.DLCode) ? InvConst.DefaultDlCode : firstEntity.DLCode,
            InvCode = firstDest,
            PMType = string.IsNullOrWhiteSpace(firstEntity.PMType) ? InvConst.DefaultPmType : firstEntity.PMType,
            CreateDTimeSv = nowStr,
            CreateBySv = who,
            ApprDTime = nowStr,
            ApprBy = who,
            LUDTime = nowStr,
            LUBy = who,
            IF_InvInFGStatus = InvConst.DocStatus.Approve,
            Remark = $"Nhập kho điều chuyển từ {firstSrc} → {firstDest} ({updated.Count} tem)",
            LogLUDTime = nowStr,
            LogLUBy = who,
            CreateBy = who,
            UpdateBy = who
        });

        foreach (var grp in updated.GroupBy(x => (x.SourceInv, x.DestInv, x.Entity.PartCode)))
        {
            var cnt = grp.Count();
            db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
            {
                IF_InvOutFGNo = outDocNo,
                PartCode = grp.Key.PartCode,
                Qty = cnt,
                IF_InvOutFGStatusDtl = InvConst.DocStatus.Approve,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            });
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = inDocNo,
                PartCode = grp.Key.PartCode,
                Qty = cnt,
                ProductionDate = today,
                IF_InvInFGStatusDtl = InvConst.DocStatus.Approve,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            });
            await AdjustInventoryBalanceAsync(grp.Key.SourceInv, grp.Key.PartCode, -cnt, who);
            await AdjustInventoryBalanceAsync(grp.Key.DestInv, grp.Key.PartCode, cnt, who);
            RecordInventoryTx(grp.Key.SourceInv, grp.Key.PartCode, -cnt, "InvInventoryBalanceSerial_OutInvMove", "INVF_INVENTORYOUTFG", outDocNo, $"Xuất kho điều chuyển {grp.Key.SourceInv} → {grp.Key.DestInv} ({cnt} tem)", who, nowStr);
            RecordInventoryTx(grp.Key.DestInv, grp.Key.PartCode, cnt, "InvInventoryBalanceSerial_InInvMove", "INVF_INVENTORYINFG", inDocNo, $"Nhập kho điều chuyển từ {grp.Key.SourceInv} → {grp.Key.DestInv} ({cnt} tem)", who, nowStr);
        }
        foreach (var u in updated)
            RecordSerialMapHistory("CanNoAgentCodeDC", "MapCanNoAgentCodeDC.cshtml", $"{outDocNo}->{inDocNo}", u.Entity.InvCode, u.Entity.PartCode, u.Entity.SerialNo_Actual, u.Entity.BoxNo, u.Entity.CanNo, null, who, $"Điều chuyển {u.SourceInv} -> {u.DestInv}");

        await db.SaveChangesAsync();
        return (true, $"Xuất kho điều chuyển thành công! (Xuất {outDocNo} → Nhập {inDocNo}, {updated.Count} tem về kho {firstDest})", null, outDocNo, inDocNo, updated.Select(x => x.Entity).ToList());
    }

    // =========================================================================
    // WAVE 3 — MÀN 2: Duyệt phiếu xuất kho không mã vạch (InvF_InventoryOutFG/Approve.cshtml)
    // Nguồn canonical: InvF_InventoryOutFGController.cs:338-399
    //                  InvFInventoryOutFGManager.cs:248-293, 1810-1955
    //                  InvFInventoryOutFGProvider.cs:1371-1502, 1963-1997, 2176-2241
    // =========================================================================
    public async Task<List<InvFInventoryOutFG>> ListInvOutFGsAsync(string? status = null)
    {
        var q = db.InvOutFGs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = U(status);
            q = q.Where(x => x.IF_InvOutFGStatus.ToUpper() == st);
        }
        return await q.AsNoTracking().OrderByDescending(x => x.Id).Take(100).ToListAsync();
    }

    public async Task<InvFInventoryOutFGVm?> GetInvOutFGForApproveAsync(string? ifInvOutFGNo)
    {
        if (string.IsNullOrWhiteSpace(ifInvOutFGNo)) return null;
        var docUpper = U(ifInvOutFGNo);
        var hdr = await db.InvOutFGs.AsNoTracking().FirstOrDefaultAsync(x => x.IF_InvOutFGNo.ToUpper() == docUpper);
        if (hdr == null) return null;

        var dtls = await (from d in db.InvOutFGDtls.AsNoTracking()
                          join p in db.MstParts.AsNoTracking() on d.PartCode.ToUpper() equals p.PartCode.ToUpper() into pj
                          from p in pj.DefaultIfEmpty()
                          where d.IF_InvOutFGNo.ToUpper() == docUpper
                          orderby d.Id
                          select new InvFInventoryOutFGDtlRowVm
                          {
                              PartCode = d.PartCode,
                              PartName = p != null ? p.PartName : d.PartCode,
                              Qty = d.Qty,
                              StatusDtl = d.IF_InvOutFGStatusDtl
                          }).ToListAsync();

        return new InvFInventoryOutFGVm { Header = hdr, Details = dtls };
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> ApproveInvOutFGAsync(string ifInvOutFGNo, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvOutFGNo))
            return (false, "Mã phiếu xuất kho không mã vạch trống!", "InvF_InventoryOutFG_Approve_EmptyNo", null);

        var docUpper = U(ifInvOutFGNo);
        var hdr = await db.InvOutFGs.FirstOrDefaultAsync(x => x.IF_InvOutFGNo.ToUpper() == docUpper);
        if (hdr == null)
            return (false, $"Mã phiếu xuất kho '{ifInvOutFGNo.Trim()}' không có trong hệ thống!", "InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound", null);

        if (!string.Equals(hdr.IF_InvOutFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu xuất '{hdr.IF_InvOutFGNo}' đang ở trạng thái '{hdr.IF_InvOutFGStatus}', chỉ duyệt được phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryOutFG_CheckDB_StatusNotMatched", null);

        var dtls = await db.InvOutFGDtls.Where(x => x.IF_InvOutFGNo.ToUpper() == docUpper).ToListAsync();
        if (dtls.Count == 0)
            return (false, $"Phiếu xuất '{hdr.IF_InvOutFGNo}' không có chi tiết sản phẩm.", "InvF_InventoryOutFG_Approve_NoDetail", null);

        // Kiểm tra tồn kho khả dụng chuẩn LIVE SQL (InvFInventoryOut_CheckQtyNoSerial):
        // - KHONGMAVACH: Qty <= (QtyPlanTotal - QtyTotalOK), trừ tồn kế hoạch (0, -Qty), RefType = 'INVF_INVENTORYOUTDTL'
        // - MAVACH: Qty <= QtyAvailOK, trừ cả 2 lớp (-Qty, -Qty), RefType = 'INVF_INVENTORYOUTDTL'
        var isNoSerial = string.Equals(hdr.FormOutType, InvConst.FormOutType.KhongMaVach, StringComparison.OrdinalIgnoreCase);
        var invUpper = U(hdr.InvCode);
        foreach (var d in dtls)
        {
            var partUpper = U(d.PartCode);
            var bal = await db.InvBalances.FirstOrDefaultAsync(x => x.InvCode.ToUpper() == invUpper && x.PartCode.ToUpper() == partUpper);
            if (isNoSerial)
            {
                var availNoSerial = (bal?.QtyPlanTotal ?? 0.0) - (bal?.QtyTotalOK ?? 0.0);
                if (d.Qty <= 0 || (decimal)d.Qty > (decimal)availNoSerial)
                    return (false, $"Sản phẩm '{d.PartCode}' tại kho '{hdr.InvCode}' không đủ tồn kho chưa gắn tem để xuất ({d.Qty} > {availNoSerial}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
            }
            else
            {
                var availOk = bal?.QtyAvailOK ?? 0.0;
                if (d.Qty <= 0 || (decimal)d.Qty > (decimal)availOk)
                    return (false, $"Sản phẩm '{d.PartCode}' tại kho '{hdr.InvCode}' không đủ tồn kho có tem để xuất ({d.Qty} > {availOk}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
            }
        }

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        hdr.IF_InvOutFGStatus = InvConst.DocStatus.Approve;
        hdr.ApprDTime = nowStr;
        hdr.ApprBy = who;
        hdr.LUDTime = nowStr;
        hdr.LUBy = who;
        hdr.LogLUDTime = nowStr;
        hdr.LogLUBy = who;
        hdr.UpdateBy = who;
        hdr.UpdateDTime = now;

        foreach (var d in dtls)
        {
            d.IF_InvOutFGStatusDtl = InvConst.DocStatus.Approve;
            d.LogLUDTime = nowStr;
            d.LogLUBy = who;
            d.UpdateBy = who;
            d.UpdateDTime = now;

            var deltaOk = isNoSerial ? 0.0 : -d.Qty;
            var deltaPlan = -d.Qty;
            await AdjustInventoryBalanceAsync(hdr.InvCode, d.PartCode, deltaOk, deltaPlan, who);
            RecordInventoryTx(hdr.InvCode, d.PartCode, deltaOk, deltaPlan, "InvFInventoryOutFG_Approve", "INVF_INVENTORYOUTDTL", hdr.IF_InvOutFGNo, hdr.Remark ?? $"Duyệt phiếu xuất {hdr.IF_InvOutFGNo}", who, nowStr);
        }

        var instSerials = await db.InvOutFGInstSerials.Where(x => x.IF_InvOutFGNo.ToUpper() == docUpper).ToListAsync();
        if (instSerials.Count > 0)
        {
            var serSet = instSerials.Select(x => U(x.SerialNo_Actual)).ToHashSet();
            var balSerials = await db.InvBalanceSerials.Where(x => serSet.Contains(x.SerialNo_Actual.ToUpper())).ToListAsync();
            foreach (var iser in instSerials)
            {
                iser.IF_InvOutFGISStatus = InvConst.DocStatus.Approve;
                iser.LogLUDTime = nowStr; iser.LogLUBy = who; iser.UpdateBy = who; iser.UpdateDTime = now;
            }
            foreach (var bs in balSerials)
            {
                bs.FlagSales = InvConst.Flag.Active;
                bs.FormOutType = hdr.FormOutType;
                bs.IF_InvOutFGNo = hdr.IF_InvOutFGNo;
                bs.OutDTime = nowStr; bs.OutBy = who;
                bs.LUDTime = nowStr; bs.LUBy = who;
                bs.LogLUDTime = nowStr; bs.LogLUBy = who;
                bs.UpdateBy = who; bs.UpdateDTime = now;
            }
        }

        await db.SaveChangesAsync();
        return (true, $"Duyệt phiếu xuất kho '{hdr.IF_InvOutFGNo}' thành công!", null, hdr);
    }

    // =========================================================================
    // WAVE 3 — MÀN 3 & 4: Tạo & Cập nhật phiếu nhập kho thành phẩm (InvF_InventoryInFG/Create.cshtml & Update.cshtml)
    // Nguồn canonical: InvF_InventoryInFGController.cs:98-202
    //                  InvFInventoryInFGManager.cs:271-316, 692-984, 1885-1997
    // Lưu ý chống wipe cột: Update MVC & Partial PUT giữ nguyên các trường không truyền lên.
    // =========================================================================
    public async Task<string> GenerateNextInvInFGNoAsync()
    {
        var count = await db.InvInFGs.CountAsync();
        return $"IN{DateTime.Now:yyyyMMdd}{count + 1:000}";
    }

    public async Task<List<InvFInventoryInFG>> ListInvInFGsAsync(string? status = null)
    {
        var q = db.InvInFGs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = U(status);
            q = q.Where(x => x.IF_InvInFGStatus.ToUpper() == st);
        }
        return await q.AsNoTracking().OrderByDescending(x => x.Id).Take(100).ToListAsync();
    }

    public async Task<InvFInventoryInFGVm?> GetInvInFGAsync(string? ifInvInFGNo)
    {
        if (string.IsNullOrWhiteSpace(ifInvInFGNo)) return null;
        var docUpper = U(ifInvInFGNo);
        var hdr = await db.InvInFGs.AsNoTracking().FirstOrDefaultAsync(x => x.IF_InvInFGNo.ToUpper() == docUpper);
        if (hdr == null) return null;

        var dtls = await (from d in db.InvInFGDtls.AsNoTracking()
                          join p in db.MstParts.AsNoTracking() on d.PartCode.ToUpper() equals p.PartCode.ToUpper() into pj
                          from p in pj.DefaultIfEmpty()
                          where d.IF_InvInFGNo.ToUpper() == docUpper
                          orderby d.Id
                          select new InvFInventoryInFGDtlRowVm
                          {
                              PartCode = d.PartCode,
                              PartName = p != null ? p.PartName : d.PartCode,
                              Qty = d.Qty,
                              ProductionDate = d.ProductionDate ?? ""
                          }).ToListAsync();

        return new InvFInventoryInFGVm { Header = hdr, Details = dtls };
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> SaveInvInFGAsync(
        string? ifInvInFGNo, string? invCode, string? pmType, string? formInType, string? remark,
        List<InvFInventoryInFGDtlRowVm> details, bool isUpdate, string actor)
    {
        var docNo = string.IsNullOrWhiteSpace(ifInvInFGNo) ? await GenerateNextInvInFGNoAsync() : ifInvInFGNo.Trim().ToUpperInvariant();
        var cleanDtls = (details ?? []).Where(d => !string.IsNullOrWhiteSpace(d.PartCode)).ToList();
        if (cleanDtls.Count == 0)
            return (false, "Chưa chọn sản phẩm cho phiếu nhập!", "InvF_InventoryInFG_Save_InvalidInputInvFInventoryInFGDtlTbl", null);

        var activeParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());

        var existing = await db.InvInFGs.FirstOrDefaultAsync(x => x.IF_InvInFGNo.ToUpper() == docNo);
        if (isUpdate && existing == null)
            return (false, $"Không tìm thấy phiếu nhập '{docNo}'.", "InvF_InventoryInFG_CheckDB_InvInFGNoNotFound", null);
        if (!isUpdate && existing != null)
            return (false, $"Số phiếu nhập '{docNo}' đã tồn tại.", "InvF_InventoryInFG_CheckDB_InvInFGNoExist", null);

        if (existing != null && !string.Equals(existing.IF_InvInFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu nhập '{docNo}' đang ở trạng thái '{existing.IF_InvInFGStatus}', chỉ cho phép sửa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryInFG_Save_InvalidStatus", null);

        // Kiểm tra trùng mã SP, tồn tại trong Mst_Part, Qty > 0, và đồng nhất PMType
        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolvedParts = new List<(MstPart Part, double Qty, string ProdDate)>();
        var targetPm = !string.IsNullOrWhiteSpace(pmType) ? U(pmType) : (existing != null && !string.IsNullOrWhiteSpace(existing.PMType) ? U(existing.PMType) : "");
        var today = DateTime.Now.ToString("yyyy-MM-dd");

        foreach (var d in cleanDtls)
        {
            var pk = U(d.PartCode);
            if (!seenParts.Add(pk))
                return (false, $"Trùng mã sản phẩm '{d.PartCode}' trong phiếu nhập ({InvConst.ErrMapCode.TrungMa}).", InvConst.ErrMapCode.TrungMa, null);
            if (!activeParts.TryGetValue(pk, out var mp))
                return (false, $"Mã sản phẩm '{d.PartCode}' không tồn tại hoặc ngừng hoạt động ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null);
            if (d.Qty <= 0)
                return (false, $"Số lượng sản phẩm '{d.PartCode}' phải lớn hơn 0.", "InvF_InventoryInFG_Save_InvalidQty", null);

            if (string.IsNullOrEmpty(targetPm)) targetPm = U(mp.PMType);
            if (!string.Equals(U(mp.PMType), targetPm, StringComparison.OrdinalIgnoreCase))
                return (false, $"Sản phẩm '{mp.PartCode}' có nhóm vật liệu '{mp.PMType}' không khớp với phiếu '{targetPm}'.", "InvF_InventoryInFG_Save_InventoryInFGInputTbl_InvalidPMType", null);

            resolvedParts.Add((mp, d.Qty, string.IsNullOrWhiteSpace(d.ProductionDate) ? today : d.ProductionDate.Trim()));
        }

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var resolvedInv = !string.IsNullOrWhiteSpace(invCode) ? U(invCode) : (existing != null && !string.IsNullOrWhiteSpace(existing.InvCode) ? existing.InvCode : InvConst.DefaultInvCode);

        if (existing == null)
        {
            existing = new InvFInventoryInFG
            {
                IF_InvInFGNo = docNo,
                FormInType = string.IsNullOrWhiteSpace(formInType) ? InvConst.FormInType.Manual : U(formInType),
                InvInType = "FG",
                DLCode = InvConst.DefaultDlCode,
                InvCode = resolvedInv,
                PMType = targetPm,
                CreateDTimeSv = nowStr,
                CreateBySv = who,
                LUDTime = nowStr,
                LUBy = who,
                IF_InvInFGStatus = InvConst.DocStatus.Pending,
                Remark = remark?.Trim(),
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who,
                CreateDTime = now,
                UpdateDTime = now
            };
            db.InvInFGs.Add(existing);
        }
        else
        {
            // Không wipe các cột CreateDTimeSv, CreateBySv, CreateDTime, CreateBy, DLCode, FormInType, InvInType khi Update MVC
            existing.InvCode = resolvedInv;
            existing.PMType = targetPm;
            if (remark != null) existing.Remark = remark.Trim();
            existing.LUDTime = nowStr;
            existing.LUBy = who;
            existing.LogLUDTime = nowStr;
            existing.LogLUBy = who;
            existing.UpdateBy = who;
            existing.UpdateDTime = now;

            var oldDtls = await db.InvInFGDtls.Where(x => x.IF_InvInFGNo.ToUpper() == docNo).ToListAsync();
            var oldByPart = oldDtls.GroupBy(x => U(x.PartCode)).ToDictionary(g => g.Key, g => g.First());
            db.InvInFGDtls.RemoveRange(oldDtls);

            foreach (var (mp, qty, pDate) in resolvedParts)
            {
                oldByPart.TryGetValue(U(mp.PartCode), out var prev);
                db.InvInFGDtls.Add(new InvFInventoryInFGDtl
                {
                    IF_InvInFGNo = docNo,
                    PartCode = mp.PartCode,
                    Qty = qty,
                    ProductionDate = pDate,
                    IF_InvInFGStatusDtl = InvConst.DocStatus.Pending,
                    LogLUDTime = nowStr,
                    LogLUBy = who,
                    CreateBy = prev?.CreateBy ?? who,
                    UpdateBy = who,
                    CreateDTime = prev?.CreateDTime ?? now,
                    UpdateDTime = now
                });
            }
            await db.SaveChangesAsync();
            return (true, $"Sửa phiếu nhập kho thành phẩm '{docNo}' thành công!", null, existing);
        }

        foreach (var (mp, qty, pDate) in resolvedParts)
        {
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = docNo,
                PartCode = mp.PartCode,
                Qty = qty,
                ProductionDate = pDate,
                IF_InvInFGStatusDtl = InvConst.DocStatus.Pending,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who,
                CreateDTime = now,
                UpdateDTime = now
            });
        }

        await db.SaveChangesAsync();
        return (true, $"Tạo phiếu nhập kho thành phẩm '{docNo}' thành công!", null, existing);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> PartialUpdateInvInFGAsync(
        string ifInvInFGNo, string? remark, string? invCode, List<PartialInvInFGDtlReq>? details, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvInFGNo))
            return (false, "Thiếu số phiếu nhập.", "InvF_InventoryInFG_CheckDB_InvInFGNoNotFound", null);

        var docNo = U(ifInvInFGNo);
        var existing = await db.InvInFGs.FirstOrDefaultAsync(x => x.IF_InvInFGNo.ToUpper() == docNo);
        if (existing == null)
            return (false, $"Không tìm thấy phiếu nhập '{ifInvInFGNo}'.", "InvF_InventoryInFG_CheckDB_InvInFGNoNotFound", null);
        if (!string.Equals(existing.IF_InvInFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu nhập '{existing.IF_InvInFGNo}' đang ở trạng thái '{existing.IF_InvInFGStatus}', chỉ cho phép sửa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryInFG_Save_InvalidStatus", null);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "api" : actor.Trim();

        if (remark != null) existing.Remark = remark.Trim();
        if (!string.IsNullOrWhiteSpace(invCode)) existing.InvCode = U(invCode);
        existing.LUDTime = nowStr;
        existing.LUBy = who;
        existing.LogLUDTime = nowStr;
        existing.LogLUBy = who;
        existing.UpdateBy = who;
        existing.UpdateDTime = now;

        if (details != null)
        {
            if (details.Count == 0)
                return (false, "Danh sách chi tiết không được rỗng khi truyền Details.", "InvF_InventoryInFG_Save_InvalidInputInvFInventoryInFGDtlTbl", null);

            var activeParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
                .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
            var existingDtls = await db.InvInFGDtls.Where(x => x.IF_InvInFGNo.ToUpper() == docNo).ToListAsync();
            var existingMap = existingDtls.GroupBy(x => U(x.PartCode)).ToDictionary(g => g.Key, g => g.First());

            var seenPayloadParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in details)
            {
                if (string.IsNullOrWhiteSpace(d.PartCode))
                    return (false, "Thiếu PartCode trong dòng chi tiết.", InvConst.ErrMapCode.SpKhongCo, null);
                var pk = U(d.PartCode);
                if (!seenPayloadParts.Add(pk))
                    return (false, $"Trùng mã sản phẩm '{d.PartCode}' trong cùng yêu cầu cập nhật ({InvConst.ErrMapCode.TrungMa}).", InvConst.ErrMapCode.TrungMa, null);
                if (!activeParts.TryGetValue(pk, out var mp))
                    return (false, $"Mã sản phẩm '{d.PartCode}' không tồn tại ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null);
                if (!string.IsNullOrWhiteSpace(existing.PMType) && !string.Equals(U(mp.PMType), U(existing.PMType), StringComparison.OrdinalIgnoreCase))
                    return (false, $"Sản phẩm '{mp.PartCode}' có PMType '{mp.PMType}' không khớp '{existing.PMType}'.", "InvF_InventoryInFG_Save_InventoryInFGInputTbl_InvalidPMType", null);

                if (existingMap.TryGetValue(pk, out var row))
                {
                    // Partial PUT dùng decimal?: null thì giữ nguyên Qty cũ; không wipe ProductionDate nếu null
                    if (d.Qty.HasValue)
                    {
                        if (d.Qty.Value <= 0) return (false, $"Qty của '{mp.PartCode}' phải > 0.", "InvF_InventoryInFG_Save_InvalidQty", null);
                        row.Qty = (double)d.Qty.Value;
                    }
                    if (d.ProductionDate != null) row.ProductionDate = d.ProductionDate.Trim();
                    row.LogLUDTime = nowStr; row.LogLUBy = who; row.UpdateBy = who; row.UpdateDTime = now;
                }
                else
                {
                    if (!d.Qty.HasValue || d.Qty.Value <= 0)
                        return (false, $"Dòng mới '{mp.PartCode}' cần Qty > 0.", "InvF_InventoryInFG_Save_InvalidQty", null);
                    db.InvInFGDtls.Add(new InvFInventoryInFGDtl
                    {
                        IF_InvInFGNo = existing.IF_InvInFGNo,
                        PartCode = mp.PartCode,
                        Qty = (double)d.Qty.Value,
                        ProductionDate = string.IsNullOrWhiteSpace(d.ProductionDate) ? now.ToString("yyyy-MM-dd") : d.ProductionDate.Trim(),
                        IF_InvInFGStatusDtl = InvConst.DocStatus.Pending,
                        LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
                    });
                }
            }
        }

        await db.SaveChangesAsync();
        return (true, $"Cập nhật phiếu nhập kho '{existing.IF_InvInFGNo}' thành công!", null, existing);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryInFG? Doc)> ApproveInvInFGAsync(string ifInvInFGNo, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvInFGNo))
            return (false, "Mã phiếu nhập kho trống!", "InvF_InventoryInFG_Approve_EmptyNo", null);

        var docUpper = U(ifInvInFGNo);
        var hdr = await db.InvInFGs.FirstOrDefaultAsync(x => x.IF_InvInFGNo.ToUpper() == docUpper);
        if (hdr == null)
            return (false, $"Không tìm thấy phiếu nhập '{ifInvInFGNo}'.", "InvF_InventoryInFG_CheckDB_InvInFGNoNotFound", null);
        if (!string.Equals(hdr.IF_InvInFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu nhập '{hdr.IF_InvInFGNo}' đang ở trạng thái '{hdr.IF_InvInFGStatus}', chỉ duyệt được phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryInFG_CheckDB_StatusNotMatched", null);

        var dtls = await db.InvInFGDtls.Where(x => x.IF_InvInFGNo.ToUpper() == docUpper).ToListAsync();
        if (dtls.Count == 0)
            return (false, $"Phiếu nhập '{hdr.IF_InvInFGNo}' không có chi tiết.", "InvF_InventoryInFG_Save_InvalidInputInvFInventoryInFGDtlTbl", null);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        hdr.IF_InvInFGStatus = InvConst.DocStatus.Approve;
        hdr.ApprDTime = nowStr; hdr.ApprBy = who;
        hdr.LUDTime = nowStr; hdr.LUBy = who;
        hdr.LogLUDTime = nowStr; hdr.LogLUBy = who;
        hdr.UpdateBy = who; hdr.UpdateDTime = now;

        var isAutoIn = string.Equals(hdr.FormInType, InvConst.FormInType.Auto, StringComparison.OrdinalIgnoreCase);
        foreach (var d in dtls)
        {
            d.IF_InvInFGStatusDtl = InvConst.DocStatus.Approve;
            d.LogLUDTime = nowStr; d.LogLUBy = who; d.UpdateBy = who; d.UpdateDTime = now;
            var deltaOk = isAutoIn ? d.Qty : 0.0;
            var deltaPlan = d.Qty;
            await AdjustInventoryBalanceAsync(hdr.InvCode, d.PartCode, deltaOk, deltaPlan, who);
            RecordInventoryTx(hdr.InvCode, d.PartCode, deltaOk, deltaPlan, "InvFInventoryInFG_Approve", "INVF_INVENTORYINFGDTL", hdr.IF_InvInFGNo, hdr.Remark ?? $"Duyệt phiếu nhập {hdr.IF_InvInFGNo}", who, nowStr);
        }

        await db.SaveChangesAsync();
        return (true, $"Duyệt phiếu nhập kho '{hdr.IF_InvInFGNo}' thành công!", null, hdr);
    }

    // =========================================================================
    // WAVE 3 — MÀN 5: Ghép Serial - Hộp - Sản phẩm (SerialNoBoxPartCode.cshtml)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:1053-1835
    //                  InvInventoryBalanceSerialManager.cs:1063-1100, 2637-2890
    //                  InvInvBalSerialMapSerialBoxPartProvider.cs:316-639
    // Thứ tự quét: PartCode -> SerialNo -> BoxNo
    // Thứ tự ưu tiên DB: BOXDACO -> SERIDACO -> SERIKHONGCO -> SPKHONGCO
    // =========================================================================
    public async Task<(List<string> RawLines, List<SerialNoBoxPartRow> Rows)> ParseAndValidateSerialBoxPartAsync(string? rawText, string? userBox)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var rows = new List<SerialNoBoxPartRow>();
        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string curPart = "";
        bool curPartDup = false;
        bool curPartHasDetail = false;
        int curPartStartIdx = 0;
        string curBox = "";
        int idx = 0;

        void FinalizePrevPart()
        {
            if (string.IsNullOrEmpty(curPart)) return;
            if (!curPartHasDetail)
            {
                rows.Add(new SerialNoBoxPartRow
                {
                    Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", BoxNo = "",
                    UserBox = (userBox ?? "").Trim(), InputStatus = "0", Status = "0",
                    ErrMapCode = InvConst.ErrMapCode.QuetThieu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu)
                });
            }
            else
            {
                foreach (var r in rows.Skip(curPartStartIdx).Where(r => r.PartCode == curPart && string.IsNullOrEmpty(r.BoxNo) && r.InputStatus == "1"))
                {
                    r.InputStatus = "0"; r.Status = "0";
                    r.ErrMapCode = InvConst.ErrMapCode.QuetThieu; r.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
                }
            }
        }

        foreach (var line in rawLines)
        {
            var isBox = line.StartsWith(InvConst.PrefixBox, StringComparison.OrdinalIgnoreCase)
                     || line.StartsWith(InvConst.PrefixBoxNew, StringComparison.OrdinalIgnoreCase);
            var isSerial = !isBox && line.StartsWith(InvConst.PrefixSerial, StringComparison.OrdinalIgnoreCase);

            if (isBox)
            {
                if (!string.IsNullOrEmpty(curBox))
                {
                    seenBoxes.Add(line);
                    rows.Add(new SerialNoBoxPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", BoxNo = line,
                        UserBox = (userBox ?? "").Trim(), InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.TrungMa, ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa)
                    });
                    curBox = line;
                    curPartHasDetail = true;
                }
                else
                {
                    curBox = line;
                    var boxDup = !seenBoxes.Add(line) || curPartDup;
                    // Giới hạn pending trong block curPart hiện tại, không ghi đè dòng QUETTHIEU cũ
                    var pending = rows.Skip(curPartStartIdx)
                        .Where(r => r.PartCode == curPart && string.IsNullOrEmpty(r.BoxNo) && !string.IsNullOrEmpty(r.SerialNo_Actual) && r.ErrMapCode != InvConst.ErrMapCode.QuetThieu)
                        .ToList();
                    if (string.IsNullOrEmpty(curPart) || pending.Count == 0)
                    {
                        rows.Add(new SerialNoBoxPartRow
                        {
                            Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", BoxNo = line,
                            UserBox = (userBox ?? "").Trim(), InputStatus = "0", Status = "0",
                            ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                        });
                        curPartHasDetail = true;
                    }
                    else
                    {
                        int i = 0;
                        foreach (var it in pending)
                        {
                            it.BoxNo = line;
                            if (it.InputStatus == "1" && (i > 0 || boxDup))
                            {
                                it.InputStatus = "0"; it.Status = "0";
                                if (string.IsNullOrEmpty(it.ErrMapCode))
                                {
                                    it.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                                    it.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                                }
                            }
                            i++;
                        }
                    }
                }
            }
            else if (isSerial)
            {
                curBox = "";
                var serDup = !seenSerials.Add(line);
                if (string.IsNullOrEmpty(curPart))
                {
                    rows.Add(new SerialNoBoxPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = "", SerialNo_Actual = line, BoxNo = "",
                        UserBox = (userBox ?? "").Trim(), InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    curPartHasDetail = true;
                    var row = new SerialNoBoxPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = line, BoxNo = "",
                        UserBox = (userBox ?? "").Trim(), InputStatus = "1", Status = "1"
                    };
                    if (curPartDup || serDup)
                    {
                        row.InputStatus = "0"; row.Status = "0";
                        row.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                        row.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                    }
                    rows.Add(row);
                }
            }
            else
            {
                FinalizePrevPart();
                curPart = line;
                curPartDup = !seenParts.Add(line);
                curPartHasDetail = false;
                curPartStartIdx = rows.Count;
                curBox = "";
            }
        }
        FinalizePrevPart();

        // Kiểm tra DB theo đúng thứ tự InvInvBalSerialMapSerialBoxPartProvider.cs:578-584:
        // 1. BOXDACO -> 2. SERIDACO -> 3. SERIKHONGCO -> 4. SPKHONGCO
        var validParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).Select(p => p.PartCode).ToListAsync()).Select(U).ToHashSet();
        var secretSet = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).Select(U).ToHashSet();
        var existSerials = await db.InvBalanceSerials.AsNoTracking().Select(s => new { s.SerialNo_Actual, s.BoxNo }).ToListAsync();
        var existSerialSet = existSerials.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existBoxSet = existSerials.Where(x => !string.IsNullOrWhiteSpace(x.BoxNo)).Select(x => U(x.BoxNo)).ToHashSet();

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            if (existBoxSet.Contains(U(r.BoxNo)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.BoxDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (existSerialSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!secretSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!validParts.Contains(U(r.PartCode)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SpKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialBoxPartAsync(
        List<SerialNoBoxPartRow> rows, string userBox, string actor)
    {
        var items = rows ?? [];
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "Inv_InventoryBalanceSerial_AddMulti_InvalidInventoryBalanceSerialTblInput", null, []);
        if (items.Any(r => r.InputStatus == "0"))
            return (false, "Dữ liệu quét có dòng lỗi (InputStatus = 0) — không được phép lưu (InvalidInputStatus).", "InvalidInputStatus", null, []);

        var uBox = (userBox ?? "").Trim();
        if (string.IsNullOrEmpty(uBox))
            return (false, "Người đóng hộp (UserBox) không được trống!", "Inv_InventoryBalanceSerial_AddMulti_InventoryBalanceSerialTblInput_InvalidUserBox", null, []);

        var parts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var boxes = (await db.InvBoxes.AsNoTracking().ToListAsync())
            .GroupBy(b => U(b.BoxNo)).ToDictionary(g => g.Key, g => g.First());
        var secrets = (await db.InvSecrets.AsNoTracking().ToListAsync())
            .GroupBy(s => U(s.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        var existingRows = await db.InvBalanceSerials.AsNoTracking().Select(x => new { x.SerialNo_Actual, x.BoxNo }).ToListAsync();
        var existSerialSet = existingRows.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existBoxSet = existingRows.Where(x => !string.IsNullOrWhiteSpace(x.BoxNo)).Select(x => U(x.BoxNo)).ToHashSet();

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = now.ToString("yyyy-MM-dd");
        var inDocNo = NextDocNo("IN");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var saved = new List<InvInventoryBalanceSerial>();
        var batchBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? expectedPmType = null;

        foreach (var r in items)
        {
            if (string.IsNullOrWhiteSpace(r.BoxNo))
                return (false, "Mã hộp (BoxNo) không được trống!", "Inv_InventoryBalanceSerial_AddMulti_InventoryBalanceSerialTblInput_InvalidBoxNo", null, []);
            if (existBoxSet.Contains(U(r.BoxNo)) || !batchBoxes.Add(r.BoxNo.Trim()))
                return (false, $"Mã hộp '{r.BoxNo}' đã tồn tại trong kho ({InvConst.ErrMapCode.BoxDaCo}).", InvConst.ErrMapCode.BoxDaCo, null, []);
            if (!boxes.TryGetValue(U(r.BoxNo), out var boxEntity))
                return (false, $"Mã hộp '{r.BoxNo}' không tồn tại trong kho sinh mã hộp (Inv_InventoryBox).", "BuilTempInvInventoryBalanceSerial_UpdSerialAndPart_BoxNoNotFound", null, []);
            if (existSerialSet.Contains(U(r.SerialNo_Actual)))
                return (false, $"Serial '{r.SerialNo_Actual}' đã tồn tại trong kho ({InvConst.ErrMapCode.SeriDaCo}).", InvConst.ErrMapCode.SeriDaCo, null, []);
            if (!secrets.ContainsKey(U(r.SerialNo_Actual)))
                return (false, $"Serial '{r.SerialNo_Actual}' không có trong kho sinh số ({InvConst.ErrMapCode.SeriKhongCo}).", InvConst.ErrMapCode.SeriKhongCo, null, []);
            if (!parts.TryGetValue(U(r.PartCode), out var mp))
                return (false, $"Mã sản phẩm '{r.PartCode}' không tồn tại trong Mst_Part ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null, []);

            var rowPmType = string.IsNullOrWhiteSpace(mp.PMType) ? InvConst.DefaultPmType : mp.PMType;
            if (expectedPmType == null) expectedPmType = rowPmType;
            else if (!string.Equals(U(rowPmType), U(expectedPmType), StringComparison.OrdinalIgnoreCase))
                return (false, $"Sản phẩm '{mp.PartCode}' có nhóm vật liệu '{rowPmType}' không đồng nhất với '{expectedPmType}'.", "Inv_InventoryBalanceSerial_AddMulti_InventoryBalanceSerialTblInput_InvalidPMType", null, []);

            var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : U(r.InvCode);
            var entity = new InvInventoryBalanceSerial
            {
                InvCode = invCode, OriginalInvCode = invCode, DLCode = InvConst.DefaultDlCode,
                PartCode = mp.PartCode, PMType = string.IsNullOrWhiteSpace(mp.PMType) ? InvConst.DefaultPmType : mp.PMType,
                SerialNo = r.SerialNo_Actual.Trim(), SerialNo_Actual = r.SerialNo_Actual.Trim(),
                SecretNo = boxEntity.SecretNo, BoxNo = boxEntity.BoxNo, CanNo = r.SerialNo_Actual.Trim(),
                UserBox = uBox, PackageDate = nowStr,
                BlockStatus = "0", FlagNG = "0", FlagMap = "0", FlagUI = "1", FlagSales = "0", FlagBox = "1", FlagCan = "0",
                FormInType = InvConst.FormInType.Auto, IF_InvInFGNo = inDocNo,
                RefNo_Type = "INVF_INVENTORYINFG", RefNo_PK = inDocNo,
                CreateDTimeSv = nowStr, CreateBySv = who, InvDTime = nowStr, InvBy = who, BoxDTime = nowStr, BoxBy = who,
                LUDTime = nowStr, LUBy = who, LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who,
                CreateDTime = now, UpdateDTime = now
            };
            db.InvBalanceSerials.Add(entity);
            db.InvInFGInstSerials.Add(new InvFInventoryInFGInstSerial
            {
                IF_InvInFGNo = inDocNo, PartCode = mp.PartCode, SerialNo = entity.SerialNo,
                IF_InvInFGISStatus = InvConst.DocStatus.Approve, LogLUDTime = nowStr, LogLUBy = who,
                CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
            });
            existSerialSet.Add(U(r.SerialNo_Actual));
            saved.Add(entity);
        }

        var firstInv = saved[0].InvCode;
        var firstPm = saved[0].PMType;
        db.InvInFGs.Add(new InvFInventoryInFG
        {
            IF_InvInFGNo = inDocNo, FormInType = InvConst.FormInType.Auto, InvInType = "FG",
            DLCode = InvConst.DefaultDlCode, InvCode = firstInv, PMType = firstPm,
            CreateDTimeSv = nowStr, CreateBySv = who, ApprDTime = nowStr, ApprBy = who,
            LUDTime = nowStr, LUBy = who, IF_InvInFGStatus = InvConst.DocStatus.Approve,
            Remark = $"Ghép Serial-Hộp-SP ({saved.Count} tem)",
            LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
        });
        foreach (var grp in saved.GroupBy(x => x.PartCode))
        {
            var cnt = grp.Count();
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = inDocNo, PartCode = grp.Key, Qty = cnt, ProductionDate = today,
                IF_InvInFGStatusDtl = InvConst.DocStatus.Approve, LogLUDTime = nowStr, LogLUBy = who,
                CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
            });
            await AdjustInventoryBalanceAsync(firstInv, grp.Key, cnt, who);
            RecordInventoryTx(firstInv, grp.Key, cnt, "InvInventoryBalanceSerial_AddMultiMapSerialBoxPart", "INVF_INVENTORYINFG", inDocNo, $"Ghép Serial-Hộp-SP ({cnt} tem)", who, nowStr);
        }
        foreach (var s in saved)
            RecordSerialMapHistory("SerialNoBoxPartCode", "MapSerialNoBoxPartCode.cshtml", inDocNo, s.InvCode, s.PartCode, s.SerialNo_Actual, s.BoxNo, null, null, who, "Ghép Serial - Hộp - SP");

        await db.SaveChangesAsync();
        return (true, $"Ghép Serial - Mã hộp - Mã sản phẩm thành công! (Phiếu {inDocNo}, {saved.Count} tem)", null, inDocNo, saved);
    }

    // =========================================================================
    // WAVE 3 — MÀN 6: Ghép Serial - Thùng - Sản phẩm (SerialNoCanNoPartCode.cshtml)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:3159-3795
    //                  InvInventoryBalanceSerialManager.cs:1012-1060, 5359-5638
    //                  InvInvBalSerialMapSerialCanPartProvider.cs:316-641
    // Thứ tự quét: PartCode -> SerialNo -> ... -> CanNo (THU|VGC)
    // Thứ tự ưu tiên DB: THUDACO -> SERIDACO -> SERIKHONGCO -> SPKHONGCO
    // =========================================================================
    public async Task<(List<string> RawLines, List<SerialNoCanPartRow> Rows)> ParseAndValidateSerialCanPartAsync(string? rawText, string? userCan, string? userKcs)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var rows = new List<SerialNoCanPartRow>();
        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string curPart = "";
        bool curPartDup = false;
        bool curPartHasDetail = false;
        int curPartStartIdx = 0;
        string curCan = "";
        int idx = 0;

        void FinalizePrevPart()
        {
            if (string.IsNullOrEmpty(curPart)) return;
            if (!curPartHasDetail)
            {
                rows.Add(new SerialNoCanPartRow
                {
                    Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", CanNo = "",
                    UserCan = (userCan ?? "").Trim(), UserKCS = (userKcs ?? "").Trim(), InputStatus = "0", Status = "0",
                    ErrMapCode = InvConst.ErrMapCode.QuetThieu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu)
                });
            }
            else
            {
                foreach (var r in rows.Skip(curPartStartIdx).Where(r => r.PartCode == curPart && string.IsNullOrEmpty(r.CanNo) && r.InputStatus == "1"))
                {
                    r.InputStatus = "0"; r.Status = "0";
                    r.ErrMapCode = InvConst.ErrMapCode.QuetThieu; r.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
                }
            }
        }

        foreach (var line in rawLines)
        {
            var isSerial = line.StartsWith(InvConst.PrefixSerial, StringComparison.OrdinalIgnoreCase);
            var isCan = !isSerial && caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (isSerial)
            {
                curCan = "";
                var serDup = !seenSerials.Add(line);
                if (string.IsNullOrEmpty(curPart))
                {
                    rows.Add(new SerialNoCanPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = "", SerialNo_Actual = line, CanNo = "",
                        UserCan = (userCan ?? "").Trim(), UserKCS = (userKcs ?? "").Trim(), InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    curPartHasDetail = true;
                    var row = new SerialNoCanPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = line, CanNo = "",
                        UserCan = (userCan ?? "").Trim(), UserKCS = (userKcs ?? "").Trim(), InputStatus = "1", Status = "1"
                    };
                    if (curPartDup || serDup)
                    {
                        row.InputStatus = "0"; row.Status = "0";
                        row.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                        row.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                    }
                    rows.Add(row);
                }
            }
            else if (isCan)
            {
                var canUpper = line.ToUpperInvariant();
                if (!string.IsNullOrEmpty(curCan))
                {
                    seenCans.Add(canUpper);
                    rows.Add(new SerialNoCanPartRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", CanNo = canUpper,
                        UserCan = (userCan ?? "").Trim(), UserKCS = (userKcs ?? "").Trim(), InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                    curCan = canUpper;
                    curPartHasDetail = true;
                }
                else
                {
                    curCan = canUpper;
                    var canDup = !seenCans.Add(canUpper) || curPartDup;
                    // Giới hạn pending trong block curPart hiện tại, không ghi đè dòng QUETTHIEU cũ
                    var pending = rows.Skip(curPartStartIdx)
                        .Where(r => r.PartCode == curPart && string.IsNullOrEmpty(r.CanNo) && !string.IsNullOrEmpty(r.SerialNo_Actual) && r.ErrMapCode != InvConst.ErrMapCode.QuetThieu)
                        .ToList();
                    if (string.IsNullOrEmpty(curPart) || pending.Count == 0)
                    {
                        rows.Add(new SerialNoCanPartRow
                        {
                            Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "", CanNo = canUpper,
                            UserCan = (userCan ?? "").Trim(), UserKCS = (userKcs ?? "").Trim(), InputStatus = "0", Status = "0",
                            ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                        });
                        curPartHasDetail = true;
                    }
                    else
                    {
                        // Một thùng có thể chứa nhiều serial cùng mã SP trước đó
                        foreach (var it in pending)
                        {
                            it.CanNo = canUpper;
                            if (it.InputStatus == "1" && canDup)
                            {
                                it.InputStatus = "0"; it.Status = "0";
                                if (string.IsNullOrEmpty(it.ErrMapCode))
                                {
                                    it.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                                    it.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                FinalizePrevPart();
                curPart = line;
                curPartDup = !seenParts.Add(line);
                curPartHasDetail = false;
                curPartStartIdx = rows.Count;
                curCan = "";
            }
        }
        FinalizePrevPart();

        // Kiểm tra DB theo đúng thứ tự InvInvBalSerialMapSerialCanPartProvider.cs:580-586:
        // 1. THUDACO -> 2. SERIDACO -> 3. SERIKHONGCO -> 4. SPKHONGCO
        var validParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).Select(p => p.PartCode).ToListAsync()).Select(U).ToHashSet();
        var secretSet = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).Select(U).ToHashSet();
        var existSerials = await db.InvBalanceSerials.AsNoTracking().Select(s => new { s.SerialNo_Actual, s.CanNo }).ToListAsync();
        var existSerialSet = existSerials.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existCanSet = existSerials.Where(x => !string.IsNullOrWhiteSpace(x.CanNo)).Select(x => U(x.CanNo)).ToHashSet();

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            if (existCanSet.Contains(U(r.CanNo)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.ThuDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (existSerialSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!secretSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!validParts.Contains(U(r.PartCode)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SpKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialCanPartAsync(
        List<SerialNoCanPartRow> rows, string userCan, string userKcs, string actor)
    {
        var items = rows ?? [];
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "Inv_InventoryBalanceSerial_AddMulti_InvalidInventoryBalanceSerialTblInput", null, []);
        if (items.Any(r => r.InputStatus == "0"))
            return (false, "Dữ liệu quét có dòng lỗi (InputStatus = 0) — không được phép lưu (InvalidInputStatus).", "InvalidInputStatus", null, []);

        var uCan = (userCan ?? "").Trim();
        var uKcs = (userKcs ?? "").Trim();
        if (string.IsNullOrEmpty(uCan))
            return (false, "Người đóng thùng (UserCan) không được trống!", "Inv_InventoryBalanceSerial_UpdSerialActualAndCan_InvalidUserCan", null, []);
        if (string.IsNullOrEmpty(uKcs))
            return (false, "KCS (UserKCS) không được trống!", "Inv_InventoryBalanceSerial_UpdSerialActualAndCan_InvalidUserKCS", null, []);

        var parts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var secrets = (await db.InvSecrets.AsNoTracking().ToListAsync())
            .GroupBy(s => U(s.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        var existingRows = await db.InvBalanceSerials.AsNoTracking().Select(x => new { x.SerialNo_Actual, x.CanNo }).ToListAsync();
        var existSerialSet = existingRows.Select(x => U(x.SerialNo_Actual)).ToHashSet();
        var existCanSet = existingRows.Where(x => !string.IsNullOrWhiteSpace(x.CanNo)).Select(x => U(x.CanNo)).ToHashSet();

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = now.ToString("yyyy-MM-dd");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var pendingEntities = new List<InvInventoryBalanceSerial>();

        foreach (var r in items)
        {
            if (string.IsNullOrWhiteSpace(r.CanNo))
                return (false, "Mã thùng (CanNo) không được trống!", "Inv_InventoryBalanceSerial_UpdSerialActualAndCan_InvalidCanNo", null, []);
            if (existCanSet.Contains(U(r.CanNo)))
                return (false, $"Mã thùng '{r.CanNo}' đã tồn tại trong kho ({InvConst.ErrMapCode.ThuDaCo}).", InvConst.ErrMapCode.ThuDaCo, null, []);
            if (existSerialSet.Contains(U(r.SerialNo_Actual)))
                return (false, $"Serial '{r.SerialNo_Actual}' đã tồn tại trong kho ({InvConst.ErrMapCode.SeriDaCo}).", InvConst.ErrMapCode.SeriDaCo, null, []);
            if (!secrets.TryGetValue(U(r.SerialNo_Actual), out var sec))
                return (false, $"Serial '{r.SerialNo_Actual}' không có trong kho sinh số ({InvConst.ErrMapCode.SeriKhongCo}).", "BuilTempInvInventoryBalanceSerial_UpdSerialAndPart_SerialNo_ActualNotFoundInInvRadomNumber", null, []);
            if (!parts.TryGetValue(U(r.PartCode), out var mp))
                return (false, $"Mã sản phẩm '{r.PartCode}' không tồn tại trong Mst_Part ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null, []);

            var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : U(r.InvCode);
            var entity = new InvInventoryBalanceSerial
            {
                InvCode = invCode, OriginalInvCode = invCode, DLCode = InvConst.DefaultDlCode,
                PartCode = mp.PartCode, PMType = string.IsNullOrWhiteSpace(mp.PMType) ? "SU" : mp.PMType,
                SerialNo = r.SerialNo_Actual.Trim(), SerialNo_Actual = r.SerialNo_Actual.Trim(),
                SecretNo = sec.SecretNo, BoxNo = r.SerialNo_Actual.Trim(), CanNo = U(r.CanNo),
                UserCan = uCan, UserKCS = uKcs, PackageDate = nowStr, ProductionDate = today,
                BlockStatus = "0", FlagNG = "0", FlagMap = "1", FlagUI = "1", FlagSales = "0", FlagBox = "0", FlagCan = "1",
                FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = null,
                CreateDTimeSv = nowStr, CreateBySv = who, InvDTime = nowStr, InvBy = who, CanDTime = nowStr, CanBy = who,
                LUDTime = nowStr, LUBy = who, LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who,
                CreateDTime = now, UpdateDTime = now
            };
            existSerialSet.Add(U(r.SerialNo_Actual));
            pendingEntities.Add(entity);
        }

        // Guard chuẩn LIVE SQL (InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv_New20180120):
        // Số tem gán không được vượt quá tồn kế hoạch chưa gắn tem (QtyPlanAvail - QtyAvailOK)
        foreach (var grp in pendingEntities.GroupBy(x => (InvCode: U(x.InvCode), PartCode: U(x.PartCode))))
        {
            var cnt = grp.Count();
            var bal = await db.InvBalances.AsNoTracking().FirstOrDefaultAsync(x =>
                x.InvCode.ToUpper() == grp.Key.InvCode && x.PartCode.ToUpper() == grp.Key.PartCode);
            var availMap = (bal?.QtyPlanAvail ?? 0.0) - (bal?.QtyAvailOK ?? 0.0);
            if ((decimal)cnt > (decimal)availMap)
                return (false, $"Số tem gán ({cnt}) cho sản phẩm '{grp.Key.PartCode}' tại kho '{grp.Key.InvCode}' vượt quá tồn kế hoạch chưa gắn tem ({availMap}).", "InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv", null, []);
        }

        db.InvBalanceSerials.AddRange(pendingEntities);
        // Chuyển tồn kế hoạch sang tồn có tem: Adjust(+cnt, 0) — không tạo thừa phiếu InvF_InventoryInFG, không double-count QtyPlanTotal
        foreach (var grp in pendingEntities.GroupBy(x => (InvCode: x.InvCode, PartCode: x.PartCode)))
        {
            var cnt = grp.Count();
            await AdjustInventoryBalanceAsync(grp.Key.InvCode, grp.Key.PartCode, deltaTotalOk: cnt, deltaPlanTotal: 0.0, who);
            RecordInventoryTx(grp.Key.InvCode, grp.Key.PartCode, qtyChTotalOk: cnt, qtyPlanChTotal: 0.0,
                "InvInventoryBalanceSerial_AddMultiMapSerialCanPart", "INV_INVENTORYBALANCESERIAL",
                grp.First().CanNo ?? "", $"Ghép Serial-Thùng-SP ({cnt} tem)", who, nowStr);
        }
        foreach (var s in pendingEntities)
            RecordSerialMapHistory("SerialNoCanNoPartCode", "MapSerialNoCanNoPartCode.cshtml", s.CanNo, s.InvCode, s.PartCode, s.SerialNo_Actual, null, s.CanNo, null, who, "Ghép Serial - Thùng - SP");

        await db.SaveChangesAsync();
        return (true, $"Ghép thông tin sản phẩm rời (Serial - Thùng - SP) thành công! ({pendingEntities.Count} tem)", null, null, pendingEntities);
    }

    // =========================================================================
    // WAVE 4 — MÀN 1: Ghép Mã QR - Mã thùng bộ (SerialNoCanNo.cshtml / MapSerialNoCanNo)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:1843-2350
    //                  InvInventoryBalanceSerialManager.cs:1165-1215, 3439-3664
    //                  InvInvBalSerialMapSerialCanProvider.cs:255-518
    // Thứ tự quét: SerialNo (-> ...) -> CanNo (THU|VGC)
    // Thứ tự ưu tiên DB: THUDACO -> SERIKOCOKHOXT -> SERIDAMAP -> SERIDABAN
    // =========================================================================
    public async Task<(List<string> RawLines, List<SerialNoCanNoRow> Rows)> ParseAndValidateSerialCanNoAsync(
        string? rawText, string? userCan, string? userKcs)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var caskPrefixes = InvConst.PrefixCask.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var rows = new List<SerialNoCanNoRow>();
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        int idx = 0;
        int curBlockStartIdx = 0;
        bool hasPendingSerials = false;
        var uCan = (userCan ?? "").Trim();
        var uKcs = (userKcs ?? "").Trim();

        foreach (var line in rawLines)
        {
            var isSerial = line.StartsWith(InvConst.PrefixSerial, StringComparison.OrdinalIgnoreCase);
            var isCan = !isSerial && caskPrefixes.Any(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (isSerial)
            {
                if (!hasPendingSerials)
                {
                    curBlockStartIdx = rows.Count;
                    hasPendingSerials = true;
                }
                var serDup = !seenSerials.Add(line);
                var row = new SerialNoCanNoRow
                {
                    Idx = idx++, InvCode = InvConst.DefaultInvCode, SerialNo_Actual = line, CanNo = "",
                    UserCan = uCan, UserKCS = uKcs, InputStatus = "1", Status = "1"
                };
                if (serDup)
                {
                    row.InputStatus = "0"; row.Status = "0";
                    row.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                    row.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                }
                rows.Add(row);
            }
            else if (isCan)
            {
                var canUpper = line.ToUpperInvariant();
                if (!hasPendingSerials)
                {
                    seenCans.Add(canUpper);
                    rows.Add(new SerialNoCanNoRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, SerialNo_Actual = "", CanNo = canUpper,
                        UserCan = uCan, UserKCS = uKcs, InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    var canDup = !seenCans.Add(canUpper);
                    foreach (var it in rows.Skip(curBlockStartIdx).Where(r => string.IsNullOrEmpty(r.CanNo)))
                    {
                        it.CanNo = canUpper;
                        if (it.InputStatus == "1" && canDup)
                        {
                            it.InputStatus = "0"; it.Status = "0";
                            it.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                            it.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                        }
                    }
                    hasPendingSerials = false;
                }
            }
            else
            {
                // Không phải Serial và không khớp tiền tố mã thùng THU|VGC => THULOI
                if (hasPendingSerials)
                {
                    foreach (var it in rows.Skip(curBlockStartIdx).Where(r => string.IsNullOrEmpty(r.CanNo)))
                    {
                        it.CanNo = line;
                        if (it.InputStatus == "1")
                        {
                            it.InputStatus = "0"; it.Status = "0";
                            it.ErrMapCode = InvConst.ErrMapCode.ThuLoi;
                            it.ErrMapName = ErrName(InvConst.ErrMapCode.ThuLoi);
                        }
                    }
                    hasPendingSerials = false;
                }
                else
                {
                    rows.Add(new SerialNoCanNoRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, SerialNo_Actual = "", CanNo = line,
                        UserCan = uCan, UserKCS = uKcs, InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.ThuLoi, ErrMapName = ErrName(InvConst.ErrMapCode.ThuLoi)
                    });
                }
            }
        }

        // Các serial cuối cùng chưa được quét mã thùng => QUETTHIEU
        if (hasPendingSerials)
        {
            foreach (var it in rows.Skip(curBlockStartIdx).Where(r => string.IsNullOrEmpty(r.CanNo) && r.InputStatus == "1"))
            {
                it.InputStatus = "0"; it.Status = "0";
                it.ErrMapCode = InvConst.ErrMapCode.QuetThieu;
                it.ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu);
            }
        }

        // Kiểm tra DB theo đúng thứ tự InvInvBalSerialMapSerialCanProvider.cs:456-462:
        // 1. THUDACO -> 2. SERIKOCOKHOXT -> 3. SERIDAMAP (FlagCan=1) -> 4. SERIDABAN (FlagSales=1)
        var allSerials = await db.InvBalanceSerials.AsNoTracking()
            .Select(s => new { s.SerialNo_Actual, s.CanNo, s.FlagCan, s.FlagSales, s.InvCode })
            .ToListAsync();
        var serialMap = allSerials.GroupBy(x => U(x.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        // Lưu ý canonical dòng 345 có ngoại lệ DLCode cho 3 đơn vị cũ; ở MiniTrace kiểm chặt THUDACO trên các thùng đã đóng (FlagCan=1)
        var existCanSet = allSerials
            .Where(x => x.FlagCan == InvConst.Flag.Active && !string.IsNullOrWhiteSpace(x.CanNo))
            .Select(x => U(x.CanNo)).ToHashSet();

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            if (existCanSet.Contains(U(r.CanNo)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.ThuDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!serialMap.TryGetValue(U(r.SerialNo_Actual), out var s))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriKoCoKhoXT; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (s.FlagCan == InvConst.Flag.Active)
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriDaMap; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (s.FlagSales == InvConst.Flag.Active)
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriDaBan; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else
            {
                r.InvCode = s.InvCode;
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Updated)> SaveSerialNoCanNoAsync(
        List<SerialNoCanNoRow> rows, string userCan, string userKcs, string actor)
    {
        var items = rows ?? [];
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "Inv_InventoryBalanceSerial_MapCan_InvalidInventoryBalanceSerialTblInput", []);
        if (items.Any(r => r.InputStatus == "0"))
            return (false, "Dữ liệu quét có dòng lỗi (InputStatus = 0) — không được phép lưu (InvalidInputStatus).", "InvalidInputStatus", []);

        var uCan = (userCan ?? "").Trim();
        var uKcs = (userKcs ?? "").Trim();
        if (string.IsNullOrEmpty(uCan))
            return (false, "Người đóng thùng (UserCan) không được trống!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserCan", []);

        var existCanSet = (await db.InvBalanceSerials.AsNoTracking()
            .Where(x => x.FlagCan == InvConst.Flag.Active && x.CanNo != null && x.CanNo != "")
            .Select(x => x.CanNo!).ToListAsync()).Select(U).ToHashSet();

        var serKeys = items.Select(r => U(r.SerialNo_Actual)).Distinct().ToList();
        var dbSerials = await db.InvBalanceSerials
            .Where(x => serKeys.Contains(x.SerialNo_Actual.ToUpper()))
            .ToListAsync();
        var serDict = dbSerials.GroupBy(x => U(x.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var boxToCan = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var updated = new List<InvInventoryBalanceSerial>();

        foreach (var r in items)
        {
            if (string.IsNullOrWhiteSpace(r.CanNo))
                return (false, "Mã thùng (CanNo) không được trống!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidCanNo", []);
            var canUpper = U(r.CanNo);
            if (existCanSet.Contains(canUpper))
                return (false, $"Mã thùng '{r.CanNo}' đã tồn tại trong kho ({InvConst.ErrMapCode.ThuDaCo}).", InvConst.ErrMapCode.ThuDaCo, []);
            if (!serDict.TryGetValue(U(r.SerialNo_Actual), out var entity))
                return (false, $"Serial '{r.SerialNo_Actual}' không có trong tồn kho ({InvConst.ErrMapCode.SeriKoCoKhoXT}).", InvConst.ErrMapCode.SeriKoCoKhoXT, []);
            if (entity.FlagSales == InvConst.Flag.Active)
                return (false, $"Serial '{r.SerialNo_Actual}' đã xuất bán ({InvConst.ErrMapCode.SeriDaBan}).", InvConst.ErrMapCode.SeriDaBan, []);
            if (entity.FlagCan == InvConst.Flag.Active)
                return (false, $"Serial '{r.SerialNo_Actual}' đã ghép thùng ({InvConst.ErrMapCode.SeriDaMap}).", InvConst.ErrMapCode.SeriDaMap, []);
            if (string.Equals(entity.FormInType, InvConst.FormInType.Manual, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(uKcs))
                return (false, "KCS (UserKCS) không được trống đối với hàng nhập MANUAL!", "Inv_InventoryBalanceSerial_MapCan_InventoryBalanceSerialTblInput_InvalidUserKCS", []);

            // Guard OneBoxExitOtherCan (canonical InvInventoryBalanceSerialUpdMultiMapSerialCan_New20180120:3645)
            if (entity.FlagBox == InvConst.Flag.Active && !string.IsNullOrWhiteSpace(entity.BoxNo))
            {
                var bKey = U(entity.BoxNo);
                if (boxToCan.TryGetValue(bKey, out var prevCan) && !string.Equals(prevCan, canUpper, StringComparison.OrdinalIgnoreCase))
                    return (false, $"Mã hộp '{entity.BoxNo}' bị gán vào hai thùng khác nhau ('{prevCan}' và '{canUpper}').", "InvInventoryBalanceSerial_Check_OneBoxExitOtherCan", []);
                boxToCan[bKey] = canUpper;
            }

            updated.Add(entity);
        }

        for (var i = 0; i < items.Count; i++)
        {
            var r = items[i];
            var entity = updated[i];
            entity.CanNo = U(r.CanNo);
            entity.UserCan = uCan;
            entity.UserKCS = uKcs;
            entity.CanDTime = nowStr;
            entity.CanBy = who;
            entity.FlagCan = InvConst.Flag.Active;
            entity.LUDTime = nowStr;
            entity.LUBy = who;
            entity.LogLUDTime = nowStr;
            entity.LogLUBy = who;
            entity.UpdateBy = who;
            entity.UpdateDTime = now;
        }

        foreach (var u in updated)
            RecordSerialMapHistory("SerialNoCanNo", "SerialNoCanNo.cshtml", u.CanNo, u.InvCode, u.PartCode, u.SerialNo_Actual, u.BoxNo, u.CanNo, null, who, "Ghép Serial - Mã thùng");

        await db.SaveChangesAsync();
        return (true, $"Map Serial No - Mã thùng thành công! ({updated.Count} tem)", null, updated);
    }

    // =========================================================================
    // WAVE 4 — MÀN 2: Ghép Mã QR - Thông tin SP bộ (SerialNoPartCode.cshtml / MapSerialNoPartCode)
    // Nguồn canonical: Inv_InventoryBalanceSerialController.cs:625-1044
    //                  InvInventoryBalanceSerialManager.cs:961-1011, 4821-5065
    //                  InvInvBalSerialMapSerialPartProvider.cs:250-482
    // Thứ tự quét: PartCode -> SerialNo (-> ...)
    // Thứ tự ưu tiên DB: SPKHONGCO -> SERIKHONGCO -> SERIDACO
    // =========================================================================
    public async Task<(List<string> RawLines, List<SerialNoPartCodeRow> Rows)> ParseAndValidateSerialPartCodeAsync(string? rawText)
    {
        var rawLines = (rawText ?? "")
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (rawLines.Count == 0) return (rawLines, []);

        var errDict = (await db.InvErrMaps.AsNoTracking().ToListAsync())
            .GroupBy(e => U(e.ErrMapCode)).ToDictionary(g => g.Key, g => g.First().ErrMapName);
        string ErrName(string code) => errDict.TryGetValue(U(code), out var n) ? n : code;

        var rows = new List<SerialNoPartCodeRow>();
        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string curPart = "";
        bool curPartDup = false;
        bool curPartHasDetail = false;
        int idx = 0;

        void FinalizePrevPart()
        {
            if (string.IsNullOrEmpty(curPart)) return;
            if (!curPartHasDetail)
            {
                rows.Add(new SerialNoPartCodeRow
                {
                    Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = "",
                    InputStatus = "0", Status = "0",
                    ErrMapCode = InvConst.ErrMapCode.QuetThieu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetThieu)
                });
            }
        }

        foreach (var line in rawLines)
        {
            var isSerial = line.StartsWith(InvConst.PrefixSerial, StringComparison.OrdinalIgnoreCase);
            if (isSerial)
            {
                var serDup = !seenSerials.Add(line);
                if (string.IsNullOrEmpty(curPart))
                {
                    rows.Add(new SerialNoPartCodeRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = "", SerialNo_Actual = line,
                        InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu, ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    });
                }
                else
                {
                    curPartHasDetail = true;
                    var row = new SerialNoPartCodeRow
                    {
                        Idx = idx++, InvCode = InvConst.DefaultInvCode, PartCode = curPart, SerialNo_Actual = line,
                        InputStatus = "1", Status = "1"
                    };
                    if (curPartDup || serDup)
                    {
                        row.InputStatus = "0"; row.Status = "0";
                        row.ErrMapCode = InvConst.ErrMapCode.TrungMa;
                        row.ErrMapName = ErrName(InvConst.ErrMapCode.TrungMa);
                    }
                    rows.Add(row);
                }
            }
            else
            {
                FinalizePrevPart();
                curPart = line;
                curPartDup = !seenParts.Add(line);
                curPartHasDetail = false;
            }
        }
        FinalizePrevPart();

        // Kiểm tra DB theo đúng thứ tự InvInvBalSerialMapSerialPartProvider.cs:422-427:
        // 1. SPKHONGCO -> 2. SERIKHONGCO -> 3. SERIDACO
        var validParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).Select(p => p.PartCode).ToListAsync()).Select(U).ToHashSet();
        var secretSet = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).Select(U).ToHashSet();
        var existSerialSet = (await db.InvBalanceSerials.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).Select(U).ToHashSet();

        foreach (var r in rows.Where(x => x.InputStatus == "1"))
        {
            if (!validParts.Contains(U(r.PartCode)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SpKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (!secretSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriKhongCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
            else if (existSerialSet.Contains(U(r.SerialNo_Actual)))
            {
                r.InputStatus = "0"; r.Status = "0"; r.ErrMapCode = InvConst.ErrMapCode.SeriDaCo; r.ErrMapName = ErrName(r.ErrMapCode);
            }
        }

        return (rawLines, rows);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, List<InvInventoryBalanceSerial> Saved)> SaveSerialNoPartCodeAsync(
        List<SerialNoPartCodeRow> rows, string actor)
    {
        var items = rows ?? [];
        if (items.Count == 0)
            return (false, "Chưa chọn dữ liệu!", "Inv_InventoryBalanceSerial_AddMulti_InvalidInventoryBalanceSerialTblInput", []);
        if (items.Any(r => r.InputStatus == "0"))
            return (false, "Dữ liệu quét có dòng lỗi (InputStatus = 0) — không được phép lưu (InvalidInputStatus).", "InvalidInputStatus", []);

        var parts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var secrets = (await db.InvSecrets.AsNoTracking().ToListAsync())
            .GroupBy(s => U(s.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        var existSerialSet = (await db.InvBalanceSerials.AsNoTracking().Select(x => x.SerialNo_Actual).ToListAsync())
            .Select(U).ToHashSet();

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var pendingEntities = new List<InvInventoryBalanceSerial>();

        foreach (var r in items)
        {
            if (string.IsNullOrWhiteSpace(r.SerialNo_Actual))
                return (false, "SerialNo_Actual không được trống!", "BuilTempInvInventoryBalanceSerial_UpdSerialAndPart_InvalidSerialNo_Actual", []);
            var serActual = r.SerialNo_Actual.Trim();
            var serKey = U(serActual);
            if (!parts.TryGetValue(U(r.PartCode), out var mp))
                return (false, $"Mã sản phẩm '{r.PartCode}' không tồn tại trong Mst_Part ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, []);
            if (existSerialSet.Contains(serKey))
                return (false, $"Serial '{serActual}' đã tồn tại trong kho ({InvConst.ErrMapCode.SeriDaCo}).", InvConst.ErrMapCode.SeriDaCo, []);
            if (!secrets.TryGetValue(serKey, out var sec))
                return (false, $"Serial '{serActual}' không có trong kho sinh số ({InvConst.ErrMapCode.SeriKhongCo}).", "BuilTempInvInventoryBalanceSerial_UpdSerialAndPart_SerialNo_ActualNotFoundInInvRadomNumber", []);

            var invCode = string.IsNullOrWhiteSpace(r.InvCode) ? InvConst.DefaultInvCode : U(r.InvCode);
            var entity = new InvInventoryBalanceSerial
            {
                InvCode = invCode, OriginalInvCode = invCode, DLCode = InvConst.DefaultDlCode,
                PartCode = mp.PartCode, PMType = string.IsNullOrWhiteSpace(mp.PMType) ? "SU" : mp.PMType,
                SerialNo = serActual, SerialNo_Actual = serActual,
                SecretNo = sec.SecretNo, BoxNo = serActual, CanNo = serActual,
                PackageDate = nowStr,
                BlockStatus = "0", FlagNG = "0", FlagMap = "1", FlagUI = "1", FlagSales = "0", FlagBox = "0", FlagCan = "0",
                FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = null,
                CreateDTimeSv = nowStr, CreateBySv = who, InvDTime = nowStr, InvBy = who,
                LUDTime = nowStr, LUBy = who, LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who,
                CreateDTime = now, UpdateDTime = now
            };
            existSerialSet.Add(serKey);
            pendingEntities.Add(entity);
        }

        // Guard chuẩn LIVE SQL (InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv_New20180120)
        foreach (var grp in pendingEntities.GroupBy(x => (InvCode: U(x.InvCode), PartCode: U(x.PartCode))))
        {
            var cnt = grp.Count();
            var bal = await db.InvBalances.AsNoTracking().FirstOrDefaultAsync(x =>
                x.InvCode.ToUpper() == grp.Key.InvCode && x.PartCode.ToUpper() == grp.Key.PartCode);
            var availMap = (bal?.QtyPlanAvail ?? 0.0) - (bal?.QtyAvailOK ?? 0.0);
            if ((decimal)cnt > (decimal)availMap)
                return (false, $"Số tem gán ({cnt}) cho sản phẩm '{grp.Key.PartCode}' tại kho '{grp.Key.InvCode}' vượt quá tồn kế hoạch chưa gắn tem ({availMap}).", "InvInventoryBalanceSerial_Check_QtyMapOnverQtyInInv", []);
        }

        db.InvBalanceSerials.AddRange(pendingEntities);
        // Chuyển tồn kế hoạch sang tồn có tem: Adjust(+cnt, 0) & RefType = 'INV_INVENTORYBALANCESERIAL'
        foreach (var grp in pendingEntities.GroupBy(x => (InvCode: x.InvCode, PartCode: x.PartCode)))
        {
            var cnt = grp.Count();
            await AdjustInventoryBalanceAsync(grp.Key.InvCode, grp.Key.PartCode, deltaTotalOk: cnt, deltaPlanTotal: 0.0, who);
            RecordInventoryTx(grp.Key.InvCode, grp.Key.PartCode, qtyChTotalOk: cnt, qtyPlanChTotal: 0.0,
                "Inv_InventoryBalanceSerial_AddMulti_MapSerialPart", "INV_INVENTORYBALANCESERIAL",
                grp.First().SerialNo_Actual, $"Ghép Serial-SP ({cnt} tem)", who, nowStr);
        }
        foreach (var s in pendingEntities)
            RecordSerialMapHistory("SerialNoPartCode", "SerialNoPartCode.cshtml", s.SerialNo_Actual, s.InvCode, s.PartCode, s.SerialNo_Actual, null, null, null, who, "Ghép Serial - Mã SP");

        await db.SaveChangesAsync();
        return (true, $"Kết nối Serial No - Thông tin sản phẩm thành công! ({pendingEntities.Count} tem)", null, pendingEntities);
    }

    // =========================================================================
    // WAVE 4 — MÀN 3 & 4: Tạo & Cập nhật phiếu xuất kho không mã vạch (InvF_InventoryOutFG/Create & Update)
    // Nguồn canonical: InvF_InventoryOutFGController.cs:99-206
    //                  InvFInventoryOutFGManager.cs:775-976
    // =========================================================================
    public async Task<string> GenerateNextInvOutFGNoAsync()
    {
        var count = await db.InvOutFGs.CountAsync();
        return $"OUT{DateTime.Now:yyyyMMdd}{count + 1:000}";
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> SaveInvOutFGAsync(
        string? ifInvOutFGNo, string? invCode, string? pmType, string? formOutType, string? remark,
        List<InvFInventoryOutFGDtlRowVm> details, bool isUpdate, string actor)
    {
        var docNo = string.IsNullOrWhiteSpace(ifInvOutFGNo) ? await GenerateNextInvOutFGNoAsync() : ifInvOutFGNo.Trim().ToUpperInvariant();
        var cleanDtls = (details ?? []).Where(d => !string.IsNullOrWhiteSpace(d.PartCode)).ToList();
        if (cleanDtls.Count == 0)
            return (false, "Chưa chọn sản phẩm cho phiếu xuất kho!", "InvF_InventoryOutFG_Save_InvalidInputInvFInventoryOutFGDtlTbl", null);

        var activeParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());

        var existing = await db.InvOutFGs.FirstOrDefaultAsync(x => x.IF_InvOutFGNo.ToUpper() == docNo);
        if (isUpdate && existing == null)
            return (false, $"Không tìm thấy phiếu xuất '{docNo}'.", "InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound", null);
        if (!isUpdate && existing != null)
            return (false, $"Số phiếu xuất '{docNo}' đã tồn tại.", "InvF_InventoryOutFG_CheckDB_InvOutFGNoExist", null);

        if (existing != null && !string.Equals(existing.IF_InvOutFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu xuất '{docNo}' đang ở trạng thái '{existing.IF_InvOutFGStatus}', chỉ cho phép sửa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryOutFG_Save_InvalidStatus", null);

        var seenParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolvedParts = new List<(MstPart Part, double Qty)>();
        var targetPm = !string.IsNullOrWhiteSpace(pmType) ? U(pmType) : (existing != null && !string.IsNullOrWhiteSpace(existing.PMType) ? U(existing.PMType) : "");

        foreach (var d in cleanDtls)
        {
            var pk = U(d.PartCode);
            if (!seenParts.Add(pk))
                return (false, $"Trùng mã sản phẩm '{d.PartCode}' trong phiếu xuất ({InvConst.ErrMapCode.TrungMa}).", InvConst.ErrMapCode.TrungMa, null);
            if (!activeParts.TryGetValue(pk, out var mp))
                return (false, $"Mã sản phẩm '{d.PartCode}' không tồn tại hoặc ngừng hoạt động ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null);
            if (d.Qty <= 0)
                return (false, $"Số lượng sản phẩm '{d.PartCode}' phải lớn hơn 0.", "InvF_InventoryOutFG_Save_InvalidQty", null);

            if (string.IsNullOrEmpty(targetPm)) targetPm = U(mp.PMType);
            if (!string.Equals(U(mp.PMType), targetPm, StringComparison.OrdinalIgnoreCase))
                return (false, $"Sản phẩm '{mp.PartCode}' có nhóm vật liệu '{mp.PMType}' không khớp với phiếu '{targetPm}'.", "InvF_InventoryOutFG_Save_InventoryOutFGInputTbl_InvalidPMType", null);

            resolvedParts.Add((mp, d.Qty));
        }

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();
        var resolvedInv = !string.IsNullOrWhiteSpace(invCode) ? U(invCode) : (existing != null && !string.IsNullOrWhiteSpace(existing.InvCode) ? existing.InvCode : InvConst.DefaultInvCode);
        var resolvedFormOut = !string.IsNullOrWhiteSpace(formOutType) ? U(formOutType) : (existing != null && !string.IsNullOrWhiteSpace(existing.FormOutType) ? existing.FormOutType : InvConst.FormOutType.KhongMaVach);

        // Guard InvFInventoryOut_CheckQtyNoSerial ngay lúc Create/Update cho phiếu KHONGMAVACH:
        // Qty <= (QtyPlanTotal - QtyTotalOK) tại kho xuất resolvedInv
        if (string.Equals(resolvedFormOut, InvConst.FormOutType.KhongMaVach, StringComparison.OrdinalIgnoreCase))
        {
            var invUpper = U(resolvedInv);
            var balMap = (await db.InvBalances.AsNoTracking()
                .Where(b => b.InvCode.ToUpper() == invUpper)
                .ToListAsync())
                .GroupBy(b => U(b.PartCode))
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var (mp, qty) in resolvedParts)
            {
                balMap.TryGetValue(U(mp.PartCode), out var bal);
                var availNoSerial = (bal?.QtyPlanTotal ?? 0.0) - (bal?.QtyTotalOK ?? 0.0);
                if (qty <= 0 || (decimal)qty > (decimal)availNoSerial)
                    return (false, $"Sản phẩm '{mp.PartCode}' tại kho '{resolvedInv}' không đủ tồn kho chưa gắn tem để xuất ({qty} > {availNoSerial}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
            }
        }

        if (existing == null)
        {
            existing = new InvFInventoryOutFG
            {
                IF_InvOutFGNo = docNo,
                FormOutType = resolvedFormOut,
                InvOutType = "FG",
                DLCode = InvConst.DefaultDlCode,
                InvCode = resolvedInv,
                PMType = targetPm,
                CreateDTimeSv = nowStr,
                CreateBySv = who,
                LUDTime = nowStr,
                LUBy = who,
                IF_InvOutFGStatus = InvConst.DocStatus.Pending,
                Remark = remark?.Trim(),
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who,
                CreateDTime = now,
                UpdateDTime = now
            };
            db.InvOutFGs.Add(existing);
            foreach (var (mp, qty) in resolvedParts)
            {
                db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
                {
                    IF_InvOutFGNo = docNo, PartCode = mp.PartCode, Qty = qty,
                    IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending,
                    LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
                });
            }
            await db.SaveChangesAsync();
            return (true, $"Tạo phiếu xuất kho không mã vạch '{docNo}' thành công!", null, existing);
        }
        else
        {
            // Không wipe CreateDTimeSv, CreateBySv, CreateDTime, CreateBy, DLCode, InvOutType, FormOutType khi Update
            existing.InvCode = resolvedInv;
            existing.PMType = targetPm;
            if (remark != null) existing.Remark = remark.Trim();
            existing.LUDTime = nowStr; existing.LUBy = who;
            existing.LogLUDTime = nowStr; existing.LogLUBy = who;
            existing.UpdateBy = who; existing.UpdateDTime = now;

            var oldDtls = await db.InvOutFGDtls.Where(x => x.IF_InvOutFGNo.ToUpper() == docNo).ToListAsync();
            var oldByPart = oldDtls.GroupBy(x => U(x.PartCode)).ToDictionary(g => g.Key, g => g.First());
            db.InvOutFGDtls.RemoveRange(oldDtls);
            foreach (var (mp, qty) in resolvedParts)
            {
                oldByPart.TryGetValue(U(mp.PartCode), out var prev);
                db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
                {
                    IF_InvOutFGNo = docNo, PartCode = mp.PartCode, Qty = qty,
                    IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending,
                    LogLUDTime = nowStr, LogLUBy = who,
                    CreateBy = prev?.CreateBy ?? who, UpdateBy = who,
                    CreateDTime = prev?.CreateDTime ?? now, UpdateDTime = now
                });
            }
            await db.SaveChangesAsync();
            return (true, $"Sửa phiếu xuất kho không mã vạch '{docNo}' thành công!", null, existing);
        }
    }

    public async Task<(bool Ok, string Message, string? ErrorCode, InvFInventoryOutFG? Doc)> PartialUpdateInvOutFGAsync(
        string ifInvOutFGNo, string? remark, string? invCode, List<PartialInvOutFGDtlReq>? details, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvOutFGNo))
            return (false, "Thiếu số phiếu xuất.", "InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound", null);

        var docNo = U(ifInvOutFGNo);
        var existing = await db.InvOutFGs.FirstOrDefaultAsync(x => x.IF_InvOutFGNo.ToUpper() == docNo);
        if (existing == null)
            return (false, $"Không tìm thấy phiếu xuất '{ifInvOutFGNo}'.", "InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound", null);
        if (!string.Equals(existing.IF_InvOutFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu xuất '{existing.IF_InvOutFGNo}' đang ở trạng thái '{existing.IF_InvOutFGStatus}', chỉ cho phép sửa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryOutFG_Save_InvalidStatus", null);

        var now = DateTime.Now;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        var who = string.IsNullOrWhiteSpace(actor) ? "api" : actor.Trim();

        if (remark != null) existing.Remark = remark.Trim();
        if (!string.IsNullOrWhiteSpace(invCode)) existing.InvCode = U(invCode);
        existing.LUDTime = nowStr; existing.LUBy = who;
        existing.LogLUDTime = nowStr; existing.LogLUBy = who;
        existing.UpdateBy = who; existing.UpdateDTime = now;

        var isNoSerialDoc = string.Equals(existing.FormOutType, InvConst.FormOutType.KhongMaVach, StringComparison.OrdinalIgnoreCase);
        Dictionary<string, InvInventoryBalance>? noSerialBalMap = null;
        if (isNoSerialDoc)
        {
            var invUpper = U(existing.InvCode);
            noSerialBalMap = (await db.InvBalances.AsNoTracking()
                .Where(b => b.InvCode.ToUpper() == invUpper)
                .ToListAsync())
                .GroupBy(b => U(b.PartCode))
                .ToDictionary(g => g.Key, g => g.First());
        }

        if (details != null)
        {
            if (details.Count == 0)
                return (false, "Danh sách chi tiết không được rỗng khi truyền Details.", "InvF_InventoryOutFG_Save_InvalidInputInvFInventoryOutFGDtlTbl", null);

            var activeParts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
                .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
            var existingDtls = await db.InvOutFGDtls.Where(x => x.IF_InvOutFGNo.ToUpper() == docNo).ToListAsync();
            var existingMap = existingDtls.GroupBy(x => U(x.PartCode)).ToDictionary(g => g.Key, g => g.First());

            var seenPayloadParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in details)
            {
                if (string.IsNullOrWhiteSpace(d.PartCode))
                    return (false, "Thiếu PartCode trong dòng chi tiết.", InvConst.ErrMapCode.SpKhongCo, null);
                var pk = U(d.PartCode);
                if (!seenPayloadParts.Add(pk))
                    return (false, $"Trùng mã sản phẩm '{d.PartCode}' trong cùng yêu cầu cập nhật ({InvConst.ErrMapCode.TrungMa}).", InvConst.ErrMapCode.TrungMa, null);
                if (!activeParts.TryGetValue(pk, out var mp))
                    return (false, $"Mã sản phẩm '{d.PartCode}' không tồn tại ({InvConst.ErrMapCode.SpKhongCo}).", InvConst.ErrMapCode.SpKhongCo, null);
                if (!string.IsNullOrWhiteSpace(existing.PMType) && !string.Equals(U(mp.PMType), U(existing.PMType), StringComparison.OrdinalIgnoreCase))
                    return (false, $"Sản phẩm '{mp.PartCode}' có PMType '{mp.PMType}' không khớp '{existing.PMType}'.", "InvF_InventoryOutFG_Save_InventoryOutFGInputTbl_InvalidPMType", null);

                if (existingMap.TryGetValue(pk, out var row))
                {
                    var checkQty = d.Qty.HasValue ? (double)d.Qty.Value : row.Qty;
                    if (d.Qty.HasValue && d.Qty.Value <= 0)
                        return (false, $"Qty của '{mp.PartCode}' phải > 0.", "InvF_InventoryOutFG_Save_InvalidQty", null);
                    if (isNoSerialDoc && noSerialBalMap != null)
                    {
                        noSerialBalMap.TryGetValue(pk, out var bal);
                        var availNoSerial = (bal?.QtyPlanTotal ?? 0.0) - (bal?.QtyTotalOK ?? 0.0);
                        if ((decimal)checkQty > (decimal)availNoSerial)
                            return (false, $"Sản phẩm '{mp.PartCode}' tại kho '{existing.InvCode}' không đủ tồn kho chưa gắn tem để xuất ({checkQty} > {availNoSerial}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
                    }
                    if (d.Qty.HasValue) row.Qty = (double)d.Qty.Value;
                    row.LogLUDTime = nowStr; row.LogLUBy = who; row.UpdateBy = who; row.UpdateDTime = now;
                }
                else
                {
                    if (!d.Qty.HasValue || d.Qty.Value <= 0)
                        return (false, $"Dòng mới '{mp.PartCode}' cần Qty > 0.", "InvF_InventoryOutFG_Save_InvalidQty", null);
                    if (isNoSerialDoc && noSerialBalMap != null)
                    {
                        noSerialBalMap.TryGetValue(pk, out var bal);
                        var availNoSerial = (bal?.QtyPlanTotal ?? 0.0) - (bal?.QtyTotalOK ?? 0.0);
                        if (d.Qty.Value > (decimal)availNoSerial)
                            return (false, $"Sản phẩm '{mp.PartCode}' tại kho '{existing.InvCode}' không đủ tồn kho chưa gắn tem để xuất ({d.Qty.Value} > {availNoSerial}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
                    }
                    db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
                    {
                        IF_InvOutFGNo = existing.IF_InvOutFGNo, PartCode = mp.PartCode, Qty = (double)d.Qty.Value,
                        IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending,
                        LogLUDTime = nowStr, LogLUBy = who, CreateBy = who, UpdateBy = who, CreateDTime = now, UpdateDTime = now
                    });
                }
            }
        }
        else if (isNoSerialDoc && !string.IsNullOrWhiteSpace(invCode) && noSerialBalMap != null)
        {
            var existingDtls = await db.InvOutFGDtls.AsNoTracking().Where(x => x.IF_InvOutFGNo.ToUpper() == docNo).ToListAsync();
            foreach (var row in existingDtls)
            {
                noSerialBalMap.TryGetValue(U(row.PartCode), out var bal);
                var availNoSerial = (bal?.QtyPlanTotal ?? 0.0) - (bal?.QtyTotalOK ?? 0.0);
                if ((decimal)row.Qty > (decimal)availNoSerial)
                    return (false, $"Sản phẩm '{row.PartCode}' tại kho '{existing.InvCode}' không đủ tồn kho chưa gắn tem để xuất ({row.Qty} > {availNoSerial}).", "InvFInventoryOut_CheckQtyNoSerial_InvalidQty", null);
            }
        }

        await db.SaveChangesAsync();
        return (true, $"Cập nhật phiếu xuất kho '{existing.IF_InvOutFGNo}' thành công!", null, existing);
    }

    public async Task<(bool Ok, string Message, string? ErrorCode)> DeleteInvOutFGAsync(string ifInvOutFGNo, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvOutFGNo))
            return (false, "Mã phiếu xuất trống!", "InvF_InventoryOutFG_Delete_EmptyNo");
        var docNo = U(ifInvOutFGNo);
        var existing = await db.InvOutFGs.FirstOrDefaultAsync(x => x.IF_InvOutFGNo.ToUpper() == docNo);
        if (existing == null)
            return (false, $"Mã phiếu xuất '{ifInvOutFGNo}' không có trong hệ thống!", "InvF_InventoryOutFG_CheckDB_InvOutFGNoNotFound");
        if (!string.Equals(existing.IF_InvOutFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu xuất '{existing.IF_InvOutFGNo}' đang ở trạng thái '{existing.IF_InvOutFGStatus}', chỉ cho phép xóa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryOutFG_Save_InvalidStatus");

        var dtls = await db.InvOutFGDtls.Where(x => x.IF_InvOutFGNo.ToUpper() == docNo).ToListAsync();
        db.InvOutFGDtls.RemoveRange(dtls);
        db.InvOutFGs.Remove(existing);
        await db.SaveChangesAsync();
        return (true, $"Xóa phiếu xuất '{existing.IF_InvOutFGNo}' thành công!", null);
    }

    // =========================================================================
    // WAVE 4 — MÀN 5: Quản lý kho thành phẩm (InvF_InventoryInFG/Index.cshtml & Delete)
    // Nguồn canonical: InvF_InventoryInFGController.cs:25-93, 387-433
    // =========================================================================
    public async Task<List<InvFInventoryInFG>> SearchInvInFGsAsync(
        string? docNo, string? partCode, string? fromDate, string? toDate, string? status)
    {
        var paged = await SearchInvInFGsPagedAsync(docNo, partCode, fromDate, toDate, status, page: 1, pageSize: 200);
        return paged.Items;
    }

    public async Task<PagedCatalogResult<InvFInventoryInFG>> SearchInvInFGsPagedAsync(
        string? docNo, string? partCode, string? fromDate, string? toDate, string? status,
        int page = 1, int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var q = db.InvInFGs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(docNo))
        {
            var term = docNo.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            q = q.Where(x => EF.Functions.Like(x.IF_InvInFGNo, $"%{term}%", "\\"));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = U(status);
            q = q.Where(x => x.IF_InvInFGStatus.ToUpper() == st);
        }
        if (!string.IsNullOrWhiteSpace(fromDate))
        {
            var fromCur = $"{fromDate.Trim()} 00:00:00";
            q = q.Where(x => string.Compare(x.CreateDTimeSv, fromCur) >= 0);
        }
        if (!string.IsNullOrWhiteSpace(toDate))
        {
            var toCur = $"{toDate.Trim()} 23:59:59";
            q = q.Where(x => string.Compare(x.CreateDTimeSv, toCur) <= 0);
        }
        if (!string.IsNullOrWhiteSpace(partCode))
        {
            var pk = U(partCode);
            var matchedNos = await db.InvInFGDtls.AsNoTracking()
                .Where(d => d.PartCode.ToUpper() == pk)
                .Select(d => d.IF_InvInFGNo.ToUpper())
                .Distinct()
                .ToListAsync();
            q = q.Where(x => matchedNos.Contains(x.IF_InvInFGNo.ToUpper()));
        }
        var totalCount = await q.CountAsync();
        var items = await q.AsNoTracking().OrderByDescending(x => x.CreateDTime).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedCatalogResult<InvFInventoryInFG>
        {
            Items = items,
            TotalCount = totalCount,
            TotalAll = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<(bool Ok, string Message, string? ErrorCode)> DeleteInvInFGAsync(string ifInvInFGNo, string actor)
    {
        if (string.IsNullOrWhiteSpace(ifInvInFGNo))
            return (false, "Mã phiếu nhập trống!", "InvF_InventoryInFG_Delete_EmptyNo");
        var docNo = U(ifInvInFGNo);
        var existing = await db.InvInFGs.FirstOrDefaultAsync(x => x.IF_InvInFGNo.ToUpper() == docNo);
        if (existing == null)
            return (false, $"Mã phiếu nhập '{ifInvInFGNo}' không có trong hệ thống!", "InvF_InventoryInFG_CheckDB_InvInFGNoNotFound");
        if (!string.Equals(existing.IF_InvInFGStatus, InvConst.DocStatus.Pending, StringComparison.OrdinalIgnoreCase))
            return (false, $"Phiếu nhập '{existing.IF_InvInFGNo}' đang ở trạng thái '{existing.IF_InvInFGStatus}', chỉ cho phép xóa phiếu '{InvConst.DocStatus.Pending}'.", "InvF_InventoryInFG_Save_InvalidStatus");

        var dtls = await db.InvInFGDtls.Where(x => x.IF_InvInFGNo.ToUpper() == docNo).ToListAsync();
        db.InvInFGDtls.RemoveRange(dtls);
        db.InvInFGs.Remove(existing);
        await db.SaveChangesAsync();
        return (true, $"Xóa phiếu nhập '{existing.IF_InvInFGNo}' thành công!", null);
    }

    public string BuildCsv<T>(IEnumerable<T> items, (string Header, Func<T, object?> Getter)[] columns)
    {
        var sb = new StringBuilder();
        sb.Append('\uFEFF'); // UTF-8 BOM để Excel hiển thị tiếng Việt có dấu chuẩn
        sb.AppendLine(string.Join(",", columns.Select(c => CsvEsc(c.Header))));
        foreach (var item in items)
            sb.AppendLine(string.Join(",", columns.Select(c => CsvEsc(c.Getter(item)?.ToString() ?? ""))));
        return sb.ToString();
    }

    private static string CsvEsc(string s)
    {
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }
}
