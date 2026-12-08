using System.ComponentModel.DataAnnotations.Schema;

namespace MiniTrace.Models;

// ═══════════════════════════════════════════════════════════════════════════
// INBRAND CLOSING ENTITIES: VerifiedID, ELTS, QueSync, MapIDInBox, MstNNT,
// OSInos, P0 bizSupplier.web & P0 ApprInvBal.Console
// ═══════════════════════════════════════════════════════════════════════════

[Table("Inv_InventoryVerifiedID")]
public class InvInventoryVerifiedId : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IDNo { get; set; } = "";
    public string PIN { get; set; } = "";
    public string ProductCode { get; set; } = "";
    public string? ProductName { get; set; }
    public string? ProductionLotNo { get; set; }
    public string? ProductionDate { get; set; }
    public string? ShiftInCode { get; set; }
    public string? UserKCS { get; set; }
    public string? BoxNo { get; set; }
    public string? CanNo { get; set; }
    public string InvCode { get; set; } = InvConst.DefaultInvCode;
    public string? CustomerCode { get; set; }
    public string? CustomerName { get; set; }
    public string? WarrantyDateStart { get; set; }
    public string? PhoneNoUser { get; set; }
    public string? DealerNameUser { get; set; }
    public string FlagNG { get; set; } = "0";
    public string FlagMap { get; set; } = "1";
    public string FlagSales { get; set; } = "0";
    public string FlagBox { get; set; } = "0";
    public string FlagCan { get; set; } = "0";
    public string FlagPIN { get; set; } = "1";
    public string FlagRecall { get; set; } = "0";
    public string FlagBlock { get; set; } = "0";
    public string? BlockReason { get; set; }
    public string IDType { get; set; } = "NORMAL";
    public string? MapLatitude { get; set; }
    public string? MapLongitude { get; set; }
    public int ScanCount { get; set; }
    public DateTime? LastScanAtUtc { get; set; }
    public string? LogLUDTimeUTC { get; set; }
    public string? LogLUBy { get; set; }
}

[Table("ELTS_SyncLog")]
public class EltsSyncLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string SyncBatchNo { get; set; } = "";
    public string SyncType { get; set; } = "VERIFIED_ID";       // NETWORK / NNT / VERIFIED_ID / BOX / EVENT / SNAPSHOT
    public string TargetEntity { get; set; } = "Inv_InventoryVerifiedID";
    public int RecordCount { get; set; }
    public int SuccessCount { get; set; }
    public int ErrorCount { get; set; }
    public string Status { get; set; } = "SUCCESS";              // SUCCESS / WARNING / FAILED
    public string? ErrorDetail { get; set; }
    public string TriggeredBy { get; set; } = "system";
    public DateTime SyncedAtUtc { get; set; } = DateTime.UtcNow;
}

[Table("Que_Sync")]
public class QueSyncItem : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string QueueNo { get; set; } = "";
    public string QueueType { get; set; } = "EVENT";             // EVENT / CTE / KDE / NNT / VERIFIED_ID_IN_OUT / BOX / CARTON
    public string RefKey { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "PENDING";              // PENDING / PROCESSING / DONE / FAILED
    public int RetryCount { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "system";
}

[Table("Map_IDInBox")]
public class MapIdInBox : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BoxNo { get; set; } = "";
    public string IDNo { get; set; } = "";
    public string InvCode { get; set; } = InvConst.DefaultInvCode;
    public string ProductCode { get; set; } = "";
    public string? ProductCodeUser { get; set; }
    public string? ProductName { get; set; }
    public string? RefBoxNo { get; set; }
    public string FlagActive { get; set; } = "1";
    public string FlagDuplicate { get; set; } = "0";
    public string FlagReplace { get; set; } = "0";
    public DateTime DTimeCreate { get; set; } = DateTime.UtcNow;
    public string? LogLUDTimeUTC { get; set; }
    public string? LogLUBy { get; set; }
}

[Table("Map_IDInBoxHist")]
public class MapIdInBoxHist : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ActionType { get; set; } = "ADD";              // ADD / MERGE / RESTORE / REPLACE
    public string BoxNo { get; set; } = "";
    public string? TargetBoxNo { get; set; }
    public string IDNo { get; set; } = "";
    public string Actor { get; set; } = "system";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[Table("Mst_NNT")]
public class MstNnt : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string MST { get; set; } = "";
    public string? OrgIDCode { get; set; }
    public string NNTFullName { get; set; } = "";
    public string NetworkID { get; set; } = "4221896000";
    public string? MSTParent { get; set; }
    public string? ProvinceCode { get; set; }
    public string? DistrictCode { get; set; }
    public string? DLCode { get; set; }
    public string? NNTAddress { get; set; }
    public string? NNTMobile { get; set; }
    public string? NNTPhone { get; set; }
    public string? PresentBy { get; set; }
    public string? BusinessRegNo { get; set; }
    public string? GovTaxID { get; set; }
    public string? ContactName { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Website { get; set; }
    public string? BankName { get; set; }
    public string? AccNo { get; set; }
    public string BizType { get; set; } = "PRODUCTION";
    public string DealerType { get; set; } = "MANUFACTURER";
    public string RegisterStatus { get; set; } = "APPROVED";
    public string? GLN { get; set; }
    public string FlagActive { get; set; } = "1";
    public string? LogLUDTimeUTC { get; set; }
    public string? LogLUBy { get; set; }
}

[Table("OS_Inos_Package")]
public class OsInosPackage : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PackageCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string LicenseType { get; set; } = "ENTERPRISE";
    public string Subscription { get; set; } = "YEARLY";
    public double Price { get; set; }
    public int StampQuota { get; set; }
    public string? Description { get; set; }
    public string FlagActive { get; set; } = "1";
}

[Table("OS_Inos_OrgLicense")]
public class OsInosOrgLicense : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string LicenseKey { get; set; } = "";
    public string PackageCode { get; set; } = "";
    public string MST { get; set; } = "";
    public string OrgName { get; set; } = "";
    public int TotalQuota { get; set; }
    public int UsedQuota { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public DateTime StartAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime EndAtUtc { get; set; } = DateTime.UtcNow.AddYears(1);
}

[Table("OS_Inos_LicOrder")]
public class OsInosLicOrder : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string OrderNo { get; set; } = "";
    public string PackageCode { get; set; } = "";
    public string MST { get; set; } = "";
    public string? DiscountCode { get; set; }
    public int Qty { get; set; } = 1;
    public double TotalAmount { get; set; }
    public string Status { get; set; } = "PENDING";              // PENDING / PAID / ACTIVATED
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ActivatedAtUtc { get; set; }
    public string? Remark { get; set; }
}

// ── P0 Module 1: bizSupplier.web (Cổng Nhà Cung Cấp) ────────────────────────

[Table("Mst_Supplier")]
public class MstSupplier : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string SupCode { get; set; } = "";
    public string SupType { get; set; } = "MATERIAL";            // MATERIAL / PACKAGING / OEM / LOGISTICS
    public string SupName { get; set; } = "";
    public string? TaxCode { get; set; }
    public string? ProvinceCode { get; set; }
    public string? Address { get; set; }
    public string? ContactName { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? CertIso { get; set; }
    public string OnboardingStatus { get; set; } = "APPROVED";   // DRAFT / SUBMITTED / APPROVED / SUSPENDED
    public string FlagActive { get; set; } = "1";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? Remark { get; set; }
}

[Table("Sup_LotSubmission")]
public class SupplierLotSubmission : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string SubmissionNo { get; set; } = "";
    public string SupCode { get; set; } = "";
    public string SupName { get; set; } = "";
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public string LotNo { get; set; } = "";
    public string ProductionDate { get; set; } = "";
    public string? ExpiryDate { get; set; }
    public double Quantity { get; set; }
    public string UnitCode { get; set; } = "CAI";
    public string? CoaFileName { get; set; }
    public string? CoaRefNo { get; set; }
    public string? CooFileName { get; set; }
    public string? CooOriginCountry { get; set; }
    public string ApprovalStatus { get; set; } = "PENDING";      // PENDING / VERIFIED / REJECTED
    public string? VerifiedBy { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public string? Remark { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[Table("Sup_AsnShipment")]
public class SupplierAsnShipment : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string AsnNo { get; set; } = "";
    public string SupCode { get; set; } = "";
    public string SubmissionNo { get; set; } = "";
    public string InvCode { get; set; } = InvConst.DefaultInvCode;
    public string? CarrierName { get; set; }
    public string? VehiclePlate { get; set; }
    public string? TrackingNo { get; set; }
    public string? ExpectedArrival { get; set; }
    public double ShippedQty { get; set; }
    public double ReceivedQty { get; set; }
    public string Status { get; set; } = "IN_TRANSIT";           // DRAFT / IN_TRANSIT / ARRIVED / RECEIVED
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Remark { get; set; }
}

[Table("Sup_RecallResponse")]
public class SupplierRecallResponse : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ResponseNo { get; set; } = "";
    public string RecallRefNo { get; set; } = "";
    public string SupCode { get; set; } = "";
    public string LotNo { get; set; } = "";
    public string PartCode { get; set; } = "";
    public double AffectedQty { get; set; }
    public double QuarantinedQty { get; set; }
    public string CorrectiveAction { get; set; } = "";
    public string? EvidenceDoc { get; set; }
    public string Status { get; set; } = "OPEN";                 // OPEN / ACKNOWLEDGED / CONTAINED / CLOSED
    public string? RespondedBy { get; set; }
    public DateTime? RespondedAtUtc { get; set; }
}

// ── P0 Module 2: ApprInvBal.Console (Phê duyệt & Chốt Tồn kho Định kỳ) ────

[Table("Inv_BalanceApprovalPeriod")]
public class InvBalanceApprovalPeriod : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodCode { get; set; } = "";                 // yyyy-MM-01
    public string InvCode { get; set; } = "ALL";
    public string Status { get; set; } = "RECONCILED";           // OPEN / RECONCILED / APPROVED / LOCKED
    public double SystemTotalQty { get; set; }
    public double ScannedTotalQty { get; set; }
    public double VarianceQty { get; set; }
    public int MatchedLines { get; set; }
    public int VarianceLines { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? LockedBy { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public DateTime LastRunAtUtc { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}

[Table("Inv_BalanceApprovalLine")]
public class InvBalanceApprovalLine : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodCode { get; set; } = "";
    public string InvCode { get; set; } = "";
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public double BeginQty { get; set; }
    public double InQty { get; set; }
    public double OutQty { get; set; }
    public double SystemEndQty { get; set; }
    public double ScannedSerialQty { get; set; }
    public double VarianceQty { get; set; }
    public string VarianceStatus { get; set; } = "MATCH";        // MATCH / SURPLUS / SHORTAGE
    public string? AdjustmentNote { get; set; }
    public bool Resolved { get; set; }
}

[Table("Inv_BalanceApprovalLog")]
public class InvBalanceApprovalLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodCode { get; set; } = "";
    public string ActionType { get; set; } = "RECONCILE";        // RECONCILE / APPROVE / LOCK / REOPEN
    public string Actor { get; set; } = "system";
    public string Summary { get; set; } = "";
    public string? DetailText { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
