using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using MiniTrace.Models;

namespace MiniTrace.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAsync(db);

        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        {
            db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Demo Trace", ApiKey = TenantContext.DefaultApiKey });
            await db.SaveChangesAsync();
        }
        if (!await db.Products.AnyAsync())
        {
            var p = new Product { Code = "8930001001", Name = "Gạo ST25 túi 5kg", Origin = "Sóc Trăng", Manufacturer = "HTX Lúa gạo ST" };
            db.Products.Add(p); await db.SaveChangesAsync();

            // 1 đơn vị truy xuất mẫu đã đi qua vài bước
            var unit = new TraceUnit { ProductId = p.Id, LotNo = "L2026-001", Code = "89DEMO0001AB",
                Events = [
                    new TraceEvent { Type = EventType.Produced, Location = "Sóc Trăng", Actor = "HTX Lúa gạo ST", OccurredAt = DateTime.Now.AddDays(-20), Note = "Thu hoạch + xay xát" },
                    new TraceEvent { Type = EventType.QualityChecked, Location = "PTN Cần Thơ", Actor = "TT Kiểm định NN", OccurredAt = DateTime.Now.AddDays(-18), Note = "Đạt VietGAP" },
                    new TraceEvent { Type = EventType.Packed, Location = "Nhà máy Sóc Trăng", Actor = "HTX Lúa gạo ST", OccurredAt = DateTime.Now.AddDays(-15) },
                    new TraceEvent { Type = EventType.Shipped, Location = "Sóc Trăng → TP.HCM", Actor = "GHTK", OccurredAt = DateTime.Now.AddDays(-10) },
                    new TraceEvent { Type = EventType.Received, Location = "Siêu thị Q.1 TP.HCM", Actor = "Co.opmart", OccurredAt = DateTime.Now.AddDays(-8) },
                ] };
            db.Units.Add(unit);
            await db.SaveChangesAsync();
        }

        await SeedInventoryInBrandAsync(db);
    }

    /// <summary>
    /// Bẫy #28: EnsureCreated() là NO-OP khi file SQLite cũ đã tồn tại.
    /// Tự động đọc metadata EF Core để CREATE TABLE IF NOT EXISTS và ALTER TABLE ... ADD COLUMN idempotent.
    /// </summary>
    public static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var rdr = await cmd.ExecuteReaderAsync();
                while (await rdr.ReadAsync()) existingTables.Add(rdr.GetString(0));
            }

            foreach (var et in db.Model.GetEntityTypes())
            {
                var tableName = et.GetTableName();
                if (string.IsNullOrWhiteSpace(tableName)) continue;
                var storeId = StoreObjectIdentifier.Table(tableName, et.GetSchema());
                var props = et.GetProperties().ToList();

                if (!existingTables.Contains(tableName))
                {
                    var colDefs = new List<string>();
                    foreach (var p in props)
                    {
                        var colName = p.GetColumnName(storeId) ?? p.Name;
                        var sqlType = MapSqliteType(p.ClrType);
                        if (p.IsPrimaryKey() && p.ClrType == typeof(int))
                            colDefs.Add($"\"{colName}\" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT");
                        else if (p.IsPrimaryKey())
                            colDefs.Add($"\"{colName}\" {sqlType} NOT NULL PRIMARY KEY");
                        else
                        {
                            var notNull = !p.IsNullable ? $" NOT NULL DEFAULT {DefaultSqliteLiteral(p.ClrType)}" : "";
                            colDefs.Add($"\"{colName}\" {sqlType}{notNull}");
                        }
                    }
                    var createSql = $"CREATE TABLE IF NOT EXISTS \"{tableName}\" ({string.Join(", ", colDefs)})";
                    using var createCmd = conn.CreateCommand();
                    createCmd.CommandText = createSql;
                    await createCmd.ExecuteNonQueryAsync();
                    existingTables.Add(tableName);
                }
                else
                {
                    var existingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var pragmaCmd = conn.CreateCommand())
                    {
                        pragmaCmd.CommandText = $"PRAGMA table_info(\"{tableName}\")";
                        using var rdr = await pragmaCmd.ExecuteReaderAsync();
                        while (await rdr.ReadAsync()) existingCols.Add(rdr.GetString(1));
                    }
                    foreach (var p in props)
                    {
                        var colName = p.GetColumnName(storeId) ?? p.Name;
                        if (existingCols.Contains(colName)) continue;
                        var sqlType = MapSqliteType(p.ClrType);
                        var notNull = !p.IsNullable ? $" NOT NULL DEFAULT {DefaultSqliteLiteral(p.ClrType)}" : "";
                        var alterSql = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{colName}\" {sqlType}{notNull}";
                        using var alterCmd = conn.CreateCommand();
                        alterCmd.CommandText = alterSql;
                        try { await alterCmd.ExecuteNonQueryAsync(); } catch { }
                    }
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static string MapSqliteType(Type clrType)
    {
        var t = Nullable.GetUnderlyingType(clrType) ?? clrType;
        if (t == typeof(int) || t == typeof(long) || t == typeof(bool) || t.IsEnum) return "INTEGER";
        if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return "REAL";
        return "TEXT";
    }

    private static string DefaultSqliteLiteral(Type clrType)
    {
        var t = Nullable.GetUnderlyingType(clrType) ?? clrType;
        if (t == typeof(int) || t == typeof(long) || t == typeof(bool) || t.IsEnum) return "0";
        if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return "0.0";
        if (t == typeof(Guid)) return $"'{TenantContext.DefaultOrgId}'";
        if (t == typeof(DateTime)) return "'2026-01-01 00:00:00'";
        return "''";
    }

    private static async Task SeedInventoryInBrandAsync(AppDbContext db)
    {
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        var prevMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-1).ToString("yyyy-MM-01");
        var curMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-01");

        if (!await db.InvErrMaps.AnyAsync())
        {
            // Mã lỗi chuẩn từ Const.Biz.cs; tên hiển thị đặt theo nghĩa mã nghiệp vụ
            var errs = new (string code, string name)[]
            {
                (InvConst.ErrMapCode.SeriKhongCo, "Serial không tồn tại trong kho sinh số (Inv_InventorySecret)"),
                (InvConst.ErrMapCode.SeriKoCoKhoXT, "Serial không có trong kho xuất trả"),
                (InvConst.ErrMapCode.SeriDaCo, "Serial đã tồn tại trong tồn kho"),
                (InvConst.ErrMapCode.BoxDaCo, "Mã hộp đã tồn tại trong kho"),
                (InvConst.ErrMapCode.ThuDaCo, "Mã thùng đã tồn tại trong kho"),
                (InvConst.ErrMapCode.SpKhongCo, "Mã sản phẩm không tồn tại hoặc ngừng hoạt động"),
                (InvConst.ErrMapCode.DlKhongCo, "Mã đại lý không tồn tại"),
                (InvConst.ErrMapCode.TrungMa, "Trùng mã trong lô dữ liệu máy quét"),
                (InvConst.ErrMapCode.QuetSaiThuTu, "Quét sai thứ tự quy định"),
                (InvConst.ErrMapCode.SeriDaMap, "Serial đã được ghép thùng/hộp"),
                (InvConst.ErrMapCode.SeriDaBan, "Serial đã xuất bán"),
                (InvConst.ErrMapCode.ThuKhongCo, "Mã thùng không tồn tại trong kho"),
                (InvConst.ErrMapCode.BoxKhongCo, "Mã hộp không tồn tại trong kho"),
                (InvConst.ErrMapCode.InvalidKhoDC, "Kho điều chuyển không hợp lệ"),
                (InvConst.ErrMapCode.QuetThieu, "Quét thiếu thông tin serial/hộp/thùng"),
                (InvConst.ErrMapCode.ThuLoi, "Mã thùng không đúng định dạng (THU/VGC)"),
            };
            foreach (var (code, name) in errs)
                db.InvErrMaps.Add(new InvErrMapInInventory { ErrMapCode = code, ErrMapName = name, Remark = "Seed từ Const.Biz.cs", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" });
            await db.SaveChangesAsync();
        }
        else if (!await db.InvErrMaps.AnyAsync(e => e.ErrMapCode == InvConst.ErrMapCode.ThuLoi))
        {
            db.InvErrMaps.Add(new InvErrMapInInventory { ErrMapCode = InvConst.ErrMapCode.ThuLoi, ErrMapName = "Mã thùng không đúng định dạng (THU/VGC)", Remark = "Seed bổ sung Wave 2", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" });
            await db.SaveChangesAsync();
        }

        if (!await db.MstInventories.AnyAsync())
        {
            db.MstInventories.AddRange(
                new MstInventory { InvCode = "HUNGYEN", InvCodeParent = "VGLA", InvBUCode = "VGLA", InvBUPattern = "/VGLA/HUNGYEN/", InvLevel = 1, InvLevelType = "ROOT", InvType = "FG", InvName = "Kho trung tâm Hưng Yên", InvAddress = "KCN Phố Nối, Hưng Yên", InvContactName = "Thủ kho Hưng Yên", InvContactPhone = "02213888111", FlagActive = "1", Remark = "Kho đích điều chuyển chuẩn (InvCodeDC)", CreateBy = "system", LogLUBy = "system" },
                new MstInventory { InvCode = "THUYNGUYEN", InvCodeParent = "HUNGYEN", InvBUCode = "VGLA", InvBUPattern = "/VGLA/HUNGYEN/THUYNGUYEN/", InvLevel = 2, InvLevelType = "FACTORY", InvType = "FG", InvName = "Kho nhà máy Thủy Nguyên", InvAddress = "Thủy Nguyên, Hải Phòng", InvContactName = "Thủ kho Thủy Nguyên", InvContactPhone = "02253777222", FlagActive = "1", Remark = "Kho nhà máy sản xuất Sứ/Sen vòi", CreateBy = "system", LogLUBy = "system" },
                new MstInventory { InvCode = "TIENSON", InvCodeParent = "HUNGYEN", InvBUCode = "VGLA", InvBUPattern = "/VGLA/HUNGYEN/TIENSON/", InvLevel = 2, InvLevelType = "FACTORY", InvType = "FG", InvName = "Kho nhà máy Tiên Sơn", InvAddress = "KCN Tiên Sơn, Bắc Ninh", InvContactName = "Thủ kho Tiên Sơn", InvContactPhone = "02223666333", FlagActive = "1", Remark = "Kho nhà máy sản xuất Sứ", CreateBy = "system", LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MstParts.AnyAsync())
        {
            db.MstParts.AddRange(
                new MstPart { PartCode = "SV-VG111", PartBarCode = "893501110001", PartName = "Vòi chậu nóng lạnh VG111", PartNameFS = "Basin Mixer VG111", PartType = "SENVOI", PartTypeName = "Sen vòi", PMType = "SV", BrandCode = "VIGLACERA", PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO", QtyMaxSt = 500, QtyMinSt = 20, QtyEffSt = 100, UPIn = 950000, UPOut = 1450000, QtyEffMonth = 36, PartOrigin = "Việt Nam", PartStyle = "Bộ/Hộp", WarrantyType = "A30", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr },
                new MstPart { PartCode = "SV-VG514", PartBarCode = "893501110002", PartName = "Sen tắm cây nhiệt độ VG514", PartNameFS = "Thermostatic Shower VG514", PartType = "SENVOI", PartTypeName = "Sen vòi", PMType = "SV", BrandCode = "VIGLACERA", PartUnitCodeStd = "BO", PartUnitCodeDefault = "BO", QtyMaxSt = 300, QtyMinSt = 15, QtyEffSt = 80, UPIn = 2100000, UPOut = 3200000, QtyEffMonth = 36, PartOrigin = "Việt Nam", PartStyle = "Bộ/Hộp", WarrantyType = "A30", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr },
                new MstPart { PartCode = "SU-C108", PartBarCode = "893501110003", PartName = "Bàn cầu 1 khối Viglacera V199", PartNameFS = "One-Piece Toilet V199", PartType = "SU", PartTypeName = "Sứ vệ sinh", PMType = "SU", BrandCode = "VIGLACERA", PartUnitCodeStd = "CAI", PartUnitCodeDefault = "CAI", QtyMaxSt = 400, QtyMinSt = 10, QtyEffSt = 60, UPIn = 2600000, UPOut = 3850000, QtyEffMonth = 60, PartOrigin = "Việt Nam", PartStyle = "Cái/Thùng", WarrantyType = "A40", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr }
            );
            await db.SaveChangesAsync();
        }

        // Seed Wave 5: Danh mục tra cứu cho Mst_Part & danh mục đơn vị Mst_Dealer
        if (!await db.MstPartTypes.AnyAsync())
        {
            db.MstPartTypes.AddRange(
                new MstPartType { PartType = "SENVOI", PartTypeName = "Sen vòi", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartType { PartType = "SU", PartTypeName = "Sứ vệ sinh", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.MstPartUnits.AnyAsync())
        {
            db.MstPartUnits.AddRange(
                new MstPartUnit { PartUnitCode = "BO", PartUnitName = "Bộ", FlagUnitStd = "1", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartUnit { PartUnitCode = "CAI", PartUnitName = "Cái", FlagUnitStd = "1", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartUnit { PartUnitCode = "HOP", PartUnitName = "Hộp", FlagUnitStd = "0", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.MstPartMaterialTypes.AnyAsync())
        {
            db.MstPartMaterialTypes.AddRange(
                new MstPartMaterialType { PMType = "SV", PMTypeName = "Sen vòi", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartMaterialType { PMType = "SU", PMTypeName = "Sứ vệ sinh", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.MstBrands.AnyAsync())
        {
            db.MstBrands.AddRange(
                new MstBrand { BrandCode = "VIGLACERA", BrandName = "Viglacera", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstBrand { BrandCode = "SANFI", BrandName = "Sanfi", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.MstPartWarrantyTypes.AnyAsync())
        {
            db.MstPartWarrantyTypes.AddRange(
                new MstPartWarrantyType { TenantId = "VGLA", WarrantyType = "A10", WarrantyName = "Bảo hành 12 tháng", FlagActive = "1", Remark = "Linh kiện tiêu chuẩn", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartWarrantyType { TenantId = "VGLA", WarrantyType = "A20", WarrantyName = "Bảo hành 24 tháng", FlagActive = "1", Remark = "Phụ kiện sen vòi", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartWarrantyType { TenantId = "VGLA", WarrantyType = "A30", WarrantyName = "Bảo hành 36 tháng", FlagActive = "1", Remark = "Sen vòi cao cấp", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstPartWarrantyType { TenantId = "VGLA", WarrantyType = "A40", WarrantyName = "Bảo hành 60 tháng", FlagActive = "1", Remark = "Sứ vệ sinh men Nano", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.MstDealers.AnyAsync())
        {
            db.MstDealers.AddRange(
                new MstDealer { DLCode = "HUNGYEN", DLCodeParent = null, DLBUCode = "VGLA", DLBUPattern = "VGLA%", DLLevel = 1, InvCode = "HUNGYEN", DLName = "Đơn vị trung tâm Hưng Yên", PMType = "SV", FlagRoot = "1", SkycicSiteID = "VGLA-HY", FlagActive = "1", Remark = "Đơn vị gốc phân phối", CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDealer { DLCode = "THUYNGUYEN", DLCodeParent = "HUNGYEN", DLBUCode = "VGLA.THUYNGUYEN", DLBUPattern = "VGLA.THUYNGUYEN%", DLLevel = 2, InvCode = "THUYNGUYEN", DLName = "Nhà máy Thủy Nguyên", PMType = "SU", FlagRoot = "0", SkycicSiteID = "VGLA-TN", FlagActive = "1", Remark = "Nhà máy sản xuất Sứ Hải Phòng", CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDealer { DLCode = "TIENSON", DLCodeParent = "HUNGYEN", DLBUCode = "VGLA.TIENSON", DLBUPattern = "VGLA.TIENSON%", DLLevel = 2, InvCode = "TIENSON", DLName = "Nhà máy Tiên Sơn", PMType = "SU", FlagRoot = "0", SkycicSiteID = "VGLA-TS", FlagActive = "1", Remark = "Nhà máy sản xuất Sứ Bắc Ninh", CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MstAgents.AnyAsync())
        {
            db.MstAgents.AddRange(
                new MstAgent { AgentCode = "DL-HN01", ProvinceCode = "HN", DistrictCode = "CG", AgentName = "Đại lý Cường Quốc Hà Nội", AgentAddress = "351 Trường Chinh, Hà Nội", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr },
                new MstAgent { AgentCode = "DL-HCM02", ProvinceCode = "HCM", DistrictCode = "Q10", AgentName = "Đại lý Hải Linh TP.HCM", AgentAddress = "275 Lý Thường Kiệt, Q.10, TP.HCM", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.InvSecrets.AnyAsync())
        {
            for (var i = 1; i <= 12; i++)
            {
                db.InvSecrets.Add(new InvInventorySecret
                {
                    SerialNo_Actual = $"{InvConst.PrefixSerial}VGC2026{i:0000}",
                    SecretNo = $"SEC{20260000 + i}",
                    Remark = "Kho sinh số mẫu",
                    CreateBy = "system",
                    LogLUDTime = nowStr
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.InvBalanceSerials.AnyAsync())
        {
            var inNo = "IN20260001";
            var outNo = "OUT20260001";
            db.InvInFGs.Add(new InvFInventoryInFG
            {
                IF_InvInFGNo = inNo, FormInType = InvConst.FormInType.Manual, InvInType = "FG",
                DLCode = InvConst.DefaultDlCode, InvCode = InvConst.DefaultInvCode, PMType = "SV",
                CreateDTimeSv = nowStr, CreateBySv = "minitrace", ApprDTime = nowStr, ApprBy = "minitrace",
                IF_InvInFGStatus = InvConst.DocStatus.Approve, Remark = "Nhập kho thành phẩm mẫu",
                CreateBy = "system", LogLUDTime = nowStr
            });
            db.InvInFGDtls.AddRange(
                new InvFInventoryInFGDtl { IF_InvInFGNo = inNo, PartCode = "SV-VG111", Qty = 3, ProductionDate = today, IF_InvInFGStatusDtl = InvConst.DocStatus.Approve, CreateBy = "system", LogLUDTime = nowStr },
                new InvFInventoryInFGDtl { IF_InvInFGNo = inNo, PartCode = "SV-VG514", Qty = 2, ProductionDate = today, IF_InvInFGStatusDtl = InvConst.DocStatus.Approve, CreateBy = "system", LogLUDTime = nowStr }
            );

            db.InvOutFGs.Add(new InvFInventoryOutFG
            {
                IF_InvOutFGNo = outNo, FormOutType = InvConst.FormOutType.MaVach, InvOutType = "FG",
                InvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode, PMType = "SV",
                CreateDTimeSv = nowStr, CreateBySv = "minitrace", ApprDTime = nowStr, ApprBy = "minitrace",
                IF_InvOutFGStatus = InvConst.DocStatus.Approve, Remark = "Xuất kho đại lý mẫu",
                CreateBy = "system", LogLUDTime = nowStr
            });
            db.InvOutFGDtls.Add(
                new InvFInventoryOutFGDtl { IF_InvOutFGNo = outNo, PartCode = "SV-VG111", Qty = 2, IF_InvOutFGStatusDtl = InvConst.DocStatus.Approve, CreateBy = "system", LogLUDTime = nowStr }
            );

            db.InvBalanceSerials.AddRange(
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG111", PMType = "SV", SerialNo = $"{InvConst.PrefixSerial}VGC20260001", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260001",
                    SecretNo = "SEC20260001", BoxNo = $"{InvConst.PrefixBox}B0001", CanNo = "THU-2026-0001", AgentCode = "DL-HN01",
                    UserBox = "kcs01", UserCan = "kcs01", UserKCS = "kcs01", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "1", FlagSales = "1",
                    FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = inNo, FormOutType = InvConst.FormOutType.MaVach, IF_InvOutFGNo = outNo,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr, CanDTime = nowStr, OutDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace", CanBy = "minitrace", OutBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                },
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG111", PMType = "SV", SerialNo = $"{InvConst.PrefixSerial}VGC20260002", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260002",
                    SecretNo = "SEC20260002", BoxNo = $"{InvConst.PrefixBox}B0002", CanNo = "THU-2026-0001", AgentCode = "DL-HN01",
                    UserBox = "kcs01", UserCan = "kcs01", UserKCS = "kcs01", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "1", FlagSales = "1",
                    FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = inNo, FormOutType = InvConst.FormOutType.MaVach, IF_InvOutFGNo = outNo,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr, CanDTime = nowStr, OutDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace", CanBy = "minitrace", OutBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                },
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG111", PMType = "SV", SerialNo = $"{InvConst.PrefixSerial}VGC20260003", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260003",
                    SecretNo = "SEC20260003", BoxNo = $"{InvConst.PrefixBox}B0003", CanNo = "THU-2026-0002", AgentCode = "",
                    UserBox = "kcs01", UserCan = "kcs01", UserKCS = "kcs01", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "1", FlagSales = "0",
                    FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = inNo,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr, CanDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace", CanBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                },
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG514", PMType = "SV", SerialNo = $"{InvConst.PrefixSerial}VGC20260004", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260004",
                    SecretNo = "SEC20260004", BoxNo = $"{InvConst.PrefixBox}B0004", CanNo = "THU-2026-0003", AgentCode = "",
                    UserBox = "kcs02", UserCan = "kcs02", UserKCS = "kcs02", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "1", FlagSales = "0",
                    FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = inNo,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr, CanDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace", CanBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.InvBalanceMonthDtls.AnyAsync())
        {
            db.InvBalanceMonthDtls.AddRange(
                new InvInventoryBalanceMonthDtl { InvBalMonth = prevMonth, InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG111", QtyInvBegin = 100, QtyIn = 50, QtyOut = 30, QtyInvEnd = 120, LUDTime = nowStr, LUBy = "system", CreateBy = "system" },
                new InvInventoryBalanceMonthDtl { InvBalMonth = curMonth, InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG111", QtyInvBegin = 120, QtyIn = 40, QtyOut = 25, QtyInvEnd = 135, LUDTime = nowStr, LUBy = "system", CreateBy = "system" },
                new InvInventoryBalanceMonthDtl { InvBalMonth = prevMonth, InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG514", QtyInvBegin = 60, QtyIn = 20, QtyOut = 10, QtyInvEnd = 70, LUDTime = nowStr, LUBy = "system", CreateBy = "system" },
                new InvInventoryBalanceMonthDtl { InvBalMonth = curMonth, InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG514", QtyInvBegin = 70, QtyIn = 35, QtyOut = 15, QtyInvEnd = 90, LUDTime = nowStr, LUBy = "system", CreateBy = "system" },
                new InvInventoryBalanceMonthDtl { InvBalMonth = curMonth, InvCode = InvConst.DefaultInvCode, PartCode = "SU-C108", QtyInvBegin = 45, QtyIn = 15, QtyOut = 10, QtyInvEnd = 50, LUDTime = nowStr, LUBy = "system", CreateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        // Seed bổ sung Wave 2: hộp rời chưa đóng thùng (BoxNoCanNo) & thùng ở kho nhà máy THUYNGUYEN (CanNoAgentCodeDC)
        if (!await db.InvBoxes.AnyAsync())
        {
            for (var i = 1; i <= 10; i++)
            {
                db.InvBoxes.Add(new InvInventoryBox
                {
                    BoxNo = $"{InvConst.PrefixBox}B{i:0000}",
                    SecretNo = $"BSEC{20260000 + i}",
                    Remark = "Kho sinh mã hộp Sen vòi mẫu",
                    LogLUDTime = nowStr,
                    LogLUBy = "system",
                    CreateBy = "system"
                });
            }
            await db.SaveChangesAsync();
        }

        // Serial đã ghép hộp chưa ghép thùng (FlagBox=1, FlagCan=0) để test BoxNoCanNo
        var sBox5 = $"{InvConst.PrefixSerial}VGC20260005";
        if (!await db.InvBalanceSerials.AnyAsync(x => x.SerialNo_Actual == sBox5))
        {
            db.InvBalanceSerials.AddRange(
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG111", PMType = "SV", SerialNo = sBox5, SerialNo_Actual = sBox5,
                    SecretNo = "SEC20260005", BoxNo = $"{InvConst.PrefixBox}B0005", CanNo = "", AgentCode = "",
                    UserBox = "kcs01", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "0", FlagSales = "0",
                    FormInType = InvConst.FormInType.Manual,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                },
                new InvInventoryBalanceSerial
                {
                    InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                    PartCode = "SV-VG514", PMType = "SV", SerialNo = $"{InvConst.PrefixSerial}VGC20260006", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260006",
                    SecretNo = "SEC20260006", BoxNo = $"{InvConst.PrefixBox}B0006", CanNo = "", AgentCode = "",
                    UserBox = "kcs01", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "1", FlagCan = "0", FlagSales = "0",
                    FormInType = InvConst.FormInType.Manual,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                }
            );
            await db.SaveChangesAsync();
        }

        // Serial tồn ở kho nhà máy THUYNGUYEN sẵn sàng xuất kho điều chuyển về HUNGYEN (CanNoAgentCodeDC)
        var sDc7 = $"{InvConst.PrefixSerial}VGC20260007";
        if (!await db.InvBalanceSerials.AnyAsync(x => x.SerialNo_Actual == sDc7))
        {
            db.InvBalanceSerials.AddRange(
                new InvInventoryBalanceSerial
                {
                    InvCode = "THUYNGUYEN", OriginalInvCode = "THUYNGUYEN", DLCode = InvConst.DefaultDlCode,
                    PartCode = "SU-C108", PMType = "SU", SerialNo = sDc7, SerialNo_Actual = sDc7,
                    SecretNo = "SEC20260007", BoxNo = "", CanNo = "THU-TN-0001", AgentCode = "",
                    UserCan = "kcs03", UserKCS = "kcs03", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "0", FlagCan = "1", FlagSales = "0",
                    FormInType = InvConst.FormInType.Auto,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, CanDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", CanBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                },
                new InvInventoryBalanceSerial
                {
                    InvCode = "THUYNGUYEN", OriginalInvCode = "THUYNGUYEN", DLCode = InvConst.DefaultDlCode,
                    PartCode = "SU-C108", PMType = "SU", SerialNo = $"{InvConst.PrefixSerial}VGC20260008", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260008",
                    SecretNo = "SEC20260008", BoxNo = "", CanNo = "THU-TN-0001", AgentCode = "",
                    UserCan = "kcs03", UserKCS = "kcs03", ProductionDate = today, PackageDate = today,
                    FlagMap = "0", FlagUI = "1", FlagBox = "0", FlagCan = "1", FlagSales = "0",
                    FormInType = InvConst.FormInType.Auto,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, CanDTime = nowStr,
                    CreateBySv = "minitrace", InvBy = "minitrace", CanBy = "minitrace",
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system"
                }
            );
            await db.SaveChangesAsync();
        }

        // Bảng tồn kho hiện tại Inv_InventoryBalance (nguồn báo cáo RptInvBalanceSerial.cshtml)
        if (!await db.InvBalances.AnyAsync())
        {
            db.InvBalances.AddRange(
                new InvInventoryBalance { InvCode = "HUNGYEN", PartCode = "SV-VG111", QtyTotalOK = 2, QtyAvailOK = 2, QtyPlanTotal = 2, QtyPlanAvail = 2, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new InvInventoryBalance { InvCode = "HUNGYEN", PartCode = "SV-VG514", QtyTotalOK = 2, QtyAvailOK = 2, QtyPlanTotal = 2, QtyPlanAvail = 2, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new InvInventoryBalance { InvCode = "THUYNGUYEN", PartCode = "SU-C108", QtyTotalOK = 2, QtyAvailOK = 2, QtyPlanTotal = 2, QtyPlanAvail = 2, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new InvInventoryBalance { InvCode = "HUNGYEN", PartCode = "SU-C108", QtyTotalOK = 50, QtyAvailOK = 50, QtyPlanTotal = 60, QtyPlanAvail = 60, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        // Sổ cái phát sinh Inv_InventoryTransaction (nguồn chuẩn tính TotalQtyIn / TotalQtyOut của RptInvInventoryBalanceMonth)
        if (!await db.InvTransactions.AnyAsync())
        {
            db.InvTransactions.AddRange(
                new InvInventoryTransaction { AutoId = "TX20260001", InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG111", QtyChTotalOK = 40, QtyPlanChTotal = 40, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryInFG_Approve", RefType = "INVF_INVENTORYINFG", RefCode00 = "IN20260001", Remark = "Nhập kho thành phẩm trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" },
                new InvInventoryTransaction { AutoId = "TX20260002", InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG111", QtyChTotalOK = -25, QtyPlanChTotal = -25, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryOutFG_Approve", RefType = "INVF_INVENTORYOUTFG", RefCode00 = "OUT20260001", Remark = "Xuất kho đại lý trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" },
                new InvInventoryTransaction { AutoId = "TX20260003", InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG514", QtyChTotalOK = 35, QtyPlanChTotal = 35, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryInFG_Approve", RefType = "INVF_INVENTORYINFG", RefCode00 = "IN20260001", Remark = "Nhập kho thành phẩm trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" },
                new InvInventoryTransaction { AutoId = "TX20260004", InvCode = InvConst.DefaultInvCode, PartCode = "SV-VG514", QtyChTotalOK = -15, QtyPlanChTotal = -15, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryOutFG_Approve", RefType = "INVF_INVENTORYOUTFG", RefCode00 = "OUT20260001", Remark = "Xuất kho đại lý trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" },
                new InvInventoryTransaction { AutoId = "TX20260005", InvCode = InvConst.DefaultInvCode, PartCode = "SU-C108", QtyChTotalOK = 15, QtyPlanChTotal = 15, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryInFG_Approve", RefType = "INVF_INVENTORYINFG", RefCode00 = "IN20260001", Remark = "Nhập kho thành phẩm trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" },
                new InvInventoryTransaction { AutoId = "TX20260006", InvCode = InvConst.DefaultInvCode, PartCode = "SU-C108", QtyChTotalOK = -10, QtyPlanChTotal = -10, CreateDTimeSv = nowStr, CreateBySv = "minitrace", FunctionName = "InvFInventoryOutFG_Approve", RefType = "INVF_INVENTORYOUTFG", RefCode00 = "OUT20260001", Remark = "Xuất kho đại lý trong kỳ", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        // Seed bổ sung Wave 3: phiếu nhập/xuất PENDING (cho Update / Approve) & thêm dải serial/hộp mẫu
        for (var i = 13; i <= 18; i++)
        {
            var sAct = $"{InvConst.PrefixSerial}VGC2026{i:0000}";
            if (!await db.InvSecrets.AnyAsync(s => s.SerialNo_Actual == sAct))
                db.InvSecrets.Add(new InvInventorySecret { SerialNo_Actual = sAct, SecretNo = $"SEC{20260000 + i}", Remark = "Kho sinh số mẫu Wave 3", CreateBy = "system", LogLUDTime = nowStr });
        }
        for (var i = 11; i <= 16; i++)
        {
            var bNo = $"{InvConst.PrefixBox}B{i:0000}";
            if (!await db.InvBoxes.AnyAsync(b => b.BoxNo == bNo))
                db.InvBoxes.Add(new InvInventoryBox { BoxNo = bNo, SecretNo = $"BSEC{20260000 + i}", Remark = "Kho sinh mã hộp Wave 3", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" });
        }
        if (!await db.InvInFGs.AnyAsync(x => x.IF_InvInFGNo == "IN20260002"))
        {
            db.InvInFGs.Add(new InvFInventoryInFG
            {
                IF_InvInFGNo = "IN20260002", FormInType = InvConst.FormInType.Manual, InvInType = "FG",
                DLCode = InvConst.DefaultDlCode, InvCode = InvConst.DefaultInvCode, PMType = "SU",
                CreateDTimeSv = nowStr, CreateBySv = "minitrace",
                LUDTime = nowStr, LUBy = "minitrace",
                IF_InvInFGStatus = InvConst.DocStatus.Pending, Remark = "Phiếu nhập kho Sứ chờ duyệt (mẫu Wave 3)",
                CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
            });
            db.InvInFGDtls.Add(new InvFInventoryInFGDtl
            {
                IF_InvInFGNo = "IN20260002", PartCode = "SU-C108", Qty = 5,
                ProductionDate = today, IF_InvInFGStatusDtl = InvConst.DocStatus.Pending,
                CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
            });
        }
        if (!await db.InvOutFGs.AnyAsync(x => x.IF_InvOutFGNo == "OUT20260002"))
        {
            db.InvOutFGs.Add(new InvFInventoryOutFG
            {
                IF_InvOutFGNo = "OUT20260002", FormOutType = InvConst.FormOutType.KhongMaVach, InvOutType = "FG",
                InvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode, PMType = "SU",
                CreateDTimeSv = nowStr, CreateBySv = "minitrace",
                LUDTime = nowStr, LUBy = "minitrace",
                IF_InvOutFGStatus = InvConst.DocStatus.Pending, Remark = "Phiếu xuất kho không mã vạch chờ duyệt (mẫu Wave 3)",
                CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
            });
            db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
            {
                IF_InvOutFGNo = "OUT20260002", PartCode = "SU-C108", Qty = 3,
                IF_InvOutFGStatusDtl = InvConst.DocStatus.Pending,
                CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
            });
        }
        // Seed bổ sung Wave 4: thêm dải serial mẫu (19..24) & serial đã ghép SP sẵn sàng đóng thùng bộ (SerialNoCanNo)
        for (var i = 19; i <= 24; i++)
        {
            var sAct = $"{InvConst.PrefixSerial}VGC2026{i:0000}";
            if (!await db.InvSecrets.AnyAsync(s => s.SerialNo_Actual == sAct))
                db.InvSecrets.Add(new InvInventorySecret { SerialNo_Actual = sAct, SecretNo = $"SEC{20260000 + i}", Remark = "Kho sinh số mẫu Wave 4", CreateBy = "system", LogLUDTime = nowStr });
        }
        var sReadyCan = $"{InvConst.PrefixSerial}VGC20260025";
        if (!await db.InvSecrets.AnyAsync(s => s.SerialNo_Actual == sReadyCan))
            db.InvSecrets.Add(new InvInventorySecret { SerialNo_Actual = sReadyCan, SecretNo = "SEC20260025", Remark = "Serial đã map SP chờ đóng thùng (Wave 4)", CreateBy = "system", LogLUDTime = nowStr });
        if (!await db.InvBalanceSerials.AnyAsync(s => s.SerialNo_Actual == sReadyCan))
        {
            db.InvBalanceSerials.Add(new InvInventoryBalanceSerial
            {
                InvCode = InvConst.DefaultInvCode, OriginalInvCode = InvConst.DefaultInvCode, DLCode = InvConst.DefaultDlCode,
                PartCode = "SU-C108", PMType = "SU", SerialNo = sReadyCan, SerialNo_Actual = sReadyCan,
                SecretNo = "SEC20260025", BoxNo = sReadyCan, CanNo = "",
                PackageDate = nowStr, ProductionDate = today,
                BlockStatus = "0", FlagNG = "0", FlagMap = "1", FlagUI = "1", FlagSales = "0", FlagBox = "0", FlagCan = "0",
                FormInType = InvConst.FormInType.Manual, IF_InvInFGNo = null,
                CreateDTimeSv = nowStr, CreateBySv = "minitrace", InvDTime = nowStr, InvBy = "minitrace",
                LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system", UpdateBy = "system"
            });
        }

        // Seed Wave 6 Final: SysGroup, SysUser, SysModule, SysAccess, SysUserInGroup, Mst_Province, Mst_District, Mst_NotifyForSearch
        if (!await db.SysGroups.AnyAsync())
        {
            db.SysGroups.AddRange(
                new SysGroup { Code = "ADMIN", DLCode = "HUNGYEN", Description = "Quản trị hệ thống InBrand", Enable = true, FlagActive = "1", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysGroup { Code = "KCS_SX", DLCode = "THUYNGUYEN", Description = "Tổ KCS sản xuất & đóng gói", Enable = true, FlagActive = "1", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysGroup { Code = "DL_VIEW", DLCode = "TIENSON", Description = "Nhóm xem báo cáo đại lý", Enable = false, FlagActive = "0", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.SysUsers.AnyAsync())
        {
            db.SysUsers.AddRange(
                new SysUser { Code = "admin", UserType = "ADMIN", DLCode = "HUNGYEN", Email = "admin@viglacera.vn", FullName = "Quản trị viên hệ thống", PhoneNo = "02435536666", SysAdmin = true, Enable = true, Lockout = false, Language = "VI-VN", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUser { Code = "kcs01", UserType = "USER", DLCode = "HUNGYEN", Email = "kcs01@viglacera.vn", FullName = "Nguyễn Văn An (KCS Hưng Yên)", PhoneNo = "0912000001", SysAdmin = false, Enable = true, Lockout = false, Language = "VI-VN", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUser { Code = "kcs02", UserType = "USER", DLCode = "THUYNGUYEN", Email = "kcs02@viglacera.vn", FullName = "Trần Thị Bình (KCS Thủy Nguyên)", PhoneNo = "0912000002", SysAdmin = false, Enable = true, Lockout = false, Language = "VI-VN", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUser { Code = "dlhn01", UserType = "USER", DLCode = "TIENSON", Email = "dlhn01@viglacera.vn", FullName = "Lê Văn Cường (Ngừng hoạt động)", PhoneNo = "0912000003", SysAdmin = false, Enable = false, Lockout = false, Language = "VI-VN", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.SysModules.AnyAsync())
        {
            db.SysModules.AddRange(
                new SysModule { Code = "MNU_INV_BALANCE_SERIAL", Title = "Quản lý kho thông tin xác thực", Description = "Quét ghép Serial - Hộp - Thùng - Xuất kho", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "MNU_INV_IN_FG", Title = "Phiếu nhập kho thành phẩm", Description = "Quản lý nhập kho thành phẩm & Import Excel", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "MNU_INV_OUT_FG", Title = "Phiếu xuất kho thành phẩm", Description = "Quản lý xuất kho & duyệt phiếu", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "MNU_MST_PART", Title = "Danh mục sản phẩm", Description = "Quản lý Mst_Part", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "MNU_MST_DEALER", Title = "Danh mục đơn vị", Description = "Quản lý Mst_Dealer", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "MNU_SYS_GROUP", Title = "Quản lý nhóm người dùng", Description = "Phân quyền người dùng & module", ModuleType = "MENU", ParentCode = "ROOT", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "BTN_QL_NHOM_NGUOI_DUNG_CHI_TIET", Title = "Chi tiết nhóm người dùng", Description = "Nút xem chi tiết nhóm", ModuleType = "BUTTON", ParentCode = "MNU_SYS_GROUP", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "BTN_QL_NHOM_NGUOI_DUNG_SUA", Title = "Sửa nhóm người dùng", Description = "Nút sửa nhóm", ModuleType = "BUTTON", ParentCode = "MNU_SYS_GROUP", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysModule { Code = "BTN_PN_KHO_TP_IMPORT_EXCEL", Title = "Import Excel phiếu nhập kho TP", Description = "Nút nhập Excel chi tiết phiếu nhập", ModuleType = "BUTTON", ParentCode = "MNU_INV_IN_FG", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.SysAccesses.AnyAsync())
        {
            db.SysAccesses.AddRange(
                new SysAccess { GroupCode = "ADMIN", ModuleCode = "MNU_INV_BALANCE_SERIAL", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysAccess { GroupCode = "ADMIN", ModuleCode = "MNU_INV_IN_FG", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysAccess { GroupCode = "ADMIN", ModuleCode = "MNU_INV_OUT_FG", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysAccess { GroupCode = "ADMIN", ModuleCode = "MNU_SYS_GROUP", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysAccess { GroupCode = "KCS_SX", ModuleCode = "MNU_INV_BALANCE_SERIAL", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.SysUserInGroups.AnyAsync())
        {
            db.SysUserInGroups.AddRange(
                new SysUserInGroup { GroupCode = "ADMIN", UserCode = "admin", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUserInGroup { GroupCode = "ADMIN", UserCode = "kcs01", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUserInGroup { GroupCode = "KCS_SX", UserCode = "kcs01", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUserInGroup { GroupCode = "KCS_SX", UserCode = "kcs02", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new SysUserInGroup { GroupCode = "DL_VIEW", UserCode = "dlhn01", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MstProvinces.AnyAsync())
        {
            db.MstProvinces.AddRange(
                new MstProvince { ProvinceCode = "HN", ProvinceName = "Hà Nội", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstProvince { ProvinceCode = "HCM", ProvinceName = "TP. Hồ Chí Minh", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstProvince { ProvinceCode = "HY", ProvinceName = "Hưng Yên", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstProvince { ProvinceCode = "HP", ProvinceName = "Hải Phòng", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstProvince { ProvinceCode = "BN", ProvinceName = "Bắc Ninh", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MstDistricts.AnyAsync())
        {
            db.MstDistricts.AddRange(
                new MstDistrict { ProvinceCode = "HN", DistrictCode = "CG", DistrictName = "Quận Cầu Giấy", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HN", DistrictCode = "DD", DistrictName = "Quận Đống Đa", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HN", DistrictCode = "TX", DistrictName = "Quận Thanh Xuân", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HCM", DistrictCode = "Q1", DistrictName = "Quận 1", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HCM", DistrictCode = "Q10", DistrictName = "Quận 10", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HY", DistrictCode = "MH", DistrictName = "Thị xã Mỹ Hào", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HY", DistrictCode = "VG", DistrictName = "Huyện Văn Giang", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "HP", DistrictCode = "TN", DistrictName = "Huyện Thủy Nguyên", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" },
                new MstDistrict { ProvinceCode = "BN", DistrictCode = "TS", DistrictName = "Thành phố Từ Sơn", FlagActive = "1", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.MstNotifyForSearches.AnyAsync())
        {
            db.MstNotifyForSearches.AddRange(
                new MstNotifyForSearch
                {
                    NotiFSNo = "NOTI20260001",
                    NetworkID = "VGLA",
                    OrgID = "VIGLACERA",
                    NotifyDesc = "đang triển khai chương trình kích hoạt bảo hành điện tử & quay số trúng thưởng Viglacera 2026. Quý khách vui lòng xác thực tem chính hãng để nhận ưu đãi.",
                    EffDateStart = "2026-01-01",
                    EffDateEnd = "2026-12-31",
                    FlagActive = "1",
                    Remark = "Khuyến mãi kích hoạt tem chính hãng",
                    CreateDTimeUTC = nowStr,
                    CreateBy = "system",
                    LUDTimeUTC = nowStr,
                    LUBy = "system",
                    LogLUDTimeUTC = nowStr,
                    LogLUBy = "system"
                },
                new MstNotifyForSearch
                {
                    NotiFSNo = "NOTI20260002",
                    NetworkID = "VGLA",
                    OrgID = "VIGLACERA",
                    NotifyDesc = "Chương trình ưu đãi bảo hành mở rộng dòng sản phẩm Sen vòi & Sứ vệ sinh Nano.",
                    EffDateStart = "2025-01-01",
                    EffDateEnd = "2025-12-31",
                    FlagActive = "0",
                    Remark = "Chương trình đã hết hạn",
                    CreateDTimeUTC = nowStr,
                    CreateBy = "system",
                    LUDTimeUTC = nowStr,
                    LUBy = "system",
                    LogLUDTimeUTC = nowStr,
                    LogLUBy = "system"
                }
            );
        }
        await db.SaveChangesAsync();
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var def = TenantContext.DefaultOrgId;
        var sql = new List<string>
        {
            "CREATE SCHEMA IF NOT EXISTS minitrace",
            "CREATE TABLE IF NOT EXISTS minitrace.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"Name\" text NOT NULL DEFAULT '', \"ApiKey\" text NOT NULL DEFAULT '', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Orgs_ApiKey\" ON minitrace.\"Orgs\" (\"ApiKey\")",
        };

        // Tự động tạo bảng & bổ sung cột còn thiếu cho toàn bộ entity EF Core (gồm cả 16 bảng iNOS.InBrand)
        foreach (var et in db.Model.GetEntityTypes())
        {
            var tableName = et.GetTableName();
            if (string.IsNullOrWhiteSpace(tableName) || string.Equals(tableName, "Orgs", StringComparison.OrdinalIgnoreCase)) continue;
            var schema = et.GetSchema() ?? "minitrace";
            var storeId = StoreObjectIdentifier.Table(tableName, et.GetSchema());
            var props = et.GetProperties().ToList();

            var colDefs = new List<string>();
            foreach (var p in props)
            {
                var colName = p.GetColumnName(storeId) ?? p.Name;
                var pgType = MapPostgresType(p.ClrType);
                if (p.IsPrimaryKey() && p.ClrType == typeof(int))
                    colDefs.Add($"\"{colName}\" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY");
                else if (p.IsPrimaryKey())
                    colDefs.Add($"\"{colName}\" {pgType} NOT NULL PRIMARY KEY");
                else
                {
                    var notNull = !p.IsNullable ? $" NOT NULL DEFAULT {DefaultPostgresLiteral(p.ClrType, def)}" : "";
                    colDefs.Add($"\"{colName}\" {pgType}{notNull}");
                }
            }
            sql.Add($"CREATE TABLE IF NOT EXISTS {schema}.\"{tableName}\" ({string.Join(", ", colDefs)})");

            foreach (var p in props)
            {
                if (p.IsPrimaryKey()) continue;
                var colName = p.GetColumnName(storeId) ?? p.Name;
                var pgType = MapPostgresType(p.ClrType);
                var notNull = !p.IsNullable ? $" NOT NULL DEFAULT {DefaultPostgresLiteral(p.ClrType, def)}" : "";
                sql.Add($"ALTER TABLE {schema}.\"{tableName}\" ADD COLUMN IF NOT EXISTS \"{colName}\" {pgType}{notNull}");
            }
        }

        foreach (var s in sql) try { await db.Database.ExecuteSqlRawAsync(s); } catch { }
    }

    private static string MapPostgresType(Type clrType)
    {
        var t = Nullable.GetUnderlyingType(clrType) ?? clrType;
        if (t == typeof(int) || t.IsEnum) return "integer";
        if (t == typeof(long)) return "bigint";
        if (t == typeof(bool)) return "boolean";
        if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return "double precision";
        if (t == typeof(Guid)) return "uuid";
        if (t == typeof(DateTime)) return "timestamp";
        return "text";
    }

    private static string DefaultPostgresLiteral(Type clrType, Guid defaultOrgId)
    {
        var t = Nullable.GetUnderlyingType(clrType) ?? clrType;
        if (t == typeof(int) || t == typeof(long) || t.IsEnum) return "0";
        if (t == typeof(bool)) return "false";
        if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return "0.0";
        if (t == typeof(Guid)) return $"'{defaultOrgId}'";
        if (t == typeof(DateTime)) return "now()";
        return "''";
    }
}
