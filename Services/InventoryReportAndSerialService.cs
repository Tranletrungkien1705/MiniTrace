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
    Task<List<RptInvFInventoryOutFGSumRow>> GetRptInvFInventoryOutFGSumAsync(string? partCode, string? agentCode, string? fromDate, string? toDate);
    Task<List<RptInvFInventoryInFGSumRow>> GetRptInvFInventoryInFGSumAsync(string? partCode, string? fromDate, string? toDate);
    Task<List<RptInventoryBalanceMonthRow>> GetRptInvInventoryBalanceMonthAsync(string? fmonth, string? tmonth);

    Task<(List<string> RawLines, List<SerialNoPartBoxCanRow> Rows)> ParseAndValidatePartBoxCanAsync(string? rawText, string? userBox);
    Task<(bool Ok, string Message, string? InDocNo, List<InvInventoryBalanceSerial> Saved)> SaveSerialNoPartBoxCanAsync(List<SerialNoPartBoxCanRow> rows, string userBox, string actor);

    Task<CanBoxReplaceCalcVm> ParseAndValidateCanBoxReplaceAsync(string? rawText, bool isSenVoi);
    Task<(bool Ok, string Message, List<InvCanBoxReplaceLog> Logs)> SaveCanBoxReplaceAsync(CanBoxReplaceCalcVm vm, string actor);

    string BuildCsv<T>(IEnumerable<T> items, (string Header, Func<T, object?> Getter)[] columns);
}

public class InventoryReportAndSerialService(AppDbContext db) : IInventoryReportAndSerialService
{
    private static string U(string? s) => (s ?? "").Trim().ToUpperInvariant();

    public Task<List<MstPart>> GetActivePartsAsync() =>
        db.MstParts.Where(p => p.FlagActive == InvConst.Flag.Active)
            .OrderBy(p => p.PartCode).ToListAsync();

    public Task<List<MstAgent>> GetActiveAgentsAsync() =>
        db.MstAgents.Where(a => a.FlagActive == InvConst.Flag.Active)
            .OrderBy(a => a.AgentCode).ToListAsync();

    // =========================================================================
    // MÀN 1: Báo cáo xuất kho (RptInvFInventoryOutFGSum.cshtml)
    // =========================================================================
    public async Task<List<RptInvFInventoryOutFGSumRow>> GetRptInvFInventoryOutFGSumAsync(
        string? partCode, string? agentCode, string? fromDate, string? toDate)
    {
        var fromCur = string.IsNullOrWhiteSpace(fromDate) ? "1900-01-01 00:00:00" : $"{fromDate.Trim()} 00:00:00";
        var toCur = string.IsNullOrWhiteSpace(toDate) ? "2100-01-01 23:59:59" : $"{toDate.Trim()} 23:59:59";
        var partFilter = (partCode ?? "").Trim();
        var agentFilter = (agentCode ?? "").Trim();

        var outDocsQuery = db.InvOutFGs.AsNoTracking()
            .Where(o => o.IF_InvOutFGStatus == InvConst.DocStatus.Approve
                     && string.Compare(o.CreateDTimeSv, fromCur) >= 0
                     && string.Compare(o.CreateDTimeSv, toCur) <= 0);

        var outDocs = await outDocsQuery.ToListAsync();
        if (outDocs.Count == 0) return [];

        var docMap = outDocs.ToDictionary(d => U(d.IF_InvOutFGNo), d => d);
        var docNos = outDocs.Select(d => d.IF_InvOutFGNo).ToList();

        var dtlQuery = db.InvOutFGDtls.AsNoTracking()
            .Where(d => docNos.Contains(d.IF_InvOutFGNo));
        if (!string.IsNullOrEmpty(partFilter))
            dtlQuery = dtlQuery.Where(d => EF.Functions.Like(d.PartCode, partFilter));
        var dtls = await dtlQuery.ToListAsync();
        if (dtls.Count == 0) return [];

        var serialQuery = db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.IF_InvOutFGNo != null && docNos.Contains(s.IF_InvOutFGNo));
        if (!string.IsNullOrEmpty(partFilter))
            serialQuery = serialQuery.Where(s => EF.Functions.Like(s.PartCode, partFilter));
        if (!string.IsNullOrEmpty(agentFilter))
            serialQuery = serialQuery.Where(s => s.AgentCode != null && EF.Functions.Like(s.AgentCode, agentFilter));
        var serials = await serialQuery.ToListAsync();

        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var agents = (await db.MstAgents.AsNoTracking().ToListAsync())
            .GroupBy(a => U(a.AgentCode)).ToDictionary(g => g.Key, g => g.First());

        var dtlKeys = dtls.Select(d => (Doc: U(d.IF_InvOutFGNo), Part: U(d.PartCode))).ToHashSet();

        // Đúng truy vấn canonical: COUNT(SerialNo_Actual) nhóm theo (InvCode, DLCode, PartCode, AgentCode)
        var rows = serials
            .Where(s => !string.IsNullOrWhiteSpace(s.IF_InvOutFGNo)
                     && docMap.ContainsKey(U(s.IF_InvOutFGNo))
                     && dtlKeys.Contains((U(s.IF_InvOutFGNo), U(s.PartCode))))
            .GroupBy(s =>
            {
                var doc = docMap[U(s.IF_InvOutFGNo)];
                return (InvCode: doc.InvCode, DLCode: doc.DLCode, PartCode: U(s.PartCode), AgentCode: U(s.AgentCode));
            })
            .Select(g =>
            {
                parts.TryGetValue(g.Key.PartCode, out var mp);
                agents.TryGetValue(g.Key.AgentCode, out var ma);
                return new RptInvFInventoryOutFGSumRow
                {
                    InvCode = g.Key.InvCode,
                    DLCode = g.Key.DLCode,
                    PartCode = mp?.PartCode ?? g.Key.PartCode,
                    PartName = mp?.PartName ?? g.Key.PartCode,
                    AgentCode = ma?.AgentCode ?? g.Key.AgentCode,
                    AgentName = ma?.AgentName ?? g.Key.AgentCode,
                    TotalQtyOut = g.Count(),
                    CreateDTimeSvFrom = fromDate,
                    CreateDTimeSvTo = toDate
                };
            })
            .OrderBy(r => r.InvCode).ThenBy(r => r.PartCode).ThenBy(r => r.AgentCode)
            .ToList();

        return rows;
    }

    // =========================================================================
    // MÀN 3: Báo cáo nhập kho (RptInvFInventoryInFGSum.cshtml)
    // =========================================================================
    public async Task<List<RptInvFInventoryInFGSumRow>> GetRptInvFInventoryInFGSumAsync(
        string? partCode, string? fromDate, string? toDate)
    {
        var fromCur = string.IsNullOrWhiteSpace(fromDate) ? "1900-01-01 00:00:00" : $"{fromDate.Trim()} 00:00:00";
        var toCur = string.IsNullOrWhiteSpace(toDate) ? "2100-01-01 23:59:59" : $"{toDate.Trim()} 23:59:59";
        var partFilter = (partCode ?? "").Trim();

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
        if (!string.IsNullOrEmpty(partFilter))
            dtlQuery = dtlQuery.Where(d => EF.Functions.Like(d.PartCode, partFilter));
        var dtls = await dtlQuery.ToListAsync();

        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());

        var rows = dtls
            .Where(d => docMap.ContainsKey(U(d.IF_InvInFGNo)))
            .GroupBy(d =>
            {
                var doc = docMap[U(d.IF_InvInFGNo)];
                return (InvCode: doc.InvCode, DLCode: doc.DLCode, PartCode: U(d.PartCode));
            })
            .Select(g =>
            {
                parts.TryGetValue(g.Key.PartCode, out var mp);
                return new RptInvFInventoryInFGSumRow
                {
                    InvCode = g.Key.InvCode,
                    DLCode = g.Key.DLCode,
                    PartCode = mp?.PartCode ?? g.Key.PartCode,
                    PartName = mp?.PartName ?? g.Key.PartCode,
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
    // Nguồn canonical: InvInventoryBalanceMonthProvider.cs:296-518
    // - TotalQtyInvBegin: QtyInvEnd của tháng (fmonth - 1) trong Inv_InventoryBalanceMonthDtl (fallback QtyInvBegin của fmonth)
    // - TotalQtyIn / TotalQtyOut: phát sinh từ Inv_InventoryBalanceMonthDtl + phiếu duyệt InvF_InventoryInFG/OutFG trong kỳ
    // - TotalQtyInvEnd = TotalQtyInvBegin + TotalQtyIn - TotalQtyOut (dòng 499)
    // - Loại bỏ dòng cả 3 số liệu = 0 (dòng 515-517)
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

        var allMonthDtls = await db.InvBalanceMonthDtls.AsNoTracking()
            .Where(m => (string.Compare(m.InvBalMonth, fromMonthKey) >= 0 && string.Compare(m.InvBalMonth, toMonthKey) <= 0)
                     || m.InvBalMonth == prevMonthKey)
            .ToListAsync();

        var inRangeMonth = allMonthDtls
            .Where(m => string.Compare(m.InvBalMonth, fromMonthKey) >= 0 && string.Compare(m.InvBalMonth, toMonthKey) <= 0)
            .ToList();
        var prevRows = allMonthDtls
            .Where(m => m.InvBalMonth == prevMonthKey)
            .GroupBy(m => (Inv: U(m.InvCode), Part: U(m.PartCode)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.QtyInvEnd));

        // Phát sinh nhập/xuất LIVE từ phiếu đã duyệt trong khoảng [dtimeFrom..dtimeTo]
        var liveInDocs = await db.InvInFGs.AsNoTracking()
            .Where(d => d.IF_InvInFGStatus == InvConst.DocStatus.Approve
                     && string.Compare(d.CreateDTimeSv, dtimeFrom) >= 0
                     && string.Compare(d.CreateDTimeSv, dtimeTo) <= 0)
            .ToListAsync();
        var liveInMap = liveInDocs.ToDictionary(d => U(d.IF_InvInFGNo), d => d);
        var liveInNos = liveInDocs.Select(d => d.IF_InvInFGNo).ToList();
        var liveInDtls = liveInNos.Count == 0
            ? []
            : await db.InvInFGDtls.AsNoTracking().Where(d => liveInNos.Contains(d.IF_InvInFGNo)).ToListAsync();
        var liveInByKey = liveInDtls
            .Where(d => liveInMap.ContainsKey(U(d.IF_InvInFGNo)))
            .GroupBy(d => (Inv: U(liveInMap[U(d.IF_InvInFGNo)].InvCode), Part: U(d.PartCode)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));

        var liveOutDocs = await db.InvOutFGs.AsNoTracking()
            .Where(d => d.IF_InvOutFGStatus == InvConst.DocStatus.Approve
                     && string.Compare(d.CreateDTimeSv, dtimeFrom) >= 0
                     && string.Compare(d.CreateDTimeSv, dtimeTo) <= 0)
            .ToListAsync();
        var liveOutMap = liveOutDocs.ToDictionary(d => U(d.IF_InvOutFGNo), d => d);
        var liveOutNos = liveOutDocs.Select(d => d.IF_InvOutFGNo).ToList();
        var liveOutDtls = liveOutNos.Count == 0
            ? []
            : await db.InvOutFGDtls.AsNoTracking().Where(d => liveOutNos.Contains(d.IF_InvOutFGNo)).ToListAsync();
        var liveOutByKey = liveOutDtls
            .Where(d => liveOutMap.ContainsKey(U(d.IF_InvOutFGNo)))
            .GroupBy(d => (Inv: U(liveOutMap[U(d.IF_InvOutFGNo)].InvCode), Part: U(d.PartCode)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));

        var monthInByKey = inRangeMonth
            .GroupBy(m => (Inv: U(m.InvCode), Part: U(m.PartCode)))
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.InvBalMonth).ToList());

        var allKeys = new HashSet<(string Inv, string Part)>();
        foreach (var k in prevRows.Keys) allKeys.Add(k);
        foreach (var k in monthInByKey.Keys) allKeys.Add(k);
        foreach (var k in liveInByKey.Keys) allKeys.Add(k);
        foreach (var k in liveOutByKey.Keys) allKeys.Add(k);

        var parts = (await db.MstParts.AsNoTracking().ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());

        var rows = new List<RptInventoryBalanceMonthRow>();
        foreach (var key in allKeys)
        {
            monthInByKey.TryGetValue(key, out var mList);
            var beginQty = prevRows.TryGetValue(key, out var prevEnd)
                ? prevEnd
                : (mList != null && mList.Count > 0 ? mList[0].QtyInvBegin : 0.0);

            var closedIn = mList?.Sum(x => x.QtyIn) ?? 0.0;
            var closedOut = mList?.Sum(x => x.QtyOut) ?? 0.0;
            var liveIn = liveInByKey.TryGetValue(key, out var li) ? li : 0.0;
            var liveOut = liveOutByKey.TryGetValue(key, out var lo) ? lo : 0.0;

            var inQty = closedIn + liveIn;
            var outQty = Math.Abs(closedOut + liveOut);
            var endQty = beginQty + inQty - outQty;

            // Điều kiện lọc canonical (InvInventoryBalanceMonthProvider.cs:515-517)
            if (Math.Abs(beginQty) < 0.0001 && Math.Abs(inQty) < 0.0001 && Math.Abs(outQty) < 0.0001)
                continue;

            parts.TryGetValue(key.Part, out var mp);
            rows.Add(new RptInventoryBalanceMonthRow
            {
                InvCode = mList?.FirstOrDefault()?.InvCode ?? key.Inv,
                PartCode = mp?.PartCode ?? key.Part,
                PartName = mp?.PartName ?? key.Part,
                PartType = mp?.PartType ?? "",
                PartTypeName = mp?.PartTypeName ?? "",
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
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBoxes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenCans = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string curPart = "";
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
                if (!seenSerials.Add(curSerial) || !seenBoxes.Add(line))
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

        // Kiểm tra CSDL (đúng thứ tự ưu tiên lỗi canonical: Sản phẩm -> Thùng -> Hộp -> Serial kho sinh số -> Serial đã tồn tại)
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
            if (!validParts.Contains(U(r.PartCode)))
                MarkErr(r, InvConst.ErrMapCode.SpKhongCo, ErrName);
            else if (existCanSet.Contains(U(r.CanNo)))
                MarkErr(r, InvConst.ErrMapCode.ThuDaCo, ErrName);
            else if (existBoxSet.Contains(U(r.BoxNo)))
                MarkErr(r, InvConst.ErrMapCode.BoxDaCo, ErrName);
            else if (!secretSet.Contains(U(r.SerialNo_Actual)))
                MarkErr(r, InvConst.ErrMapCode.SeriKhongCo, ErrName);
            else if (existSerialSet.Contains(U(r.SerialNo_Actual)))
                MarkErr(r, InvConst.ErrMapCode.SeriDaCo, ErrName);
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
        var inDocNo = $"IN{now:yyMMddHHmmss}";

        var parts = (await db.MstParts.AsNoTracking().Where(p => p.FlagActive == InvConst.Flag.Active).ToListAsync())
            .GroupBy(p => U(p.PartCode)).ToDictionary(g => g.Key, g => g.First());
        var secrets = (await db.InvSecrets.AsNoTracking().ToListAsync())
            .GroupBy(s => U(s.SerialNo_Actual)).ToDictionary(g => g.Key, g => g.First());
        var existingSerials = (await db.InvBalanceSerials.AsNoTracking().Select(x => x.SerialNo_Actual).ToListAsync())
            .Select(U).ToHashSet();

        var saved = new List<InvInventoryBalanceSerial>();
        var who = string.IsNullOrWhiteSpace(actor) ? "minitrace" : actor.Trim();

        foreach (var r in validRows)
        {
            var partKey = U(r.PartCode);
            var serialKey = U(r.SerialNo_Actual);
            if (!parts.TryGetValue(partKey, out var mp))
                return (false, $"Mã sản phẩm '{r.PartCode}' không tồn tại trong Mst_Part ({InvConst.ErrMapCode.SpKhongCo}).", null, []);
            if (!secrets.TryGetValue(serialKey, out var sec))
                return (false, $"Serial '{r.SerialNo_Actual}' không có trong kho sinh số ({InvConst.ErrMapCode.SeriKhongCo}).", null, []);
            if (existingSerials.Contains(serialKey))
                return (false, $"Serial '{r.SerialNo_Actual}' đã tồn tại trong tồn kho ({InvConst.ErrMapCode.SeriDaCo}).", null, []);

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

        // Tạo phiếu nhập kho thành phẩm tương ứng để báo cáo RptInvFInventoryInFGSum cập nhật ngay
        var firstInv = saved[0].InvCode;
        var firstPm = saved[0].PMType;
        db.InvInFGs.Add(new InvFInventoryInFG
        {
            IF_InvInFGNo = inDocNo,
            FormInType = InvConst.FormInType.Manual,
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
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = inDocNo,
                PartCode = grp.Key,
                Qty = grp.Count(),
                ProductionDate = today,
                IF_InvInFGStatusDtl = InvConst.DocStatus.Approve,
                LogLUDTime = nowStr,
                LogLUBy = who,
                CreateBy = who,
                UpdateBy = who
            });
        }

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
        var existingBoxSet = (await db.InvBalanceSerials.AsNoTracking()
            .Where(s => s.BoxNo != null && s.BoxNo != "")
            .Select(s => s.BoxNo!).Distinct().ToListAsync()).Select(U).ToHashSet();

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
                if (vm.LstInvInventoryCanCurrents.Count == 0)
                {
                    // Nguồn canonical (Controller:5816): chưa quét thùng đã quét hộp => QUETSAITHUTU
                    var errItem = new BoxReplaceItem
                    {
                        Idx = idxBox++, BoxNo = line, BoxNo_Curr = line,
                        InputStatus = "0", Status = "0",
                        ErrMapCode = InvConst.ErrMapCode.QuetSaiThuTu,
                        ErrMapName = ErrName(InvConst.ErrMapCode.QuetSaiThuTu)
                    };
                    if (isBoxCur) { vm.LstInvInventoryBoxCurrents.Add(errItem); isBoxCur = false; }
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
        var canPairs = vm.LstInvInventoryCanReplaces
            .Where(c => c.InputStatus == "1" && !string.IsNullOrWhiteSpace(c.CanNo_Curr) && !string.IsNullOrWhiteSpace(c.CanNo))
            .ToList();
        var boxPairs = vm.LstInvInventoryBoxReplaces
            .Where(b => b.InputStatus == "1" && !string.IsNullOrWhiteSpace(b.BoxNo_Curr) && !string.IsNullOrWhiteSpace(b.BoxNo))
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
            var curr = pair.CanNo_Curr.Trim();
            var next = pair.CanNo.Trim().ToUpperInvariant();

            var targets = await db.InvBalanceSerials
                .Where(s => s.CanNo != null && EF.Functions.Like(s.CanNo, curr) && s.FlagCan == InvConst.Flag.Active)
                .ToListAsync();
            if (targets.Count == 0)
                return (false, $"Mã thùng hiện tại '{curr}' không tồn tại hoặc chưa ghép thùng trong kho ({InvConst.ErrMapCode.ThuKhongCo}).", []);

            var dupTarget = await db.InvBalanceSerials
                .AnyAsync(s => s.CanNo != null && EF.Functions.Like(s.CanNo, next));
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
                CodeCurr = curr.ToUpperInvariant(),
                CodeNew = next,
                AffectedSerialCount = targets.Count,
                InputStatus = "1",
                ReplacedBy = who,
                ReplacedAt = now
            };
            db.InvCanBoxReplaceLogs.Add(log);
            logs.Add(log);
        }

        foreach (var pair in boxPairs)
        {
            var curr = pair.BoxNo_Curr.Trim();
            var next = pair.BoxNo.Trim();

            var targets = await db.InvBalanceSerials
                .Where(s => s.BoxNo != null && EF.Functions.Like(s.BoxNo, curr) && s.FlagBox == InvConst.Flag.Active)
                .ToListAsync();
            if (targets.Count == 0)
                return (false, $"Mã hộp hiện tại '{curr}' không tồn tại hoặc chưa ghép hộp trong kho ({InvConst.ErrMapCode.BoxKhongCo}).", []);

            var dupTarget = await db.InvBalanceSerials
                .AnyAsync(s => s.BoxNo != null && EF.Functions.Like(s.BoxNo, next));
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
                CodeCurr = curr,
                CodeNew = next,
                AffectedSerialCount = targets.Count,
                InputStatus = "1",
                ReplacedBy = who,
                ReplacedAt = now
            };
            db.InvCanBoxReplaceLogs.Add(log);
            logs.Add(log);
        }

        await db.SaveChangesAsync();
        var totalSerials = logs.Sum(x => x.AffectedSerialCount);
        return (true, $"Chỉnh sửa thông tin thành công! ({logs.Count} cặp thay thế, {totalSerials} tem cập nhật)", logs);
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
