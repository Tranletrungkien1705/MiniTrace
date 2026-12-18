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
    public string FlagRecall { get; set; } = "0";        // Cờ thu hồi / cảnh báo sản phẩm (1: thu hồi, 0: bình thường)
    public string? RecallReason { get; set; }             // Lý do thu hồi / cảnh báo
    public DateTime? RecalledAt { get; set; }             // Thời điểm phát lệnh thu hồi
    public string? RecalledBy { get; set; }               // Người phát lệnh thu hồi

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
        public const string ThuLoi = "THULOI";                 // Mã thùng không đúng định dạng (THU/VGC)
    }

    public const string DefaultInvCode = "HUNGYEN";
    public const string InvCodeDC = "HUNGYEN";                 // Kho đích điều chuyển chuẩn (AppSettings["InvCodeDC"])
    public const string DefaultDlCode = "HUNGYEN";
    public const string DefaultPmType = "SV";
    public const string PrefixSerial = "http://pms.viglacera.vn/pi?qr=";
    public const string PrefixBox = "http://pms.viglacera.vn/BOX?QR=";
    public const string PrefixBoxNew = "http://pms.viglacera.vn/pi?qr=BOX1000";
    public const string PrefixCask = "THU|VGC";

    /// <summary>Trạng thái tem khuyến mãi — port 1:1 Client_PrizeStampStatus (Const.Client.cs).</summary>
    public static class ClientPrizeStampStatus
    {
        public const string Zero0 = "ZERO.0";
        public const string Zero1 = "ZERO.1";
        public const string NotIn = "NOTIN";
        public const string Ok = "OK";
        public const string Failed = "FAILED";
        public const string Success = "SUCCESS";
    }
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
    public string? FilePath { get; set; }                 // Đường dẫn file đính kèm (MstPart.cs:80)
    public string? ImagePath { get; set; }                // Đường dẫn hình ảnh sản phẩm (MstPart.cs:83)
    public double QtyEffMonth { get; set; }               // Thời hạn sử dụng (tháng)
    public string? PartOrigin { get; set; }               // Nguồn gốc xuất xứ
    public string? PartComponents { get; set; }           // Thành phần sản phẩm (MstPart.cs:94)
    public string? InstructionForUse { get; set; }        // Hướng dẫn sử dụng (MstPart.cs:97)
    public string? PartStorage { get; set; }              // Hướng dẫn bảo quản (MstPart.cs:100)
    public string? UrlMnfSequence { get; set; }           // Link quy trình sản xuất (MstPart.cs:103)
    public string? MnfStandard { get; set; }              // Tiêu chuẩn sản xuất (MstPart.cs:106)
    public string? PartStyle { get; set; }                // Quy cách
    public string? PartIntroduction { get; set; }         // Giới thiệu sản phẩm (MstPart.cs:112)
    public string FlagBOM { get; set; } = "0";            // Cờ định mức BOM (MstPart.cs:115)
    public string FlagVirtual { get; set; } = "0";        // Cờ vật tư ảo (MstPart.cs:118)
    public string FlagInputLot { get; set; } = "0";       // Cờ quản lý lô
    public string FlagInputSerial { get; set; } = "1";    // Cờ quản lý serial
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? RemarkForEffUsed { get; set; }         // Ghi chú thời hạn sử dụng (MstPart.cs:142)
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
    public string FlagRecall { get; set; } = "0";        // Cờ thu hồi / cảnh báo (1: thu hồi, 0: bình thường)
    public string? RecallReason { get; set; }             // Lý do thu hồi / cảnh báo
    public string? RecalledAt { get; set; }               // Thời điểm phát lệnh thu hồi
    public string? RecalledBy { get; set; }               // Người phát lệnh thu hồi
    public string FlagPallet { get; set; } = "0";        // Cờ gán Pallet GS1 SSCC-18 (1/0)
    public string? PalletSSCC { get; set; }               // Mã GS1 SSCC-18 của Pallet
    public string? PalletDTime { get; set; }              // Thời gian đóng Pallet
    public string? PalletBy { get; set; }                 // Người thao tác đóng Pallet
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
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo phiếu
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật phiếu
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
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo dòng
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật dòng
}

/// <summary>Chi tiết serial phiếu nhập kho thành phẩm — port 1:1 bảng InvF_InventoryInFGInstSerial.</summary>
[Table("InvF_InventoryInFGInstSerial")]
public class InvFInventoryInFGInstSerial : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvInFGNo { get; set; } = "";        // Số phiếu nhập
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo { get; set; } = "";            // Số serial
    public string IF_InvInFGISStatus { get; set; } = "APPROVE"; // Trạng thái dòng serial
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật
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
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo phiếu
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật phiếu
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
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo dòng
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật dòng
}

/// <summary>Chi tiết serial phiếu xuất kho thành phẩm — port 1:1 bảng InvF_InventoryOutFGInstSerial.</summary>
[Table("InvF_InventoryOutFGInstSerial")]
public class InvFInventoryOutFGInstSerial : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string IF_InvOutFGNo { get; set; } = "";       // Số phiếu xuất
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo { get; set; } = "";            // Số serial
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string IF_InvOutFGISStatus { get; set; } = "APPROVE"; // Trạng thái dòng serial
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật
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

/// <summary>Tồn kho hiện tại theo kho &amp; sản phẩm — port 1:1 bảng Inv_InventoryBalance (15 cột nghiệp vụ + CreateDTime/UpdateDTime).</summary>
[Table("Inv_InventoryBalance")]
public class InvInventoryBalance : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvCode { get; set; } = "";             // Mã kho (khóa chính nghiệp vụ)
    public string PartCode { get; set; } = "";            // Mã sản phẩm (khóa chính nghiệp vụ)
    public double QtyTotalOK { get; set; }                // Tổng số lượng tồn OK
    public double QtyBlockOK { get; set; }                // Số lượng OK bị khóa
    public double QtyAvailOK { get; set; }                // Số lượng OK khả dụng
    public double QtyTotalNG { get; set; }                // Tổng số lượng hàng lỗi NG
    public double QtyBlockNG { get; set; }                // Số lượng NG bị khóa
    public double QtyAvailNG { get; set; }                // Số lượng NG khả dụng
    public double QtyPlanTotal { get; set; }              // Tổng số lượng tồn kế hoạch (hiển thị RptInvBalanceSerial)
    public double QtyPlanBlock { get; set; }              // Số lượng tồn kế hoạch bị khóa
    public double QtyPlanAvail { get; set; }              // Số lượng tồn kế hoạch khả dụng
    public string? LogLUDTime { get; set; }               // Thời gian ghi log cập nhật
    public string? LogLUBy { get; set; }                  // Người ghi log cập nhật
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người cập nhật
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Thời điểm tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Thời điểm cập nhật
}

/// <summary>Danh mục kho — port 1:1 bảng Mst_Inventory (18 cột nghiệp vụ).</summary>
[Table("Mst_Inventory")]
public class MstInventory : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvCode { get; set; } = "";             // Mã kho (khóa nghiệp vụ)
    public string InvCodeParent { get; set; } = "";       // Mã kho cha
    public string? InvBUCode { get; set; }                // Mã đơn vị kinh doanh
    public string? InvBUPattern { get; set; }             // Mẫu phân cấp đơn vị
    public double InvLevel { get; set; }                  // Cấp kho
    public string InvLevelType { get; set; } = "ROOT";    // Loại cấp kho (ROOT/FACTORY/SHELF)
    public string InvType { get; set; } = "FG";           // Loại kho (FG/RAW)
    public string InvName { get; set; } = "";             // Tên kho
    public string? InvAddress { get; set; }               // Địa chỉ kho
    public string? InvContactName { get; set; }           // Người liên hệ kho
    public string? InvContactPhone { get; set; }          // Điện thoại liên hệ
    public string? InvContactEmail { get; set; }          // Email liên hệ
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? Remark { get; set; }                   // Ghi chú
    public DateTime LogLUDTime { get; set; } = DateTime.Now; // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người cập nhật
}

/// <summary>Kho sinh mã hộp Sen vòi — port 1:1 bảng Inv_InventoryBox (7 cột nghiệp vụ).</summary>
[Table("Inv_InventoryBox")]
public class InvInventoryBox : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BoxNo { get; set; } = "";               // Mã hộp
    public string? SecretNo { get; set; }                 // Mã bí mật hộp
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người cập nhật
}

/// <summary>Danh sách mã thùng ngoại lệ đại lý chuyển (cho phép xuất tiếp serial chưa bán) — port 1:1 bảng Inv_InventoryCanDlc (3 cột nghiệp vụ).</summary>
[Table("Inv_InventoryCanDlc")]
public class InvInventoryCanDlc : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string CanNo { get; set; } = "";               // Mã thùng ngoại lệ
    public DateTime LogLUDTime { get; set; } = DateTime.Now; // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
}

/// <summary>Sổ cái phát sinh nhập/xuất tồn kho — port 1:1 bảng Inv_InventoryTransaction (24 cột nghiệp vụ, nguồn tính RptInvInventoryBalanceMonth).</summary>
[Table("Inv_InventoryTransaction")]
public class InvInventoryTransaction : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string AutoId { get; set; } = "";              // Mã tự sinh giao dịch
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public double QtyChTotalOK { get; set; }              // Biến động tổng OK
    public double QtyChBlockOK { get; set; }              // Biến động khóa OK
    public double QtyChTotalNG { get; set; }              // Biến động tổng NG
    public double QtyChBlockNG { get; set; }              // Biến động khóa NG
    public double QtyPlanChTotal { get; set; }            // Biến động tồn kế hoạch (>0 nhập, <0 xuất)
    public double QtyPlanChBlock { get; set; }            // Biến động khóa kế hoạch
    public string? Remark { get; set; }                   // Ghi chú giao dịch
    public string CreateDTimeSv { get; set; } = "";       // Thời gian phát sinh (yyyy-MM-dd HH:mm:ss)
    public string? CreateBySv { get; set; }               // Người tạo giao dịch
    public string? FunctionName { get; set; }             // Tên hàm nghiệp vụ phát sinh
    public string? RefType { get; set; }                  // Loại chứng từ tham chiếu
    public string? RefCode00 { get; set; }                // Mã chứng từ tham chiếu 00
    public string? RefCode01 { get; set; }                // Mã chứng từ tham chiếu 01
    public string? RefCode02 { get; set; }                // Mã chứng từ tham chiếu 02
    public string? RefCode03 { get; set; }                // Mã chứng từ tham chiếu 03
    public string? RefCode04 { get; set; }                // Mã chứng từ tham chiếu 04
    public string? RefCode05 { get; set; }                // Mã chứng từ tham chiếu 05
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người cập nhật
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày cập nhật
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

/// <summary>Dòng báo cáo tồn kho hiện tại — port 1:1 RptInvBalanceSerial.cshtml (Inv_InventoryBalance + Mst_Part).</summary>
public class RptInvBalanceSerialRow
{
    public string InvCode { get; set; } = "";             // Mã kho
    public string InvName { get; set; } = "";             // Tên kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string PartName { get; set; } = "";            // Tên sản phẩm
    public string PartType { get; set; } = "";            // Loại sản phẩm
    public double QtyTotalOK { get; set; }                // Tổng OK
    public double QtyBlockOK { get; set; }                // Khóa OK
    public double QtyAvailOK { get; set; }                // Khả dụng OK
    public double QtyTotalNG { get; set; }                // Tổng NG
    public double QtyBlockNG { get; set; }                // Khóa NG
    public double QtyAvailNG { get; set; }                // Khả dụng NG
    public double QtyPlanTotal { get; set; }              // Số lượng tồn (cột chính trên RptInvBalanceSerial)
    public double QtyPlanBlock { get; set; }              // Tồn khóa kế hoạch
    public double QtyPlanAvail { get; set; }              // Tồn khả dụng kế hoạch
    public DateTime CreateDTime { get; set; }             // Ngày tạo
    public DateTime UpdateDTime { get; set; }             // Ngày cập nhật
}

/// <summary>Dòng lưới ghép Mã hộp - Mã thùng — port 1:1 InvInvBalSerialMapBoxCan.cs (BoxNoCanNo.cshtml).</summary>
public class BoxNoCanNoRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string BoxNo { get; set; } = "";               // Mã hộp
    public string CanNo { get; set; } = "";               // Mã thùng
    public string PartCode { get; set; } = "";            // Mã sản phẩm (tự lấy từ serial trong hộp)
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>Chi tiết serial thuộc thùng/hộp khi xuất kho / điều chuyển — port 1:1 InvInvBalSerialOutInvDtl.cs.</summary>
public class OutInvSerialDtlRow
{
    public int Idx { get; set; }                          // Thứ tự
    public string InvCode { get; set; } = "";             // Mã kho đích / kho xuất
    public string OriginalInvCode { get; set; } = "";     // Mã kho gốc (dùng cho xuất điều chuyển DC)
    public string BoxNo { get; set; } = "";               // Mã hộp
    public string CanNo { get; set; } = "";               // Mã thùng
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string AgentCode { get; set; } = "";           // Mã đại lý
}

/// <summary>Dòng lưới xuất kho Sứ / Sen vòi / Điều chuyển — port 1:1 InvInvBalSerialOutInv.cs (CanNoAgentCode*.cshtml).</summary>
public class OutInvRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string CanNo { get; set; } = "";               // Mã thùng
    public string BoxNo { get; set; } = "";               // Mã hộp (dùng cho Sen vòi SV)
    public string AgentCode { get; set; } = "";           // Mã đại lý (Sứ / Sen vòi)
    public string InvCode { get; set; } = "";             // Mã kho điều chuyển đến (DC)
    public string OriginalInvCode { get; set; } = "";     // Mã kho nguồn (DC)
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
    public List<OutInvSerialDtlRow> LstInvInvBalSerialOutInvDtls { get; set; } = [];
}

/// <summary>Dòng lưới ghép Serial - Hộp - Sản phẩm — port 1:1 InvInvBalSerialMapSerialBoxPart.cs (SerialNoBoxPartCode.cshtml).</summary>
public class SerialNoBoxPartRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string BoxNo { get; set; } = "";               // Mã hộp
    public string UserBox { get; set; } = "";             // Người đóng hộp
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>Dòng lưới ghép Serial - Thùng - Sản phẩm — port 1:1 InvInvBalSerialMapSerialCanPart.cs (SerialNoCanNoPartCode.cshtml).</summary>
public class SerialNoCanPartRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string CanNo { get; set; } = "";               // Mã thùng
    public string UserCan { get; set; } = "";             // Người đóng thùng
    public string UserKCS { get; set; } = "";             // Nhân viên KCS
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>Thông tin hiển thị phiếu nhập kho thành phẩm — port 1:1 InvFInventoryInFGUI.</summary>
public class InvFInventoryInFGVm
{
    public InvFInventoryInFG Header { get; set; } = new();
    public List<InvFInventoryInFGDtlRowVm> Details { get; set; } = [];
}

public class InvFInventoryInFGDtlRowVm
{
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public double Qty { get; set; }
    public string ProductionDate { get; set; } = "";
}

/// <summary>Thông tin hiển thị duyệt phiếu xuất kho thành phẩm — port 1:1 InvFInventoryOutFGUI.</summary>
public class InvFInventoryOutFGVm
{
    public InvFInventoryOutFG Header { get; set; } = new();
    public List<InvFInventoryOutFGDtlRowVm> Details { get; set; } = [];
}

public class InvFInventoryOutFGDtlRowVm
{
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public double Qty { get; set; }
    public string StatusDtl { get; set; } = "";
}

/// <summary>DTO cập nhật từng phần chi tiết phiếu nhập kho (dùng decimal? để không wipe cột khi partial PUT).</summary>
public class PartialInvInFGDtlReq
{
    public string PartCode { get; set; } = "";
    public decimal? Qty { get; set; }
    public string? ProductionDate { get; set; }
}

/// <summary>Dòng lưới ghép Serial No - Mã thùng bộ — port 1:1 InvInvBalSerialMapSerialCan.cs (SerialNoCanNo.cshtml).</summary>
public class SerialNoCanNoRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string CanNo { get; set; } = "";               // Mã thùng
    public string UserCan { get; set; } = "";             // Người đóng thùng
    public string UserKCS { get; set; } = "";             // Nhân viên KCS
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>Dòng lưới ghép Serial No - Mã sản phẩm bộ — port 1:1 InvInvBalSerialMapSerialPart.cs (SerialNoPartCode.cshtml).</summary>
public class SerialNoPartCodeRow
{
    public int Idx { get; set; }                          // Thứ tự dòng
    public string InvCode { get; set; } = "";             // Mã kho
    public string PartCode { get; set; } = "";            // Mã sản phẩm
    public string SerialNo_Actual { get; set; } = "";     // Số serial thực tế
    public string InputStatus { get; set; } = "1";        // 1: hợp lệ, 0: lỗi
    public string Status { get; set; } = "1";             // 1: đúng, 0: sai
    public string ErrMapCode { get; set; } = "";          // Mã lỗi
    public string ErrMapName { get; set; } = "";          // Mô tả lỗi
}

/// <summary>DTO cập nhật từng phần chi tiết phiếu xuất kho không mã vạch (dùng decimal? để không wipe cột khi partial PUT).</summary>
public class PartialInvOutFGDtlReq
{
    public string PartCode { get; set; } = "";
    public decimal? Qty { get; set; }
}

// ============================================================================
// WAVE 5 — PORT 1:1 DANH MỤC Mst_Dealer & BẢNG TRA CỨU Mst_Part (iNOS.InBrand)
// ============================================================================

/// <summary>Danh mục đơn vị / đại lý nội bộ — port 1:1 bảng Mst_Dealer (16 cột nguồn).</summary>
[Table("Mst_Dealer")]
public class MstDealer : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string DLCode { get; set; } = "";              // Mã đơn vị (khóa nghiệp vụ)
    public string? DLCodeParent { get; set; }             // Mã đơn vị cha
    public string? DLBUCode { get; set; }                 // Mã đơn vị kinh doanh (BU)
    public string? DLBUPattern { get; set; }              // Đường dẫn phân cấp BU
    public double DLLevel { get; set; }                   // Cấp phân cấp đơn vị
    public string? InvCode { get; set; }                  // Kho của đơn vị
    public string DLName { get; set; } = "";              // Tên đơn vị
    public string? PMType { get; set; }                   // Nhóm sản phẩm
    public string FlagRoot { get; set; } = "0";           // Cờ đơn vị gốc (1/0)
    public string? SkycicSiteID { get; set; }             // Mã site Skycic
    public string? Remark { get; set; }                   // Ghi chú
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log cập nhật
    public string? LogLUBy { get; set; }                  // Người ghi log cập nhật
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục loại sản phẩm — port 1:1 bảng Mst_PartType (7 cột nguồn).</summary>
[Table("Mst_PartType")]
public class MstPartType : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartType { get; set; } = "";            // Mã loại sản phẩm
    public string PartTypeName { get; set; } = "";        // Tên loại sản phẩm
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục đơn vị tính — port 1:1 bảng Mst_PartUnit (8 cột nguồn).</summary>
[Table("Mst_PartUnit")]
public class MstPartUnit : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartUnitCode { get; set; } = "";        // Mã đơn vị tính
    public string PartUnitName { get; set; } = "";        // Tên đơn vị tính
    public string FlagUnitStd { get; set; } = "1";        // Cờ đơn vị chuẩn (1/0)
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục nhóm vật liệu — port 1:1 bảng Mst_PartMaterialType (7 cột nguồn).</summary>
[Table("Mst_PartMaterialType")]
public class MstPartMaterialType : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PMType { get; set; } = "";              // Mã nhóm vật liệu
    public string PMTypeName { get; set; } = "";          // Tên nhóm vật liệu
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục thương hiệu — port 1:1 bảng Mst_Brand (7 cột nguồn).</summary>
[Table("Mst_Brand")]
public class MstBrand : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BrandCode { get; set; } = "";           // Mã thương hiệu
    public string BrandName { get; set; } = "";           // Tên thương hiệu
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục loại bảo hành sản phẩm — port 1:1 bảng Mst_PartWarrantyType (11 cột nguồn).</summary>
[Table("Mst_PartWarrantyType")]
public class MstPartWarrantyType : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string? TenantId { get; set; }                 // Mã tenant nguồn
    public string WarrantyType { get; set; } = "";        // Mã loại bảo hành
    public string WarrantyName { get; set; } = "";        // Tên loại bảo hành
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public DateTime CreateDTime { get; set; } = DateTime.Now; // Ngày tạo
    public string? CreateBy { get; set; }                 // Người tạo
    public DateTime UpdateDTime { get; set; } = DateTime.Now; // Ngày sửa
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Kết quả phân trang danh mục Wave 5.</summary>
public class PagedCatalogResult<T>
{
    public List<T> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int TotalAll { get; set; }
    public int TotalActive { get; set; }
    public int TotalInactive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
}

/// <summary>DTO tạo/cập nhật Mst_Part (dùng nullable cho partial PUT chống wipe cột).</summary>
public class MstPartSaveReq
{
    public string? PartCode { get; set; }
    public string? PartBarCode { get; set; }
    public string? PartName { get; set; }
    public string? PartNameFS { get; set; }
    public string? PartDesc { get; set; }
    public string? PartType { get; set; }
    public string? PartTypeName { get; set; }
    public string? PMType { get; set; }
    public string? BrandCode { get; set; }
    public string? PartUnitCodeStd { get; set; }
    public string? PartUnitCodeDefault { get; set; }
    public double? QtyMaxSt { get; set; }
    public double? QtyMinSt { get; set; }
    public double? QtyEffSt { get; set; }
    public double? UPIn { get; set; }
    public double? UPOut { get; set; }
    public string? FilePath { get; set; }
    public string? ImagePath { get; set; }
    public double? QtyEffMonth { get; set; }
    public string? PartOrigin { get; set; }
    public string? PartComponents { get; set; }
    public string? InstructionForUse { get; set; }
    public string? PartStorage { get; set; }
    public string? UrlMnfSequence { get; set; }
    public string? MnfStandard { get; set; }
    public string? PartStyle { get; set; }
    public string? PartIntroduction { get; set; }
    public string? FlagBOM { get; set; }
    public string? FlagVirtual { get; set; }
    public string? FlagInputLot { get; set; }
    public string? FlagInputSerial { get; set; }
    public string? FlagActive { get; set; }
    public string? RemarkForEffUsed { get; set; }
    public string? WarrantyType { get; set; }
    public string? Actor { get; set; }
}

/// <summary>DTO tạo/cập nhật Mst_Dealer (dùng nullable cho partial PUT chống wipe cột).</summary>
public class MstDealerSaveReq
{
    public string? DLCode { get; set; }
    public string? DLCodeParent { get; set; }
    public string? DLBUCode { get; set; }
    public string? DLBUPattern { get; set; }
    public double? DLLevel { get; set; }
    public string? InvCode { get; set; }
    public string? DLName { get; set; }
    public string? PMType { get; set; }
    public string? FlagRoot { get; set; }
    public string? SkycicSiteID { get; set; }
    public string? Remark { get; set; }
    public string? FlagActive { get; set; }
    public string? Actor { get; set; }
}

// ============================================================================
// WAVE 6 FINAL — PORT 1:1 SysGroup, SysUser, SysModule, SysAccess, SysUserInGroup,
// Mst_Province, Mst_District, Mst_NotifyForSearch (iNOS.InBrand)
// ============================================================================

/// <summary>Nhóm người dùng — port 1:1 bảng SysGroup (9 cột nguồn).</summary>
[Table("SysGroup")]
public class SysGroup : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";                // Mã nhóm người dùng (khóa nghiệp vụ)
    public string DLCode { get; set; } = "";              // Mã đơn vị (FK Mst_Dealer)
    public string Description { get; set; } = "";         // Mô tả nhóm người dùng
    public bool Enable { get; set; } = true;              // Trạng thái hoạt động (true/false)
    public string FlagActive { get; set; } = "1";         // Cờ hoạt động (1/0)
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Người dùng hệ thống — port 1:1 bảng SysUser (18 cột nguồn).</summary>
[Table("SysUser")]
public class SysUser : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";                // Mã người dùng (khóa nghiệp vụ)
    public string UserType { get; set; } = "USER";        // Loại người dùng
    public string? DLCode { get; set; }                   // Mã đơn vị (FK Mst_Dealer)
    public string? Email { get; set; }                    // Email người dùng
    public string? FullName { get; set; }                 // Họ và tên
    public string? PhoneNo { get; set; }                  // Số điện thoại
    public string? VerificationCode { get; set; }         // Mã xác thực
    public string? Password { get; set; }                 // Mật khẩu (không trả ra API)
    public bool SysAdmin { get; set; }                    // Cờ quản trị hệ thống
    public bool Enable { get; set; } = true;              // Trạng thái kích hoạt
    public bool Lockout { get; set; }                     // Cờ khóa tài khoản
    public DateTime? LockoutDate { get; set; }            // Ngày khóa tài khoản
    public string Language { get; set; } = "VI-VN";       // Ngôn ngữ giao diện
    public string? Avatar { get; set; }                   // Ảnh đại diện
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Module / Menu-Button phân quyền — port 1:1 bảng SysModule (9 cột nguồn).</summary>
[Table("SysModule")]
public class SysModule : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";                // Mã module (khóa nghiệp vụ)
    public string? Title { get; set; }                    // Tên / mô tả ngắn module
    public string? Description { get; set; }              // Mô tả chi tiết module
    public string? ModuleType { get; set; }               // Loại module (MENU / BUTTON)
    public string? ParentCode { get; set; }               // Mã module cha
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Phân quyền module cho nhóm — port 1:1 bảng SysAccess (6 cột nguồn).</summary>
[Table("SysAccess")]
public class SysAccess : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string GroupCode { get; set; } = "";           // Mã nhóm người dùng
    public string ModuleCode { get; set; } = "";          // Mã module được cấp quyền
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Thành viên thuộc nhóm người dùng — port 1:1 bảng SysUserInGroup (6 cột nguồn).</summary>
[Table("SysUserInGroup")]
public class SysUserInGroup : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string UserCode { get; set; } = "";            // Mã người dùng
    public string GroupCode { get; set; } = "";           // Mã nhóm người dùng
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục Tỉnh / Thành phố — port 1:1 bảng Mst_Province (8 cột nguồn).</summary>
[Table("Mst_Province")]
public class MstProvince : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ProvinceCode { get; set; } = "";        // Mã tỉnh/thành phố
    public string ProvinceName { get; set; } = "";        // Tên tỉnh/thành phố
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Danh mục Quận / Huyện — port 1:1 bảng Mst_District (9 cột nguồn).</summary>
[Table("Mst_District")]
public class MstDistrict : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ProvinceCode { get; set; } = "";        // Mã tỉnh/thành phố
    public string DistrictCode { get; set; } = "";        // Mã quận/huyện
    public string DistrictName { get; set; } = "";        // Tên quận/huyện
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTime { get; set; }               // Thời gian ghi log
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? CreateBy { get; set; }                 // Người tạo
    public string? UpdateBy { get; set; }                 // Người sửa
}

/// <summary>Thông báo khuyến mãi khi quét tem truy xuất — port 1:1 bảng Mst_NotifyForSearch (17 cột nguồn).</summary>
[Table("Mst_NotifyForSearch")]
public class MstNotifyForSearch : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string NotiFSNo { get; set; } = "";            // Mã thông báo khuyến mãi
    public string? NetworkID { get; set; }                // Mã mạng hệ thống
    [Column("NotifyOrgID")]
    public string? OrgID { get; set; }                    // Mã tổ chức Viglacera (map cột NotifyOrgID tránh trùng OrgId của IOrgOwned)
    public string? NotifyDesc { get; set; }               // Nội dung thông báo khuyến mãi
    public string? EffDateStart { get; set; }             // Ngày bắt đầu hiệu lực
    public string? EffDateEnd { get; set; }               // Ngày kết thúc hiệu lực
    public string? ESNotifyID { get; set; }               // Mã định danh ElasticSearch
    public string? CreateDTimeUTC { get; set; }           // Ngày tạo UTC
    public string? CreateBy { get; set; }                 // Người tạo
    public string? LUDTimeUTC { get; set; }               // Ngày cập nhật UTC
    public string? LUBy { get; set; }                     // Người cập nhật
    public string FlagActive { get; set; } = "1";         // Trạng thái hoạt động (1/0)
    public string? Remark { get; set; }                   // Ghi chú
    public string? LogLUDTimeUTC { get; set; }            // Thời gian ghi log UTC
    public string? LogLUBy { get; set; }                  // Người ghi log
    public string? FunctionActionType { get; set; }       // Loại thao tác đồng bộ
    public string? ELTSObjectId { get; set; }             // Mã đối tượng đồng bộ
}

/// <summary>DTO dòng chi tiết import Excel phiếu nhập kho (port 1:1 ImportExcel.cshtml).</summary>
public class InvInFGImportRowVm
{
    public int Idx { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public double Qty { get; set; }
    public string ProductionDate { get; set; } = "";
    public bool IsValid { get; set; } = true;
    public string ErrorMessage { get; set; } = "";
}

/// <summary>DTO tạo/cập nhật SysGroup (nullable cho partial PUT chống wipe).</summary>
public class SysGroupSaveReq
{
    public string? Code { get; set; }
    public string? DLCode { get; set; }
    public string? Description { get; set; }
    public bool? Enable { get; set; }
    public string? FlagActive { get; set; }
    public string? Actor { get; set; }
}

public class SysGroupUsersReq
{
    public string? Code { get; set; }
    public List<string>? UserCodes { get; set; }
    public List<SysUserInGroup>? LstSysUserInGroup { get; set; }
    public string? Actor { get; set; }
}

public class SysGroupModulesReq
{
    public string? Code { get; set; }
    public List<string>? ModuleCodes { get; set; }
    public List<SysAccess>? LstSysAccess { get; set; }
    public string? Actor { get; set; }
}

public class MstDistrictSaveReq
{
    public string? ProvinceCode { get; set; }
    public string? DistrictCode { get; set; }
    public string? DistrictName { get; set; }
    public string? FlagActive { get; set; }
    public string? Remark { get; set; }
    public string? Actor { get; set; }
}

public class MstNotifyForSearchSaveReq
{
    public string? NotiFSNo { get; set; }
    public string? NetworkID { get; set; }
    public string? OrgID { get; set; }
    public string? NotifyDesc { get; set; }
    public string? EffDateStart { get; set; }
    public string? EffDateEnd { get; set; }
    public string? FlagActive { get; set; }
    public string? Remark { get; set; }
    public string? Actor { get; set; }
}

// ============================================================================
// WAVE 7 (100% COVERAGE) — PORT 1:1 4 MÀN HÌNH CUỐI (Pickup, Contact, Login, Scripts)
// ============================================================================

/// <summary>Thư mục quản lý tài nguyên ảnh/tài liệu — port 1:1 NetAdvImage/Pickup.aspx.</summary>
[Table("NetAdv_MediaFolder")]
public class NetAdvMediaFolder : IOrgOwned
{
    /// <summary>Khóa chính tự tăng.</summary>
    public int Id { get; set; }
    /// <summary>Mã định danh tổ chức sở hữu dữ liệu (Multi-tenant).</summary>
    public Guid OrgId { get; set; }
    /// <summary>Mã thư mục duy nhất trong tenant.</summary>
    public string FolderCode { get; set; } = "";
    /// <summary>Tên hiển thị của thư mục.</summary>
    public string FolderName { get; set; } = "";
    /// <summary>Mã thư mục cha (rỗng nếu là thư mục gốc).</summary>
    public string? ParentFolderCode { get; set; }
    /// <summary>Mã đơn vị gắn với thư mục upload (DLCodeFolder).</summary>
    public string? DLCode { get; set; }
    /// <summary>Đánh dấu thư mục gốc không được phép xóa/đổi tên.</summary>
    public bool IsRoot { get; set; }
    /// <summary>Cờ trạng thái hoạt động (1/0).</summary>
    public string FlagActive { get; set; } = "1";
    /// <summary>Thời điểm tạo thư mục.</summary>
    public DateTime CreateDTime { get; set; } = DateTime.Now;
    /// <summary>Người tạo thư mục.</summary>
    public string? CreateBy { get; set; }
    /// <summary>Người cập nhật cuối.</summary>
    public string? UpdateBy { get; set; }
}

/// <summary>Tệp hình ảnh / tài liệu đính kèm — port 1:1 NetAdvImage/Pickup.aspx.</summary>
[Table("NetAdv_MediaFile")]
public class NetAdvMediaFile : IOrgOwned
{
    /// <summary>Khóa chính tự tăng.</summary>
    public int Id { get; set; }
    /// <summary>Mã định danh tổ chức sở hữu dữ liệu (Multi-tenant).</summary>
    public Guid OrgId { get; set; }
    /// <summary>Mã thư mục chứa tệp.</summary>
    public string FolderCode { get; set; } = "";
    /// <summary>Tên tệp gốc kèm phần mở rộng.</summary>
    public string FileName { get; set; } = "";
    /// <summary>Tiêu đề / mô tả thay thế (alt text).</summary>
    public string? Title { get; set; }
    /// <summary>Loại nội dung MIME (image/png, image/svg+xml...).</summary>
    public string MimeType { get; set; } = "image/png";
    /// <summary>Dung lượng tệp tính theo byte.</summary>
    public long SizeBytes { get; set; }
    /// <summary>Đường dẫn hoặc URL truy cập ảnh.</summary>
    public string Url { get; set; } = "";
    /// <summary>Nội dung Data URI / Base64 phục vụ lưu trữ bền vững trên Neon Postgres &amp; SQLite.</summary>
    public string? DataBase64 { get; set; }
    /// <summary>Cờ trạng thái hoạt động (1/0).</summary>
    public string FlagActive { get; set; } = "1";
    /// <summary>Thời điểm tải lên.</summary>
    public DateTime CreateDTime { get; set; } = DateTime.Now;
    /// <summary>Người tải lên.</summary>
    public string? CreateBy { get; set; }
}

/// <summary>Phiếu liên hệ &amp; hỗ trợ khách hàng — port 1:1 Home/Contact.cshtml.</summary>
[Table("Home_ContactInquiry")]
public class HomeContactInquiry : IOrgOwned
{
    /// <summary>Khóa chính tự tăng.</summary>
    public int Id { get; set; }
    /// <summary>Mã định danh tổ chức sở hữu dữ liệu (Multi-tenant).</summary>
    public Guid OrgId { get; set; }
    /// <summary>Mã phiếu yêu cầu hỗ trợ.</summary>
    public string TicketNo { get; set; } = "";
    /// <summary>Họ tên người liên hệ.</summary>
    public string FullName { get; set; } = "";
    /// <summary>Địa chỉ email phản hồi.</summary>
    public string Email { get; set; } = "";
    /// <summary>Số điện thoại liên hệ.</summary>
    public string? PhoneNo { get; set; }
    /// <summary>Tên doanh nghiệp / đại lý.</summary>
    public string? Company { get; set; }
    /// <summary>Chủ đề yêu cầu hỗ trợ.</summary>
    public string Subject { get; set; } = "";
    /// <summary>Nội dung chi tiết yêu cầu.</summary>
    public string Message { get; set; } = "";
    /// <summary>Trạng thái xử lý (NEW / PROCESSING / RESOLVED).</summary>
    public string Status { get; set; } = "NEW";
    /// <summary>Thời điểm gửi yêu cầu.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    /// <summary>Tài khoản gửi yêu cầu.</summary>
    public string? CreateBy { get; set; }
}

/// <summary>Nhật ký kiểm tra mã PIN và kích hoạt bảo hành điện tử — port 1:1 pi/Scripts.cshtml.</summary>
[Table("Inv_WarrantyActivationLog")]
public class InvWarrantyActivationLog : IOrgOwned
{
    /// <summary>Khóa chính tự tăng.</summary>
    public int Id { get; set; }
    /// <summary>Mã định danh tổ chức sở hữu dữ liệu (Multi-tenant).</summary>
    public Guid OrgId { get; set; }
    /// <summary>Số serial thực tế trên tem xác thực.</summary>
    public string SerialNo_Actual { get; set; } = "";
    /// <summary>Mã PIN bí mật đã đối chiếu.</summary>
    public string SecretNo { get; set; } = "";
    /// <summary>Mã sản phẩm tương ứng (Mst_Part).</summary>
    public string? PartCode { get; set; }
    /// <summary>Tên khách hàng kích hoạt bảo hành.</summary>
    public string CustomerName { get; set; } = "";
    /// <summary>Số điện thoại khách hàng (đã kiểm định dạng VN).</summary>
    public string CustomerPhoneNo { get; set; } = "";
    /// <summary>Địa chỉ khách hàng.</summary>
    public string? CustomerAddress { get; set; }
    /// <summary>Địa chỉ IP khách hàng khi quét tem.</summary>
    public string? IPAddress { get; set; }
    /// <summary>Khu vực suy ra từ IP.</summary>
    public string? IPLocation { get; set; }
    /// <summary>Vĩ độ GPS trình duyệt ghi nhận.</summary>
    public string? MapLatitude { get; set; }
    /// <summary>Kinh độ GPS trình duyệt ghi nhận.</summary>
    public string? MapLongitude { get; set; }
    /// <summary>Độ lệch múi giờ client (UTC offset).</summary>
    public string? UTCOffset { get; set; }
    /// <summary>Trạng thái tem khuyến mãi (ZERO.0 / OK / SUCCESS...).</summary>
    public string PrizeStampStatus { get; set; } = InvConst.ClientPrizeStampStatus.Ok;
    /// <summary>Thông điệp kết quả kích hoạt trả về cho người dùng.</summary>
    public string WarrantyResult { get; set; } = "";
    /// <summary>Thời điểm kích hoạt bảo hành.</summary>
    public DateTime ActivatedAt { get; set; } = DateTime.Now;
    /// <summary>Người / kênh thực hiện kích hoạt.</summary>
    public string? CreateBy { get; set; }
}

/// <summary>DTO yêu cầu tạo hoặc đổi tên thư mục ảnh (NetAdvImage/Pickup).</summary>
public class MediaFolderSaveReq
{
    /// <summary>Tên thư mục mới.</summary>
    public string? FolderName { get; set; }
    /// <summary>Mã thư mục cha.</summary>
    public string? ParentFolderCode { get; set; }
    /// <summary>Mã đơn vị gắn với thư mục.</summary>
    public string? DLCode { get; set; }
    /// <summary>Người thao tác.</summary>
    public string? Actor { get; set; }
}

/// <summary>DTO yêu cầu lưu tệp ảnh vào thư viện (NetAdvImage/Pickup).</summary>
public class MediaFileSaveReq
{
    /// <summary>Mã thư mục đích.</summary>
    public string? FolderCode { get; set; }
    /// <summary>Tên tệp gốc.</summary>
    public string? FileName { get; set; }
    /// <summary>Tiêu đề mô tả ảnh.</summary>
    public string? Title { get; set; }
    /// <summary>Loại MIME của tệp.</summary>
    public string? MimeType { get; set; }
    /// <summary>Dung lượng tệp (byte).</summary>
    public long SizeBytes { get; set; }
    /// <summary>URL ảnh (nếu liên kết ngoài hoặc đường dẫn tĩnh).</summary>
    public string? Url { get; set; }
    /// <summary>Dữ liệu Base64 / Data URI của tệp.</summary>
    public string? DataBase64 { get; set; }
    /// <summary>Người tải lên.</summary>
    public string? Actor { get; set; }
}

/// <summary>DTO gửi yêu cầu liên hệ hỗ trợ (Home/Contact).</summary>
public class ContactInquiryReq
{
    /// <summary>Họ và tên người gửi.</summary>
    public string? FullName { get; set; }
    /// <summary>Email người gửi.</summary>
    public string? Email { get; set; }
    /// <summary>Số điện thoại.</summary>
    public string? PhoneNo { get; set; }
    /// <summary>Tên công ty / đơn vị.</summary>
    public string? Company { get; set; }
    /// <summary>Chủ đề liên hệ.</summary>
    public string? Subject { get; set; }
    /// <summary>Nội dung chi tiết.</summary>
    public string? Message { get; set; }
    /// <summary>Người tạo.</summary>
    public string? Actor { get; set; }
}

/// <summary>DTO đăng nhập hệ thống (Account/Login).</summary>
public class AccountLoginReq
{
    /// <summary>Tên đăng nhập (SysUser.Code).</summary>
    public string? UserName { get; set; }
    /// <summary>Mật khẩu đăng nhập.</summary>
    public string? Password { get; set; }
    /// <summary>Ghi nhớ phiên đăng nhập.</summary>
    public bool RememberMe { get; set; }
    /// <summary>Đường dẫn quay lại sau khi đăng nhập.</summary>
    public string? ReturnUrl { get; set; }
}

/// <summary>DTO đổi mật khẩu người dùng (Account/ChangePassword).</summary>
public class AccountChangePasswordReq
{
    /// <summary>Mã người dùng cần đổi mật khẩu (không dùng ở API — hệ thống luôn lấy từ phiên đã xác thực).</summary>
    public string? UserCode { get; set; }
    /// <summary>Mật khẩu hiện tại.</summary>
    public string? CurrentPassword { get; set; }
    /// <summary>Mật khẩu mới.</summary>
    public string? NewPassword { get; set; }
    /// <summary>Xác nhận mật khẩu mới.</summary>
    public string? ConfirmPassword { get; set; }
}

/// <summary>DTO kiểm tra mã PIN bí mật của tem chống giả (pi/Scripts PINChecked).</summary>
public class CheckPinReq
{
    /// <summary>Mã serial thực tế hoặc URL QR trên tem.</summary>
    public string? SerialOrCode { get; set; }
    /// <summary>Mã PIN bí mật cào từ tem.</summary>
    public string? Pin { get; set; }
}

/// <summary>DTO kích hoạt bảo hành điện tử bằng mã PIN (pi/Scripts ActivePIN).</summary>
public class ActivatePinReq
{
    /// <summary>Mã serial thực tế hoặc URL QR trên tem.</summary>
    public string? SerialOrCode { get; set; }
    /// <summary>Mã PIN bí mật cào từ tem.</summary>
    public string? Pin { get; set; }
    /// <summary>Họ tên khách hàng.</summary>
    public string? CustomerName { get; set; }
    /// <summary>Số điện thoại khách hàng.</summary>
    public string? CustomerPhoneNo { get; set; }
    /// <summary>Địa chỉ khách hàng.</summary>
    public string? CustomerAddress { get; set; }
    /// <summary>Địa chỉ IP client.</summary>
    public string? IPAddress { get; set; }
    /// <summary>Vị trí thành phố theo IP.</summary>
    public string? IPLocation { get; set; }
    /// <summary>Vĩ độ GPS.</summary>
    public string? MapLatitude { get; set; }
    /// <summary>Kinh độ GPS.</summary>
    public string? MapLongitude { get; set; }
    /// <summary>Độ lệch múi giờ UTC.</summary>
    public string? UTCOffset { get; set; }
    /// <summary>Người thực hiện.</summary>
    public string? Actor { get; set; }
}

/// <summary>Nhật ký quét &amp; ghép nối Serial / Hộp / Thùng / Đại lý (port 1:1 13+ luồng Inv_InventoryBalanceSerial).</summary>
[Table("Inv_SerialMapHistory")]
public class InvSerialMapHistory : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string FlowCode { get; set; } = "";
    public string ScreenName { get; set; } = "";
    public string? DocNo { get; set; }
    public string InvCode { get; set; } = "";
    public string? PartCode { get; set; }
    public string? SerialNo_Actual { get; set; }
    public string? BoxNo { get; set; }
    public string? CanNo { get; set; }
    public string? AgentCode { get; set; }
    public string InputStatus { get; set; } = "1";
    public string? ErrorCode { get; set; }
    public string Actor { get; set; } = "api";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? Note { get; set; }
}

/// <summary>DTO import Excel / CSV tạo phiếu nhập kho TP hàng loạt (InvF_InventoryInFG/ImportExcel).</summary>
public class InvInFGImportCommitReq
{
    public string? RawCsv { get; set; }
    public string? InvCode { get; set; }
    public string? DLCode { get; set; }
    public string? Remark { get; set; }
    public bool AutoApprove { get; set; }
    public string? Actor { get; set; }
}

/// <summary>Pallet vận chuyển chuẩn GS1 SSCC-18 chứa nhiều Thùng (CanNo) -> Hộp (BoxNo) -> Serial.</summary>
[Table("Inv_InventoryPallet")]
public class InvInventoryPallet : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PalletSSCC { get; set; } = "";
    public string InvCode { get; set; } = InvConst.DefaultInvCode;
    public string DLCode { get; set; } = InvConst.DefaultDlCode;
    public string? AgentCode { get; set; }
    public int CartonCount { get; set; }
    public int SerialCount { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN | SEALED | DISPATCHED | RECALLED
    public string? Location { get; set; }
    public string? SealedAt { get; set; }
    public string? SealedBy { get; set; }
    public string? Remark { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class PackPalletReq
{
    public string? PalletSSCC { get; set; }
    public string? InvCode { get; set; }
    public string? AgentCode { get; set; }
    public string? Location { get; set; }
    public string? Remark { get; set; }
    public string? Actor { get; set; }
    public bool Seal { get; set; } = true;
    public List<string>? CanNos { get; set; }
    public List<string>? SerialNos { get; set; }
}

public class UnpackPalletReq
{
    public List<string>? CanNos { get; set; }
    public List<string>? SerialNos { get; set; }
    public string? Actor { get; set; }
}

public class RecallImpactReq
{
    public string? Query { get; set; }
}

public class CascadeRecallReq
{
    public string? Query { get; set; }
    public bool Recall { get; set; } = true;
    public string? Reason { get; set; }
    public string? Actor { get; set; }
}
