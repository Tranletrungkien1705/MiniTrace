using Microsoft.EntityFrameworkCore;
using MiniTrace.Data;

namespace MiniTrace.Services;

// Opt-in projection only for the existing authenticated stock report and its existing pickers.
public static class BalanceWorkspaceRead
{
    public const string Projection = "balance-workspace-v1";
    private const int MaxRows = 10000;
    private const int MaxCatalog = 20000;
    public sealed record PartOption(string PartCode, string PartName);
    public sealed record InventoryOption(string InvCode, string InvName);
    public sealed record Picker<T>(string Projection, List<T> Items);
    public sealed record Row(string InvCode, string InvName, string PartCode, string PartName, string PartType,
        double QtyTotalOK, double QtyAvailOK, double QtyPlanTotal);
    public sealed record Report(string Projection, string RequestedPartCode, string RequestedInvCode,
        int Count, double TotalQtyPlanTotal, List<Row> Items);
    private sealed record PartLabel(string Code, string Name, string Type);
    private sealed record InvLabel(string Code, string Name);
    private sealed record Balance(string InvCode, string PartCode, double TotalOK, double AvailOK, double PlanTotal);

    private static bool CodeValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value == value.Trim() && !value.Any(char.IsControl);
    private static bool Unique<T>(IEnumerable<T> values, Func<T,string> code) =>
        values.All(v => CodeValid(code(v))) &&
        values.Select(code).Distinct(StringComparer.OrdinalIgnoreCase).Count() == values.Count();

    private static Task<bool> OrgReady(AppDbContext db, Guid org, CancellationToken ct) =>
        org == Guid.Empty || db.CurrentOrgId != org
            ? Task.FromResult(false)
            : db.Orgs.AsNoTracking().AnyAsync(o => o.Id == org, ct);

    public static async Task<Picker<PartOption>?> PartsAsync(AppDbContext db, Guid org, CancellationToken ct = default)
    {
        if (!await OrgReady(db, org, ct)) return null;
        var rows = await db.MstParts.AsNoTracking().Where(p => p.OrgId == org)
            .OrderBy(p => p.PartCode).Select(p => new PartOption(p.PartCode, p.PartName))
            .Take(MaxCatalog + 1).ToListAsync(ct);
        if (rows.Count > MaxCatalog || !Unique(rows, p => p.PartCode) || rows.Any(p => p.PartName == null)) return null;
        // Preserve the existing first page of the product picker (page 1, size 200).
        return new(Projection, rows.Take(200).ToList());
    }

    public static async Task<Picker<InventoryOption>?> InventoriesAsync(AppDbContext db, Guid org, CancellationToken ct = default)
    {
        if (!await OrgReady(db, org, ct)) return null;
        var rows = await db.MstInventories.AsNoTracking().Where(i => i.OrgId == org)
            .OrderBy(i => i.InvCode).Select(i => new InventoryOption(i.InvCode, i.InvName))
            .Take(MaxCatalog + 1).ToListAsync(ct);
        if (rows.Count > MaxCatalog || !Unique(rows, i => i.InvCode) || rows.Any(i => i.InvName == null)) return null;
        return new(Projection, rows);
    }

    public static async Task<Report?> ReportAsync(AppDbContext db, Guid org, string? partCode, string? invCode,
        CancellationToken ct = default)
    {
        if (!await OrgReady(db, org, ct)) return null;
        var part = (partCode ?? "").Trim();
        var inv = (invCode ?? "").Trim();
        var partUpper = part.ToUpperInvariant();
        var invUpper = inv.ToUpperInvariant();
        var q = db.InvBalances.AsNoTracking().Where(b => b.OrgId == org);
        if (partUpper.Length > 0) q = q.Where(b => b.PartCode.ToUpper() == partUpper);
        if (invUpper.Length > 0) q = q.Where(b => b.InvCode.ToUpper() == invUpper);
        var balances = await q.OrderByDescending(b => b.CreateDTime).ThenBy(b => b.InvCode).ThenBy(b => b.PartCode)
            .Select(b => new Balance(b.InvCode, b.PartCode, b.QtyTotalOK, b.QtyAvailOK, b.QtyPlanTotal))
            .Take(MaxRows + 1).ToListAsync(ct);
        if (balances.Count > MaxRows) return null;
        if (balances.Count == 0) return new(Projection, part, inv, 0, 0d, []);
        // Select only metadata; do not materialize unit prices, contact details or operational secrets.
        var parts = await db.MstParts.AsNoTracking().Where(p => p.OrgId == org)
            .Select(p => new PartLabel(p.PartCode, p.PartName, p.PartType)).Take(MaxCatalog + 1).ToListAsync(ct);
        var invs = await db.MstInventories.AsNoTracking().Where(i => i.OrgId == org)
            .Select(i => new InvLabel(i.InvCode, i.InvName)).Take(MaxCatalog + 1).ToListAsync(ct);
        if (parts.Count > MaxCatalog || invs.Count > MaxCatalog) return null;
        var partMap = parts.ToLookup(p => p.Code, StringComparer.OrdinalIgnoreCase);
        var invMap = invs.ToLookup(i => i.Code, StringComparer.OrdinalIgnoreCase);
        var keys = new HashSet<(string,string)>();
        var rows = new List<Row>(balances.Count);
        foreach (var b in balances)
        {
            if (!CodeValid(b.InvCode) || !CodeValid(b.PartCode) ||
                !keys.Add((b.InvCode.ToUpperInvariant(), b.PartCode.ToUpperInvariant())) ||
                !double.IsFinite(b.TotalOK) || !double.IsFinite(b.AvailOK) || !double.IsFinite(b.PlanTotal))
                return null;
            var ps = partMap[b.PartCode].ToArray();
            var ins = invMap[b.InvCode].ToArray();
            // A missing label or case-fold collision is not a partial/zero stock result.
            if (ps.Length != 1 || ins.Length != 1 || !CodeValid(ps[0].Code) || !CodeValid(ins[0].Code) ||
                ps[0].Name == null || ps[0].Type == null || ins[0].Name == null)
                return null;
            rows.Add(new(b.InvCode, ins[0].Name, b.PartCode, ps[0].Name, ps[0].Type, b.TotalOK, b.AvailOK, b.PlanTotal));
        }
        var total = rows.Sum(r => r.QtyPlanTotal);
        return double.IsFinite(total) ? new(Projection, part, inv, rows.Count, total, rows) : null;
    }
}
