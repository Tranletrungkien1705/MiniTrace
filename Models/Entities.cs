using System.ComponentModel.DataAnnotations.Schema;

namespace MiniTrace.Models;

public class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
public interface IOrgOwned { Guid OrgId { get; set; } }

/// <summary>Loại sự kiện truy xuất (Critical Tracking Event — chuẩn GS1).</summary>
public enum EventType
{
    Produced = 0,      // Sản xuất (commissioning)
    QualityChecked = 1,// Kiểm định chất lượng
    Packed = 2,        // Đóng gói
    Warehoused = 3,    // Nhập kho
    Shipped = 4,       // Vận chuyển/xuất kho
    Received = 5,      // Đại lý nhận hàng
    Retailed = 6,      // Bày bán tại điểm bán lẻ
    Sold = 7           // Bán cho người tiêu dùng
}

public class Product : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";       // GTIN
    public string Name { get; set; } = "";
    public string? Origin { get; set; }           // xuất xứ
    public string? Manufacturer { get; set; }
}

/// <summary>Đơn vị truy xuất (lô/serial) — mã duy nhất toàn cục để tra cứu công khai.</summary>
public class TraceUnit : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";        // duy nhất TOÀN CỤC (GS1 serial/lot)
    public int ProductId { get; set; }
    public string LotNo { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Product Product { get; set; } = null!;
    public List<TraceEvent> Events { get; set; } = [];

    public EventType? LastStage => Events.Count == 0 ? null : Events.OrderBy(e => e.OccurredAt).Last().Type;
}

/// <summary>Sự kiện trong chuỗi truy xuất (CTE + KDE: ai/ở đâu/khi nào).</summary>
public class TraceEvent : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int UnitId { get; set; }
    public EventType Type { get; set; }
    public string Location { get; set; } = "";    // KDE: địa điểm
    public string Actor { get; set; } = "";        // KDE: đơn vị thực hiện
    public DateTime OccurredAt { get; set; } = DateTime.Now;
    public string? Note { get; set; }
    public TraceUnit Unit { get; set; } = null!;
}

// ============================================================================
// PORT 1:1 TỪ 2017.A.iNOS.InBrand (idn.iNOS.InBrand.V10.common/Models & Constants)
// ============================================================================

/// <summary>Hằng nghiệp vụ từ Const.Biz.cs (idn.iNOS.InBrand.common.Constants).</summary>
public static class InvConst
{
    public static class Flag
    {
        public const string Active = "1";
        public const string Inactive = "0";
        public const string Yes = "1";
        public const string No = "0";
    }

    public static class FormInType
    {
        public const string Manual = "MANUAL";
        public const string Auto = "AUTO";
    }

    public static class FormOutType
    {
        public const string MaVach = "MAVACH";
        public const string KhongMaVach = "KHONGMAVACH";
    }

    public static class DocStatus
    {
        public const string Pending = "PENDING";
        public const string Approve = "APPROVE";
        public const string Cancel = "CANCEL";
        public const string Finish = "FINISH";
    }

    public static class ErrMapCode
    {
        public const string SeriKhongCo = "SERIKHONGCO";       // Serial không có trong kho sinh số
        public const string SeriKoCoKhoXT = "SERIKOCOKHOXT";   // Serial không có trong kho xuất trả
        public const string SeriDaCo = "SERIDACO";             // Serial đã tồn tại trong kho
        public const string BoxDaCo = "BOXDACO";               // Mã hộp đã tồn tại
        public const string ThuDaCo = "THUDACO";               // Mã thùng đã tồn tại
        public const string SpKhongCo = "SPKHONGCO";           // Mã sản phẩm không tồn tại
        public const string DlKhongCo = "DLKHONGCO";           // Mã đại lý không tồn tại
        public const string TrungMa = "TRUNGMA";               // Trùng mã trong lô quét
        public const string QuetSaiThuTu = "QUETSAITHUTU";     // Quét sai thứ tự quy định
        public const string SeriDaMap = "SERIDAMAP";           // Serial đã ghép thùng/hộp
        public const string SeriDaBan = "SERIDABAN";           // Serial đã xuất bán
        public const string ThuKhongCo = "THUKHONGCO";         // Mã thùng không có trong kho
        public const string BoxKhongCo = "BOXKHONGCO";         // Mã hộp không có trong kho
        public const string InvalidKhoDC = "KHODCKHONGHOPLE";  // Kho điều chuyển không hợp lệ
        public const string QuetThieu = "QUETTHIEU";           // Quét thiếu dữ liệu
    }

    public const string DefaultInvCode = "HUNGYEN";
    public const string DefaultDlCode = "HUNGYEN";
    public const string DefaultPmType = "SV";
    public const string PrefixSerial = "http://pms.viglacera.vn/pi?qr=";
    public const string PrefixBox = "http://pms.viglacera.vn/BOX?QR=";
    public const string PrefixBoxNew = "http://pms.viglacera.vn/pi?qr=BOX1000";
    public const string PrefixCask = "THU|VGC";
}

/// <summary>Danh mục sản phẩm / vật tư — port 1:1 bảng Mst_Part.</summary>
[Table("Mst_Part")]
public class MstPart : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string PartBarCode { get; set; } = "";         // Mã vạch sản phẩm
    public string PartName { get; set; } = "";            // Tên sản phẩm
    public string PartNameFS { get; set; } = "";          // Tên tiếng Anh
    public string? PartDesc { get; set; }                 // Mô tả
    public string PartType { get; set; } = "";            // Mã loại vật tư / sản phẩm
    public string PartTypeName { get; set; } = "";        // Tên loại vật tư
    public string PMType { get; set; } = "";              // Mã nhóm vật liệu (SV, SU, ...)
    public string BrandCode { get; set; } = "";           // Mã thương hiệu
    public string PartUnitCodeStd { get; set; } = "CAI";  // Đơn vị tính chuẩn
    public string PartUnitCodeDefault { get; set; } = "CAI"; // Đơn vị tính mặc định
    public double QtyMaxSt { get; set; }                  // Tồn tối đa
    public double QtyMinSt { get; set; }                  // Tồn tối thiểu
    public double QtyEffSt { get; set; }                  // Tồn định mức
    public double UPIn { get; set; }                      // Đơn giá nhập
    public double UPOut { get; set; }                     // Đơn giá xuất
    public double QtyEffMonth { get; set; }               // Thời hạn sử dụng (tháng)
    public string? PartOrigin { get; set; }               // Nguồn gốc xuất xứ
    public string? PartStyle { get; set; }                // Quy cách
    public string FlagInputLot { get; set; } = "0";       // Cờ quản lý lô
    public string FlagInputSerial { get; set; } = "1";    // Cờ quản lý serial
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? WarrantyType { get; set; }             // Loại bảo hành (A10, A20, A30, A40)
    public string? LogLUDTime { get; set; }               // Thời gian cập nhật log
    public string? LogLUBy { get; set; }                  // Người cập nhật log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục đại lý — port 1:1 bảng Mst_Agent.</summary>
[Table("Mst_Agent")]
public class MstAgent : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string AgentCode { get; set; } = "";           // Mã đại lý
    public string ProvinceCode { get; set; } = "";        // Mã tỉnh/thành
    public string DistrictCode { get; set; } = "";        // Mã quận/huyện
    public string AgentName { get; set; } = "";           // Tên đại lý
    public string? AgentAddress { get; set; }             // Địa chỉ đại lý
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian cập nhật log
    public string? LogLUBy { get; set; }                  // Người cập nhật log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Từ điển mã lỗi ghép tem/thùng/hộp — port 1:1 bảng Inv_ErrMapInInventory.</summary>
[Table("Inv_ErrMapInInventory")]
public class InvErrMapInInventory : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Tên/mô tả lỗi
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian cập nhật log
    public string? LogLUBy { get; set; }                  // Người cập nhật log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Kho sinh số serial & mã bí mật — port 1:1 bảng Inv_InventorySecret.</summary>
[Table("Inv_InventorySecret")]
public class InvInventorySecret : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string SecretNo { get; set; } = "";            // Mã bí mật xác thực
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian cập nhật log
    public string? LogLUBy { get; set; }                  // Người cập nhật log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>
/// Tồn kho chi tiết theo Serial — port 1:1 bảng Inv_InventoryBalanceSerial (đủ 45 cột nghiệp vụ + CreateDTime/UpdateDTime).
/// </summary>
[Table("Inv_InventoryBalanceSerial")]
public class InvInventoryBalanceSerial : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvCode { get; set; } = "";             // Mã kho hiện tại
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo { get; set; } = "";            // Số serial (khóa nghiệp vụ)
    public string PMType { get; set; } = "";              // Nhóm vật liệu sản phẩm
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế trên tem
    public string DLCode { get; set; } = "";              // Mã đơn vị / nhà máy
    public string? PartLotNo { get; set; }                // Số lô sản xuất
    public string? BoxNo { get; set; }                    // Mã hộp (Sen vòi)
    public string? CanNo { get; set; }                    // Mã thùng
    public string? AgentCode { get; set; }                // Mã đại lý nhận hàng
    public string? SecretNo { get; set; }                 // Mã bí mật
    public string? WarrantyDateStart { get; set; }        // Ngày bắt đầu bảo hành
    public string? PackageDate { get; set; }              // Ngày đóng gói
    public string? ProductionDate { get; set; }           // Ngày sản xuất
    public string? UserBox { get; set; }                  // Người đóng hộp
    public string? UserCan { get; set; }                  // Người đóng thùng
    public string? UserKCS { get; set; }                  // Nhân viên KCS
    public string? UserCheckPart { get; set; }            // Người kiểm tra sản phẩm
    public string BlockStatus { get; set; } = "0";        // Trạng thái khóa (0/S/U)
    public string FlagNG { get; set; } = "0";             // Cờ hàng lỗi NG
    public string FlagMap { get; set; } = "0";            // Cờ map (1: chưa map, 0: đã map)
    public string FlagUI { get; set; } = "1";             // Cờ hiển thị giao diện
    public string FlagSales { get; set; } = "0";          // Cờ bán hàng (1: đã bán, 0: chưa bán)
    public string FlagBox { get; set; } = "0";            // Cờ đóng hộp (1: đã ghép hộp, 0: chưa)
    public string FlagCan { get; set; } = "0";            // Cờ đóng thùng (1: đã ghép thùng, 0: chưa)
    public string? FormInType { get; set; }               // Loại phiếu nhập (AUTO / MANUAL)
    public string? IF_InvInFGNo { get; set; }             // Số phiếu nhập kho thành phẩm
    public string? FormOutType { get; set; }              // Loại phiếu xuất (MAVACH / KHONGMAVACH)
    public string? IF_InvOutFGNo { get; set; }            // Số phiếu xuất kho thành phẩm
    public string? LUDTime { get; set; }                  // Thời gian cập nhật cuối
    public string? LUBy { get; set; }                     // Người cập nhật cuối
    public string? CreateDTimeSv { get; set; }            // Thời gian tạo trên server
    public string? CreateBySv { get; set; }               // Người tạo trên server
    public string? InvDTime { get; set; }                 // Thời gian nhập kho
    public string? InvBy { get; set; }                    // Người nhập kho
    public string? BoxDTime { get; set; }                 // Thời gian đóng hộp
    public string? BoxBy { get; set; }                    // Người thao tác đóng hộp
    public string? CanDTime { get; set; }                 // Thời gian đóng thùng
    public string? CanBy { get; set; }                    // Người thao tác đóng thùng
    public string? OutDTime { get; set; }                 // Thời gian xuất kho
    public string? OutBy { get; set; }                    // Người xuất kho
    public string? RefNo_Type { get; set; }               // Loại chứng từ tham chiếu
    public string? RefNo_PK { get; set; }                 // Khóa chứng từ tham chiếu
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người cập nhật
    public string? OriginalInvCode { get; set; }          // Mã kho gốc ban đầu
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo bản ghi
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật bản ghi
}

/// <summary>Phiếu nhập kho thành phẩm — port 1:1 bảng InvF_InventoryInFG.</summary>
[Table("InvF_InventoryInFG")]
public class InvFInventoryInFG : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvInFGNo { get; set; } = "";        // Số phiếu nhập kho thành phẩm
    public string FormInType { get; set; } = "MANUAL";    // Hình thức nhập (MANUAL / AUTO)
    public string InvInType { get; set; } = "FG";         // Loại nhập kho
    public string DLCode { get; set; } = "";              // Mã đơn vị
    public string InvCode { get; set; } = "";             // Mã kho
    public string PMType { get; set; } = "";              // Nhóm vật liệu
    public string CreateDTimeSv { get; set; } = "";       // Thời gian tạo (yyyy-MM-dd HH:mm:ss)
    public string? CreateBySv { get; set; }               // Người tạo
    public string? LUDTime { get; set; }                  // Thời gian cập nhật
    public string? LUBy { get; set; }                     // Người cập nhật
    public string? ApprDTime { get; set; }                // Thời gian duyệt
    public string? ApprBy { get; set; }                   // Người duyệt
    public string IF_InvInFGStatus { get; set; } = "APPROVE"; // Trạng thái phiếu (PENDING/APPROVE/CANCEL)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Chi tiết phiếu nhập kho thành phẩm — port 1:1 bảng InvF_InventoryInFGDtl.</summary>
[Table("InvF_InventoryInFGDtl")]
public class InvFInventoryInFGDtl : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvInFGNo { get; set; } = "";        // Số phiếu nhập
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public double Qty { get; set; }                       // Số lượng nhập
    public string? ProductionDate { get; set; }           // Ngày sản xuất
    public string IF_InvInFGStatusDtl { get; set; } = "APPROVE"; // Trạng thái dòng chi tiết
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Phiếu xuất kho thành phẩm — port 1:1 bảng InvF_InventoryOutFG.</summary>
[Table("InvF_InventoryOutFG")]
public class InvFInventoryOutFG : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvOutFGNo { get; set; } = "";       // Số phiếu xuất kho thành phẩm
    public string FormOutType { get; set; } = "MAVACH";   // Hình thức xuất (MAVACH / KHONGMAVACH)
    public string InvOutType { get; set; } = "FG";        // Loại xuất kho
    public string InvCode { get; set; } = "";             // Mã kho xuất
    public string DLCode { get; set; } = "";              // Mã đơn vị
    public string PMType { get; set; } = "";              // Nhóm vật liệu
    public string CreateDTimeSv { get; set; } = "";       // Thời gian tạo (yyyy-MM-dd HH:mm:ss)
    public string? CreateBySv { get; set; }               // Người tạo
    public string? ApprDTime { get; set; }                // Thời gian duyệt
    public string? ApprBy { get; set; }                   // Người duyệt
    public string? LUDTime { get; set; }                  // Thời gian cập nhật
    public string? LUBy { get; set; }                     // Người cập nhật
    public string IF_InvOutFGStatus { get; set; } = "APPROVE"; // Trạng thái phiếu (PENDING/APPROVE/CANCEL)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Chi tiết phiếu xuất kho thành phẩm — port 1:1 bảng InvF_InventoryOutFGDtl.</summary>
[Table("InvF_InventoryOutFGDtl")]
public class InvFInventoryOutFGDtl : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvOutFGNo { get; set; } = "";       // Số phiếu xuất
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public double Qty { get; set; }                       // Số lượng xuất
    public string IF_InvOutFGStatusDtl { get; set; } = "APPROVE"; // Trạng thái dòng chi tiết
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Tồn kho chốt tháng chi tiết — port 1:1 bảng Inv_InventoryBalanceMonthDtl (nguồn báo cáo Rpt_InventoryBalanceMonth).</summary>
[Table("Inv_InventoryBalanceMonthDtl")]
public class InvInventoryBalanceMonthDtl : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvBalMonth { get; set; } = "";         // Kỳ chốt tồn (yyyy-MM-01)
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã vật tư / sản phẩm
    public double QtyInvBegin { get; set; }               // Tồn đầu kỳ
    public double QtyIn { get; set; }                     // Số lượng nhập trong kỳ
    public double QtyOut { get; set; }                    // Số lượng xuất trong kỳ
    public double QtyInvEnd { get; set; }                 // Tồn cuối kỳ (= Đầu + Nhập - Xuất)
    public string? LUDTime { get; set; }                  // Thời gian cập nhật
    public string? LUBy { get; set; }                     // Người cập nhật
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo
    public string? CreateBy { get; set; }                 // Người tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Nhật ký thay thế mã thùng / mã hộp KCS — hỗ trợ màn CanBoxReplace.cshtml.</summary>
[Table("Inv_CanBoxReplaceLog")]
public class InvCanBoxReplaceLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string DTimeImport { get; set; } = "";         // Mốc thời gian đợt import (yyyyMMdd.HHmmss.fff)
    public string ReplaceType { get; set; } = "CAN";      // Loại thay thế: CAN (Thùng) hoặc BOX (Hộp)
    public string CodeCurr { get; set; } = "";            // Mã thùng/hộp hiện tại (CanNo_Curr / BoxNo_Curr)
    public string CodeNew { get; set; } = "";             // Mã thùng/hộp thay thế (CanNo / BoxNo)
    public int AffectedSerialCount { get; set; }          // Số tem serial được cập nhật
    public string InputStatus { get; set; } = "1";        // Trạng thái đầu vào (1 hợp lệ / 0 lỗi)
    public string? ErrMapCode { get; set; }               // Mã lỗi nếu có
    public string? ErrMapName { get; set; }               // Tên lỗi nếu có
    public string? ReplacedBy { get; set; }               // Người thực hiện KCS
    public DateTime ReplacedAt { get; set; } = DateTime.Now; // Thời điểm thay thế
}

// ============================================================================
// DTO BÁO CÁO & MÀN HÌNH QUÉT (PORT 1:1 TỪ CANONICAL MODELS)
// ============================================================================

/// <summary>Dòng báo cáo xuất kho tổng hợp — port 1:1 RptInvFInventoryOutFGSum.cs.</summary>
public class RptInvFInventoryOutFGSumRow
{
    public string InvCode { get; set; } = "";             // Mã kho
    public string DLCode { get; set; } = "";              // Mã đơn vị
    public string AgentCode { get; set; } = "";           // Mã đại lý
    public string AgentName { get; set; } = "";           // Tên đại lý
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string PartName { get; set; } = "";            // Tên sản phẩm
    public double TotalQtyOut { get; set; }               // Tổng số lượng xuất
    public string? CreateDTimeSvFrom { get; set; }        // Ngày tạo từ
    public string? CreateDTimeSvTo { get; set; }          // Ngày tạo đến
}

/// <summary>Dòng báo cáo nhập kho tổng hợp — port 1:1 RptInvFInventoryInFGSum.cs.</summary>
public class RptInvFInventoryInFGSumRow
{
    public string InvCode { get; set; } = "";             // Mã kho
    public string DLCode { get; set; } = "";              // Mã đơn vị
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string PartName { get; set; } = "";            // Tên sản phẩm
    public double TotalQtyIn { get; set; }                // Tổng số lượng nhập
    public string? CreateDTimeSvFrom { get; set; }        // Thời gian tạo từ
    public string? CreateDTimeSvTo { get; set; }          // Thời gian tạo đến
}

/// <summary>Dòng báo cáo xuất - nhập - tồn theo tháng — port 1:1 RptInventoryBalanceMonth.cs.</summary>
public class RptInventoryBalanceMonthRow
{
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã vật tư
    public string PartName { get; set; } = "";            // Tên vật tư
    public string PartType { get; set; } = "";            // Mã loại vật tư
    public string PartTypeName { get; set; } = "";        // Tên loại vật tư
    public double TotalQtyInvBegin { get; set; }          // Tồn đầu kỳ
    public double TotalQtyIn { get; set; }                // Số lượng nhập
    public double TotalQtyOut { get; set; }               // Số lượng xuất
    public double TotalQtyInvEnd { get; set; }            // Tồn cuối kỳ
    public string? StrInvBalMonthFrom { get; set; }       // Từ kỳ (yyyy-MM-01)
    public string? StrInvBalMonthTo { get; set; }         // Đến kỳ (yyyy-MM-01)
}

/// <summary>Dòng lưới ghép Serial - SP - Hộp - Thùng — port 1:1 InvInvBalSerialMapSerialPartBoxCan.cs.</summary>
public class SerialNoPartBoxCanRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string BoxNo { get; set; } = "";               // Mã hộp
    public string CanNo { get; set; } = "";               // Mã thùng
    public string UserBox { get; set; } = "";             // Người đóng hộp
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>Dòng thùng hiện tại / thay thế — port 1:1 InvInventoryCanCurrent & InvInventoryCanReplace.</summary>
public class CanReplaceItem
{
    public int Idx { get; set; }
    public string CanNo { get; set; } = "";               // Mã thùng (mới khi ở bảng thay thế)
    public string CanNo_Curr { get; set; } = "";          // Mã thùng hiện tại
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Tên lỗi
}

/// <summary>Dòng hộp hiện tại / thay thế — port 1:1 InvInventoryBoxCurrent & InvInventoryBoxReplace.</summary>
public class BoxReplaceItem
{
    public int Idx { get; set; }
    public string BoxNo { get; set; } = "";               // Mã hộp (mới khi ở bảng thay thế)
    public string BoxNo_Curr { get; set; } = "";          // Mã hộp hiện tại
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Tên lỗi
}

/// <summary>Model tổng hợp màn hình thay thế mã thùng / mã hộp — port 1:1 InvInvCanBoxReplaceCalc.cs.</summary>
public class CanBoxReplaceCalcVm
{
    public string DTimeImport { get; set; } = "";
    public bool IsSenVoi { get; set; } = true;
    public bool IsDataError { get; set; }
    public List<string> ListDuLieuMayQuet { get; set; } = [];
    public List<CanReplaceItem> LstInvInventoryCanCurrents { get; set; } = [];
    public List<CanReplaceItem> LstInvInventoryCanReplaces { get; set; } = [];
    public List<BoxReplaceItem> LstInvInventoryBoxCurrents { get; set; } = [];
    public List<BoxReplaceItem> LstInvInventoryBoxReplaces { get; set; } = [];
}
