using System.ComponentModel.DataAnnotations.Schema;

namespace MiniTrace.Models;

/// <summary>
/// Cạnh phả hệ đa chặng giữa các lô / pallet / đại lý / tem bán lẻ (RawMaterial -> ProductionBatch -> FinishedLot -> Pallet -> Dealer -> RetailScan).
/// </summary>
[Table("LotGenealogyEdges")]
public class LotGenealogyEdge : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ChainCode { get; set; } = "";
    public int? ParentLotId { get; set; }
    public string ParentCode { get; set; } = "";
    public int? ChildLotId { get; set; }
    public string ChildCode { get; set; } = "";
    public string RelationType { get; set; } = "ProducedBatch"; // ConsumedInto | ProducedBatch | PackedToPallet | ShippedToDealer | RetailActivated
    public string Stage { get; set; } = "ProductionBatch";    // RawMaterial | ProductionBatch | FinishedLot | Pallet | Dealer | RetailScan
    public string? ParentStage { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string PartnerName { get; set; } = "";
    public decimal Qty { get; set; }
    public string Unit { get; set; } = "Đơn vị";
    public string LocationName { get; set; } = "";
    public string? WarehouseCode { get; set; }
    public string? DealerCode { get; set; }
    public string Status { get; set; } = "ACTIVE"; // ACTIVE | MONITORED | QUARANTINED | RECALLED
    public string? SerialRange { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Chiến dịch mô phỏng &amp; thực thi thu hồi (Mock Recall / Quarantine Lock) kèm Audit Trail bất biến.
/// </summary>
[Table("RecallCampaigns")]
public class RecallCampaign : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string RootLotCode { get; set; } = "";
    public string? ProductName { get; set; }
    public string Direction { get; set; } = "both";
    public string Reason { get; set; } = "";
    public int AffectedUnits { get; set; }
    public int QuarantinedUnits { get; set; }
    public int ImpactedWarehousesCount { get; set; }
    public int ImpactedDealersCount { get; set; }
    public int ShippedUnitsCount { get; set; }
    public int RetailScansCount { get; set; }
    public string ImpactSummaryJson { get; set; } = "{}";
    public string AuditTrailJson { get; set; } = "[]";
    public string Status { get; set; } = "Simulated"; // Simulated | Quarantined | Closed
    public string CreatedBy { get; set; } = "system";
    public string? QuarantinedBy { get; set; }
    public string? QuarantineNote { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? QuarantinedAtUtc { get; set; }
}
