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
            };
            foreach (var (code, name) in errs)
                db.InvErrMaps.Add(new InvErrMapInInventory { ErrMapCode = code, ErrMapName = name, Remark = "Seed từ Const.Biz.cs", CreateBy = "system", LogLUDTime = nowStr, LogLUBy = "system" });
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
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var def = TenantContext.DefaultOrgId;
        var tables = new[] { "Products", "Units", "Events" };
        var sql = new List<string>
        {
            "CREATE TABLE IF NOT EXISTS minitrace.\"Orgs\" (\"Id\" uuid PRIMARY KEY, \"Name\" text NOT NULL DEFAULT '', \"ApiKey\" text NOT NULL DEFAULT '', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Orgs_ApiKey\" ON minitrace.\"Orgs\" (\"ApiKey\")",
        };
        foreach (var t in tables) sql.Add($"ALTER TABLE minitrace.\"{t}\" ADD COLUMN IF NOT EXISTS \"OrgId\" uuid NOT NULL DEFAULT '{def}'");
        foreach (var s in sql) try { await db.Database.ExecuteSqlRawAsync(s); } catch { }
    }
}
