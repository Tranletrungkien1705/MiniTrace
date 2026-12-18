using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using MiniTrace.Models;

namespace MiniTrace.Data;

/// <summary>
/// Khởi tạo và đồng bộ lược đồ + dữ liệu mẫu cho SQLite &amp; Neon PostgreSQL (idempotent).
/// </summary>
public static class Seeder
{
    /// <summary>Chạy di trú lược đồ và nạp dữ liệu mẫu chuẩn GS1 / iNOS InBrand.</summary>
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAsync(db);

        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
        {
            db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = Environment.GetEnvironmentVariable("MINITRACE_DEFAULT_ORG_NAME") ?? "Viglacera × InBrand Trace", ApiKey = TenantContext.DefaultApiKey });
            await db.SaveChangesAsync();
        }
        await SeedTraceProductsAndUnitsAsync(db);

        await SeedInventoryInBrandAsync(db);
        await SeedWave7EnterpriseDataAsync(db);
        await TraceClosingSeeder.SeedAsync(db);
        await ApprovalMatrixAndAuditSeeder.SeedAsync(db);
        await LotGenealogySeeder.SeedAsync(db);
        await ScrubLegacyBrandStringsAsync(db);
    }

    /// <summary>Dọn sạch mọi chuỗi thương hiệu cũ (idocNet/eCore) còn sót trong dữ liệu DB đã seed từ các phiên bản trước.</summary>
    private static async Task ScrubLegacyBrandStringsAsync(AppDbContext db)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var isPg = db.Database.IsNpgsql();
            var schemaPrefix = isPg ? "minitrace." : "";
            var targets = new (string Table, string Col)[]
            {
                ("Orgs", "Name"),
                ("Products", "Manufacturer"),
                ("Inv_InventoryBalanceSerial", "SerialNo"),
                ("Inv_InventoryBalanceSerial", "SerialNo_Actual"),
                ("Inv_InventoryBalanceSerial", "BoxNo"),
                ("Inv_InventoryBalanceSerial", "Remark"),
                ("Mst_NNT", "NNTFullName"),
                ("Mst_NNT", "ContactEmail"),
                ("Mst_Agent", "AgentName"),
                ("Mst_Part", "PartName"),
            };
            foreach (var (tbl, col) in targets)
            {
                await using var cmd = conn.CreateCommand();
                var pOld = cmd.CreateParameter(); pOld.ParameterName = "@old"; pOld.Value = "idocNet";
                var pNew = cmd.CreateParameter(); pNew.ParameterName = "@rep"; pNew.Value = "VinaCore";
                cmd.Parameters.Add(pOld);
                cmd.Parameters.Add(pNew);
                cmd.CommandText = isPg
                    ? $"UPDATE {schemaPrefix}\"{tbl}\" SET \"{col}\" = regexp_replace(\"{col}\", 'idocnet', @rep, 'gi') WHERE \"{col}\" ILIKE '%idocnet%'"
                    : $"UPDATE \"{tbl}\" SET \"{col}\" = REPLACE(\"{col}\", @old, @rep) WHERE LOWER(\"{col}\") LIKE '%idocnet%'";
                try
                {
                    await cmd.ExecuteNonQueryAsync();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceWarning($"[MiniTrace.Seeder] Bỏ qua dọn chuỗi cũ cho {tbl}.{col}: {ex.Message}");
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    /// <summary>Nạp 14 sản phẩm GS1 và 16 đơn vị truy xuất phủ đủ 8 giai đoạn CTE/KDE.</summary>
    private static async Task SeedTraceProductsAndUnitsAsync(AppDbContext db)
    {
        var catalog = new (string Code, string Name, string Origin, string Manufacturer)[]
        {
            ("8930001001", "Gạo ST25 túi 5kg", "Sóc Trăng", "HTX Lúa gạo ST"),
            ("893501110001", "Vòi chậu nóng lạnh Viglacera VG111", "Hưng Yên", "Viglacera Sen Vòi"),
            ("893501110002", "Sen tắm cây nhiệt độ VG514", "Hưng Yên", "Viglacera Sen Vòi"),
            ("893501110003", "Bàn cầu 1 khối Viglacera V199 Men Nano", "Hải Phòng", "Viglacera Sứ Thủy Nguyên"),
            ("893501110004", "Chậu rửa đặt bàn Viglacera V50", "Bắc Ninh", "Viglacera Sứ Tiên Sơn"),
            ("893501110005", "Gạch Granite Eurotile 60x60cm", "Bà Rịa - Vũng Tàu", "Viglacera Eurotile"),
            ("893600210001", "Cà phê Arabica Cầu Đất rang mộc 500g", "Lâm Đồng", "Nông trại Cầu Đất Farm"),
            ("893600210002", "Nước mắm nhĩ Phú Quốc 40° đạm 500ml", "Kiên Giang", "Nhà thùng Khải Hoàn"),
            ("893600210003", "Chè Tân Cương đặc biệt 250g", "Thái Nguyên", "HTX Chè Hảo Đạt"),
            ("893600210004", "Hồ tiêu đen hữu cơ Chư Sê 200g", "Gia Lai", "HTX Tiêu Chư Sê"),
            ("893600210005", "Mật ong hoa nhãn Hưng Yên 500ml", "Hưng Yên", "HTX Ong Phố Hiến"),
            ("893600210006", "Vải thiều Lục Ngạn GlobalGAP hộp 2kg", "Bắc Giang", "HTX Nông sản Lục Ngạn"),
            ("893600210007", "Tôm sú sinh thái Cà Mau IQF 1kg", "Cà Mau", "Thủy sản Minh Phú"),
            ("893600210008", "Yến sào Khánh Hòa tinh chế 100g", "Khánh Hòa", "Sanest Khánh Hòa")
        };

        var existingCodes = (await db.Products.AsNoTracking().Select(p => p.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, name, origin, mfg) in catalog)
        {
            if (!existingCodes.Contains(code))
                db.Products.Add(new Product { Code = code, Name = name, Origin = origin, Manufacturer = mfg });
        }
        await db.SaveChangesAsync();

        var prodByCode = (await db.Products.AsNoTracking().ToListAsync()).ToDictionary(p => p.Code, p => p, StringComparer.OrdinalIgnoreCase);

        if (!await db.Units.AnyAsync(u => u.Code == "89DEMO0001AB") && prodByCode.TryGetValue("8930001001", out var p0))
        {
            db.Units.Add(new TraceUnit
            {
                ProductId = p0.Id, LotNo = "L2026-001", Code = "89DEMO0001AB",
                Events =
                [
                    new TraceEvent { Type = EventType.Produced, Location = "Sóc Trăng", Actor = "HTX Lúa gạo ST", OccurredAt = DateTime.Now.AddDays(-20), Note = "Thu hoạch + xay xát" },
                    new TraceEvent { Type = EventType.QualityChecked, Location = "PTN Cần Thơ", Actor = "TT Kiểm định NN", OccurredAt = DateTime.Now.AddDays(-18), Note = "Đạt VietGAP" },
                    new TraceEvent { Type = EventType.Packed, Location = "Nhà máy Sóc Trăng", Actor = "HTX Lúa gạo ST", OccurredAt = DateTime.Now.AddDays(-15), Note = "Đóng túi hút chân không 5kg" },
                    new TraceEvent { Type = EventType.Warehoused, Location = "Kho Trung tâm Cần Thơ", Actor = "Kho Nông sản ĐBSCL", OccurredAt = DateTime.Now.AddDays(-12), Note = "Nhập kho thành phẩm" },
                    new TraceEvent { Type = EventType.Shipped, Location = "Sóc Trăng → TP.HCM", Actor = "GHTK Logistics", OccurredAt = DateTime.Now.AddDays(-10), Note = "Xe lạnh chuyên dụng" },
                    new TraceEvent { Type = EventType.Received, Location = "Siêu thị Q.1 TP.HCM", Actor = "Co.opmart", OccurredAt = DateTime.Now.AddDays(-8), Note = "Đại lý đã kiểm nhận đủ lô" },
                ]
            });
            await db.SaveChangesAsync();
        }

        // 15 đơn vị truy xuất bổ sung phủ đủ 8 giai đoạn GS1 (Produced -> Sold)
        var unitSpecs = new (string Code, string ProdCode, string Lot, int MaxStage, string Note)[]
        {
            ("89VGC2026001", "893501110001", "LOT-VG111-01", 7, "Đã kích hoạt bảo hành cho khách hàng"),
            ("89VGC2026002", "893501110002", "LOT-VG514-01", 7, "Đã bán tại Showroom Hải Linh"),
            ("89VGC2026003", "893501110003", "LOT-V199-01",  6, "Đang bày bán tại Showroom Q.10"),
            ("89VGC2026004", "893501110004", "LOT-V50-01",   6, "Trưng bày đại lý Cường Quốc"),
            ("89VGC2026005", "893501110005", "LOT-EUR-01",   5, "Đã giao tới Đại lý Minh Khai"),
            ("89VGC2026006", "893600210001", "LOT-CDF-02",   5, "Đã nhận tại Chuỗi bán lẻ WinMart"),
            ("89VGC2026007", "893600210002", "LOT-PQ-04",    4, "Đang vận chuyển tuyến Kiên Giang - HN"),
            ("89VGC2026008", "893600210003", "LOT-TC-03",    4, "Đang giao vận đến Kho Hưng Yên"),
            ("89VGC2026009", "893600210004", "LOT-CS-01",    3, "Lưu kho trung tâm Hưng Yên"),
            ("89VGC2026010", "893600210005", "LOT-HY-02",    3, "Đã nhập kho đạt chuẩn OCOP 4 sao"),
            ("89VGC2026011", "893600210006", "LOT-LN-05",    2, "Đóng thùng carton GlobalGAP 2kg"),
            ("89VGC2026012", "893600210007", "LOT-CM-02",    2, "Đóng gói IQF gắn tem truy xuất QR"),
            ("89VGC2026013", "893600210008", "LOT-KH-01",    1, "Đã kiểm định hàm lượng dinh dưỡng"),
            ("89VGC2026014", "893501110001", "LOT-VG111-02", 1, "Kiểm tra áp lực thủy tĩnh KCS đạt"),
            ("89VGC2026015", "893501110003", "LOT-V199-02",  0, "Mới xuất xưởng dây chuyền nung Nano")
        };

        var existingUnitCodes = (await db.Units.AsNoTracking().Select(u => u.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stageMeta = new (string Loc, string Actor, string Note)[]
        {
            ("Nhà máy sản xuất", "Tổ SX & Dây chuyền", "Khởi tạo lô sản xuất chuẩn GS1"),
            ("Phòng Lab KCS", "TT Kiểm định chất lượng", "Đạt chứng nhận QCVN & VietGAP"),
            ("Xưởng Đóng gói", "Tổ Đóng gói InBrand", "Gắn tem QR & đóng thùng tiêu chuẩn"),
            ("Kho Trung tâm Hưng Yên", "Thủ kho thành phẩm", "Nhập kho quản lý tồn theo Serial"),
            ("Tuyến Bắc - Nam", "Đội xe Logistics InBrand", "Xuất kho vận chuyển theo đơn"),
            ("Đại lý cấp 1", "Hệ thống Đại lý ủy quyền", "Đại lý kiểm đếm và nhận hàng"),
            ("Showroom / Siêu thị", "Điểm bán lẻ chính hãng", "Niêm yết bày bán trên kệ"),
            ("Người tiêu dùng", "Khách hàng cuối", "Quét tem QR & kích hoạt bảo hành")
        };

        var unitIndex = 0;
        foreach (var spec in unitSpecs)
        {
            unitIndex++;
            if (existingUnitCodes.Contains(spec.Code) || !prodByCode.TryGetValue(spec.ProdCode, out var prod))
                continue;

            var events = new List<TraceEvent>();
            var baseDay = -25 - unitIndex;
            for (var st = 0; st <= spec.MaxStage; st++)
            {
                var meta = stageMeta[st];
                events.Add(new TraceEvent
                {
                    Type = (EventType)st,
                    Location = st == 0 ? (prod.Origin ?? meta.Loc) : meta.Loc,
                    Actor = st == 0 ? (prod.Manufacturer ?? meta.Actor) : meta.Actor,
                    OccurredAt = DateTime.Now.AddDays(baseDay + st * 2).AddHours(st),
                    Note = st == spec.MaxStage ? spec.Note : meta.Note
                });
            }
            db.Units.Add(new TraceUnit
            {
                ProductId = prod.Id,
                LotNo = spec.Lot,
                Code = spec.Code,
                CreatedAt = DateTime.Now.AddDays(baseDay),
                Events = events
            });
        }
        await db.SaveChangesAsync();

        // Lô mẫu có trạng thái cảnh báo thu hồi (FlagRecall = "1") phục vụ kiểm định quy trình thu hồi & cảnh báo người tiêu dùng
        if (!await db.Units.AnyAsync(u => u.Code == "89VGC2026016") && prodByCode.TryGetValue("893501110002", out var recallProd))
        {
            db.Units.Add(new TraceUnit
            {
                ProductId = recallProd.Id,
                LotNo = "LOT-VG514-RC",
                Code = "89VGC2026016",
                CreatedAt = DateTime.Now.AddDays(-12),
                FlagRecall = "1",
                RecallReason = "Thu hồi kiểm tra van ổn nhiệt lô 04/2026 — Quý khách vui lòng ngừng sử dụng và liên hệ điểm bán hoặc hotline để đổi mới miễn phí.",
                RecalledAt = DateTime.Now.AddDays(-1),
                RecalledBy = "kcs01",
                Events =
                [
                    new TraceEvent { Type = EventType.Produced, Location = recallProd.Origin ?? "Hưng Yên", Actor = recallProd.Manufacturer ?? "Viglacera Sen Vòi", OccurredAt = DateTime.Now.AddDays(-12), Note = "Xuất xưởng dây chuyền mạ PVD" },
                    new TraceEvent { Type = EventType.QualityChecked, Location = "Phòng Lab KCS", Actor = "TT Kiểm định chất lượng", OccurredAt = DateTime.Now.AddDays(-11), Note = "Kiểm tra thông số ban đầu" },
                    new TraceEvent { Type = EventType.Warehoused, Location = "Kho Trung tâm Hưng Yên", Actor = "Thủ kho thành phẩm", OccurredAt = DateTime.Now.AddDays(-9), Note = "Nhập kho thành phẩm" },
                    new TraceEvent { Type = EventType.Shipped, Location = "Tuyến Hưng Yên - Hà Nội", Actor = "Đội xe Logistics", OccurredAt = DateTime.Now.AddDays(-6), Note = "Vận chuyển tới đại lý" },
                    new TraceEvent { Type = EventType.Received, Location = "Đại lý Cường Quốc Hà Nội", Actor = "Hệ thống Đại lý ủy quyền", OccurredAt = DateTime.Now.AddDays(-4), Note = "Đã thông báo cách ly & thu hồi lô" }
                ]
            });
            await db.SaveChangesAsync();
        }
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
                        try { await alterCmd.ExecuteNonQueryAsync(); }
                        catch (Exception ex) { Console.Error.WriteLine($"[MiniTrace.Seeder] Skip SQLite ALTER {tableName}.{colName}: {ex.Message}"); }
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
        // Loại bảo hành mẫu (tenant VGLA) chỉ nạp cho môi trường demo; đặt MINITRACE_SEED_DEMO=0 để tắt.
        if (Environment.GetEnvironmentVariable("MINITRACE_SEED_DEMO") != "0" && !await db.MstPartWarrantyTypes.AnyAsync())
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

    /// <summary>
    /// Nạp bổ sung dữ liệu doanh nghiệp Việt Nam phong phú cho Đại lý, Serial, Chứng từ kho
    /// và 4 màn hình cuối (Pickup, Contact, Login, Scripts) mà vẫn bảo toàn toàn bộ 34+ xUnit tests.
    /// </summary>
    private static async Task SeedWave7EnterpriseDataAsync(AppDbContext db)
    {
        var nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var today = DateTime.Now.ToString("yyyy-MM-dd");

        // 1. Mở rộng Mst_Agent lên 10 đại lý (cùng 3 Mst_Dealer = 13 đơn vị/đại lý)
        var extraAgents = new (string Code, string Prov, string Dist, string Name, string Addr)[]
        {
            ("DL-HN02", "HN", "DD", "Đại lý Minh Khai Hà Nội", "218 Tây Sơn, Đống Đa, Hà Nội"),
            ("DL-HN03", "HN", "TX", "Showroom Viglacera Thanh Xuân", "105 Khuất Duy Tiến, Thanh Xuân, Hà Nội"),
            ("DL-HCM01", "HCM", "Q1", "Tổng đại lý Miền Nam Sài Gòn", "88 Nguyễn Huệ, Q.1, TP.HCM"),
            ("DL-HY01", "HY", "MH", "Nhà phân phối Phố Nối Hưng Yên", "Km28 Quốc lộ 5, Mỹ Hào, Hưng Yên"),
            ("DL-HY02", "HY", "VG", "Đại lý Nội thất Ecopark Văn Giang", "KĐT Ecopark, Văn Giang, Hưng Yên"),
            ("DL-HP01", "HP", "TN", "Đại lý Sứ Vệ Sinh Đất Cảng", "36 Đà Nẵng, Thủy Nguyên, Hải Phòng"),
            ("DL-BN01", "BN", "TS", "Trung tâm Vật liệu Xây dựng Kinh Bắc", "Lý Thái Tổ, Từ Sơn, Bắc Ninh"),
            ("DL-BN02", "BN", "TS", "Đại lý Thiết bị Vệ sinh Tiên Sơn", "KCN Tiên Sơn, Từ Sơn, Bắc Ninh")
        };
        var existAgents = (await db.MstAgents.AsNoTracking().Select(a => a.AgentCode).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var ag in extraAgents)
        {
            if (!existAgents.Contains(ag.Code))
            {
                db.MstAgents.Add(new MstAgent
                {
                    AgentCode = ag.Code, ProvinceCode = ag.Prov, DistrictCode = ag.Dist,
                    AgentName = ag.Name, AgentAddress = ag.Addr, FlagActive = "1",
                    CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
                });
            }
        }
        await db.SaveChangesAsync();

        // 2. Bổ sung 8 dòng Serial balance ở kho TIENSON (dải VGC20260031..0038, giữ nguyên 0009..0024 cho tests)
        var existSecrets = (await db.InvSecrets.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existBoxes = (await db.InvBoxes.AsNoTracking().Select(b => b.BoxNo).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existSerials = (await db.InvBalanceSerials.AsNoTracking().Select(s => s.SerialNo_Actual).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (var i = 31; i <= 38; i++)
        {
            var sAct = $"{InvConst.PrefixSerial}VGC2026{i:0000}";
            var bNo = $"{InvConst.PrefixBox}B{i:0000}";
            if (!existSecrets.Contains(sAct))
                db.InvSecrets.Add(new InvInventorySecret { SerialNo_Actual = sAct, SecretNo = $"SEC{20260000 + i}", Remark = "Dải serial nhà máy Tiên Sơn", CreateBy = "system", LogLUDTime = nowStr });
            if (!existBoxes.Contains(bNo))
                db.InvBoxes.Add(new InvInventoryBox { BoxNo = bNo, SecretNo = $"BSEC{20260000 + i}", Remark = "Dải hộp nhà máy Tiên Sơn", LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system" });

            if (!existSerials.Contains(sAct))
            {
                var isSold = i <= 34;
                db.InvBalanceSerials.Add(new InvInventoryBalanceSerial
                {
                    InvCode = "TIENSON", OriginalInvCode = "TIENSON", DLCode = "TIENSON",
                    PartCode = i % 2 == 0 ? "SV-VG514" : "SU-C108",
                    PMType = i % 2 == 0 ? "SV" : "SU",
                    SerialNo = sAct, SerialNo_Actual = sAct,
                    SecretNo = $"SEC{20260000 + i}",
                    BoxNo = i % 2 == 0 ? bNo : "",
                    CanNo = $"THU-TS-{20260000 + ((i - 31) / 2) + 1}",
                    AgentCode = isSold ? "DL-BN01" : "",
                    UserBox = "kcs02", UserCan = "kcs02", UserKCS = "kcs02",
                    ProductionDate = today, PackageDate = today,
                    WarrantyDateStart = i == 31 ? today : null,
                    FlagMap = "0", FlagUI = "1",
                    FlagBox = i % 2 == 0 ? "1" : "0",
                    FlagCan = "1",
                    FlagSales = isSold ? "1" : "0",
                    FormInType = InvConst.FormInType.Auto,
                    IF_InvInFGNo = "IN20260003",
                    FormOutType = isSold ? InvConst.FormOutType.MaVach : null,
                    IF_InvOutFGNo = isSold ? "OUT20260003" : null,
                    CreateDTimeSv = nowStr, InvDTime = nowStr, BoxDTime = nowStr, CanDTime = nowStr,
                    OutDTime = isSold ? nowStr : null,
                    CreateBySv = "minitrace", InvBy = "minitrace", BoxBy = "minitrace", CanBy = "minitrace",
                    OutBy = isSold ? "minitrace" : null,
                    LUDTime = nowStr, LUBy = "minitrace", LogLUDTime = nowStr, LogLUBy = "minitrace", CreateBy = "system", UpdateBy = "system"
                });
            }
        }

        if (!await db.InvBalances.AnyAsync(b => b.InvCode == "TIENSON" && b.PartCode == "SU-C108"))
        {
            db.InvBalances.AddRange(
                new InvInventoryBalance { InvCode = "TIENSON", PartCode = "SU-C108", QtyTotalOK = 24, QtyAvailOK = 24, QtyPlanTotal = 24, QtyPlanAvail = 24, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" },
                new InvInventoryBalance { InvCode = "TIENSON", PartCode = "SV-VG514", QtyTotalOK = 16, QtyAvailOK = 16, QtyPlanTotal = 16, QtyPlanAvail = 16, LogLUDTime = nowStr, LogLUBy = "system", CreateBy = "system", UpdateBy = "system" }
            );
        }
        await db.SaveChangesAsync();

        // 3. Bổ sung 6 phiếu nhập/xuất kho thành phẩm (tổng >= 10 phiếu InFG/OutFG)
        var extraInDocs = new (string No, string Inv, string Dl, string Pm, string Status, string Part, double Qty, string Remark)[]
        {
            ("IN20260003", "TIENSON", "TIENSON", "SU", InvConst.DocStatus.Approve, "SU-C108", 24, "Nhập kho Sứ vệ sinh Tiên Sơn đợt 1"),
            ("IN20260004", "THUYNGUYEN", "THUYNGUYEN", "SU", InvConst.DocStatus.Approve, "SU-C108", 18, "Nhập kho Sứ Thủy Nguyên lô Q2"),
            ("IN20260005", "TIENSON", "TIENSON", "SV", InvConst.DocStatus.Finish, "SV-VG514", 16, "Hoàn tất nhập kho Sen vòi Tiên Sơn")
        };
        foreach (var d in extraInDocs)
        {
            if (!await db.InvInFGs.AnyAsync(x => x.IF_InvInFGNo == d.No))
            {
                db.InvInFGs.Add(new InvFInventoryInFG
                {
                    IF_InvInFGNo = d.No, FormInType = InvConst.FormInType.Auto, InvInType = "FG",
                    DLCode = d.Dl, InvCode = d.Inv, PMType = d.Pm,
                    CreateDTimeSv = nowStr, CreateBySv = "kcs02", ApprDTime = nowStr, ApprBy = "admin",
                    LUDTime = nowStr, LUBy = "admin", IF_InvInFGStatus = d.Status, Remark = d.Remark,
                    CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
                });
                db.InvInFGDtls.Add(new InvFInventoryInFGDtl
                {
                    IF_InvInFGNo = d.No, PartCode = d.Part, Qty = d.Qty, ProductionDate = today,
                    IF_InvInFGStatusDtl = d.Status, CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
                });
            }
        }

        var extraOutDocs = new (string No, string Inv, string Dl, string Pm, string Status, string Part, double Qty, string Remark)[]
        {
            ("OUT20260003", "TIENSON", "TIENSON", "SU", InvConst.DocStatus.Approve, "SU-C108", 4, "Xuất kho đại lý Kinh Bắc theo mã vạch"),
            ("OUT20260004", "THUYNGUYEN", "THUYNGUYEN", "SU", InvConst.DocStatus.Approve, "SU-C108", 6, "Xuất hàng đại lý Đất Cảng Hải Phòng"),
            ("OUT20260005", "TIENSON", "TIENSON", "SV", InvConst.DocStatus.Cancel, "SV-VG514", 2, "Phiếu xuất nháp hủy điều chỉnh")
        };
        foreach (var d in extraOutDocs)
        {
            if (!await db.InvOutFGs.AnyAsync(x => x.IF_InvOutFGNo == d.No))
            {
                db.InvOutFGs.Add(new InvFInventoryOutFG
                {
                    IF_InvOutFGNo = d.No, FormOutType = InvConst.FormOutType.MaVach, InvOutType = "FG",
                    InvCode = d.Inv, DLCode = d.Dl, PMType = d.Pm,
                    CreateDTimeSv = nowStr, CreateBySv = "kcs02",
                    ApprDTime = d.Status == InvConst.DocStatus.Approve ? nowStr : null,
                    ApprBy = d.Status == InvConst.DocStatus.Approve ? "admin" : null,
                    LUDTime = nowStr, LUBy = "admin", IF_InvOutFGStatus = d.Status, Remark = d.Remark,
                    CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
                });
                db.InvOutFGDtls.Add(new InvFInventoryOutFGDtl
                {
                    IF_InvOutFGNo = d.No, PartCode = d.Part, Qty = d.Qty,
                    IF_InvOutFGStatusDtl = d.Status, CreateBy = "system", UpdateBy = "system", LogLUDTime = nowStr, LogLUBy = "system"
                });
            }
        }

        // 4. Đảm bảo mật khẩu mặc định cho SysUser phục vụ Account/Login
        // Chỉ seed ở Development; mật khẩu lấy từ TRACE_SEED_PASSWORD (hoặc sinh ngẫu nhiên) và luôn được băm.
        var isDev = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);
        if (isDev)
        {
            var users = await db.SysUsers.Where(u => u.Password == null || u.Password == "").ToListAsync();
            var seedPw = Environment.GetEnvironmentVariable("TRACE_SEED_PASSWORD");
            foreach (var u in users)
            {
                var pw = string.IsNullOrWhiteSpace(seedPw)
                    ? Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24))
                    : seedPw;
                u.Password = VinaCore.Core.Security.VinaPasswordHash.HashPassword(pw);
            }
        }

        // 5. Thư viện ảnh NetAdvImage (Pickup.aspx)
        if (!await db.NetAdvMediaFolders.AnyAsync())
        {
            db.NetAdvMediaFolders.AddRange(
                new NetAdvMediaFolder { FolderCode = "ROOT", FolderName = "Uploads / FilesUpload (HUNGYEN)", ParentFolderCode = "", DLCode = "HUNGYEN", IsRoot = true, FlagActive = "1", CreateBy = "system", UpdateBy = "system" },
                new NetAdvMediaFolder { FolderCode = "FLD_SP", FolderName = "Hình ảnh Sản phẩm", ParentFolderCode = "ROOT", DLCode = "HUNGYEN", IsRoot = false, FlagActive = "1", CreateBy = "system", UpdateBy = "system" },
                new NetAdvMediaFolder { FolderCode = "FLD_CN", FolderName = "Chứng nhận GS1 & VietGAP", ParentFolderCode = "ROOT", DLCode = "HUNGYEN", IsRoot = false, FlagActive = "1", CreateBy = "system", UpdateBy = "system" },
                new NetAdvMediaFolder { FolderCode = "FLD_TEM", FolderName = "Mẫu Tem QR Chống giả", ParentFolderCode = "ROOT", DLCode = "HUNGYEN", IsRoot = false, FlagActive = "1", CreateBy = "system", UpdateBy = "system" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.NetAdvMediaFiles.AnyAsync())
        {
            static string SvgUri(string bg, string label)
            {
                var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='240' height='160'><rect width='240' height='160' rx='12' fill='{bg}'/><text x='120' y='86' font-family='sans-serif' font-size='15' font-weight='bold' text-anchor='middle' fill='#ffffff'>{label}</text></svg>";
                return "data:image/svg+xml;utf8," + Uri.EscapeDataString(svg);
            }
            db.NetAdvMediaFiles.AddRange(
                new NetAdvMediaFile { FolderCode = "FLD_SP", FileName = "vg111-basin-mixer.svg", Title = "Vòi chậu nóng lạnh VG111", MimeType = "image/svg+xml", SizeBytes = 1240, Url = SvgUri("#065f46", "Viglacera VG111"), FlagActive = "1", CreateBy = "system" },
                new NetAdvMediaFile { FolderCode = "FLD_SP", FileName = "vg514-shower.svg", Title = "Sen tắm cây nhiệt độ VG514", MimeType = "image/svg+xml", SizeBytes = 1280, Url = SvgUri("#047857", "Sen tam VG514"), FlagActive = "1", CreateBy = "system" },
                new NetAdvMediaFile { FolderCode = "FLD_SP", FileName = "su-v199-toilet.svg", Title = "Bàn cầu 1 khối V199 Nano", MimeType = "image/svg+xml", SizeBytes = 1310, Url = SvgUri("#0f766e", "Ban cau V199"), FlagActive = "1", CreateBy = "system" },
                new NetAdvMediaFile { FolderCode = "FLD_CN", FileName = "gs1-vietnam-cert.svg", Title = "Chứng nhận mã số mã vạch GS1", MimeType = "image/svg+xml", SizeBytes = 980, Url = SvgUri("#064e3b", "GS1 Certificate"), FlagActive = "1", CreateBy = "system" },
                new NetAdvMediaFile { FolderCode = "FLD_CN", FileName = "vietgap-st25.svg", Title = "Chứng nhận VietGAP ST25", MimeType = "image/svg+xml", SizeBytes = 990, Url = SvgUri("#15803d", "VietGAP ST25"), FlagActive = "1", CreateBy = "system" },
                new NetAdvMediaFile { FolderCode = "FLD_TEM", FileName = "inbrand-qr-pin.svg", Title = "Mẫu tem QR phủ cào PIN", MimeType = "image/svg+xml", SizeBytes = 1120, Url = SvgUri("#1e293b", "Tem QR + PIN"), FlagActive = "1", CreateBy = "system" }
            );
        }

        // 6. Yêu cầu liên hệ mẫu (Home/Contact.cshtml)
        if (!await db.HomeContactInquiries.AnyAsync())
        {
            db.HomeContactInquiries.AddRange(
                new HomeContactInquiry { TicketNo = "CSKH-260401", FullName = "Nguyễn Minh Tuấn", Email = "tuan.nm@dailychienluoc.vn", PhoneNo = "0912345678", Company = "Đại lý Cường Quốc Hà Nội", Subject = "Yêu cầu cấp thêm dải tem QR lô Q2/2026", Message = "Đề nghị phòng kỹ thuật InBrand cấp bổ sung 5.000 mã Serial & Secret PIN cho nhóm Sen vòi VG111.", Status = "PROCESSING", CreatedAt = DateTime.Now.AddDays(-2), CreateBy = "admin" },
                new HomeContactInquiry { TicketNo = "CSKH-260402", FullName = "Trần Thu Hà", Email = "ha.tt@hailinhgroup.vn", PhoneNo = "0987654321", Company = "Đại lý Hải Linh TP.HCM", Subject = "Hướng dẫn tích hợp máy quét Zebra DS2208", Message = "Nhờ bộ phận vận hành gửi tài liệu cấu hình quét mã ghép Thùng - Hộp tại kho miền Nam.", Status = "RESOLVED", CreatedAt = DateTime.Now.AddDays(-1), CreateBy = "kcs01" },
                new HomeContactInquiry { TicketNo = "CSKH-260403", FullName = "Lê Hoàng Nam", Email = "nam.lh@khachhang.vn", PhoneNo = "0905112233", Company = "Người tiêu dùng", Subject = "Xác nhận bảo hành điện tử sản phẩm V199", Message = "Tôi đã quét tem và kích hoạt thành công bảo hành 60 tháng, cần tra cứu lại lịch sử bảo hành.", Status = "NEW", CreatedAt = DateTime.Now.AddHours(-4), CreateBy = "guest" }
            );
        }

        // 7. Nhật ký kích hoạt bảo hành điện tử bằng mã PIN (pi/Scripts.cshtml)
        if (!await db.InvWarrantyActivationLogs.AnyAsync())
        {
            db.InvWarrantyActivationLogs.AddRange(
                new InvWarrantyActivationLog { SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260001", SecretNo = "SEC20260001", PartCode = "SV-VG111", CustomerName = "Phạm Quốc Hưng", CustomerPhoneNo = "0912888999", CustomerAddress = "Q. Cầu Giấy, Hà Nội", IPAddress = "14.177.224.10", IPLocation = "Hanoi", MapLatitude = "21.0285", MapLongitude = "105.8542", UTCOffset = "+07.00", PrizeStampStatus = InvConst.ClientPrizeStampStatus.Success, WarrantyResult = "Kích hoạt bảo hành thành công 36 tháng & đủ điều kiện dự thưởng.", ActivatedAt = DateTime.Now.AddDays(-3), CreateBy = "pi-scripts" },
                new InvWarrantyActivationLog { SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260002", SecretNo = "SEC20260002", PartCode = "SV-VG111", CustomerName = "Nguyễn Thị Mai", CustomerPhoneNo = "0988777666", CustomerAddress = "Q.10, TP. Hồ Chí Minh", IPAddress = "113.161.72.45", IPLocation = "Ho Chi Minh City", MapLatitude = "10.7769", MapLongitude = "106.7009", UTCOffset = "+07.00", PrizeStampStatus = InvConst.ClientPrizeStampStatus.Ok, WarrantyResult = "Kích hoạt bảo hành thành công 36 tháng.", ActivatedAt = DateTime.Now.AddDays(-1), CreateBy = "pi-scripts" }
            );
        }

        // 8. Nhật ký quét & ghép nối Serial/Hộp/Thùng/Đại lý (Inv_SerialMapHistory)
        if (!await db.InvSerialMapHistories.AnyAsync())
        {
            db.InvSerialMapHistories.AddRange(
                new InvSerialMapHistory { FlowCode = "SerialNoPartBoxCan", ScreenName = "MapSerialNoPartBoxCan.cshtml", DocNo = "IN20260001", InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260001", BoxNo = $"{InvConst.PrefixBox}B0001", CanNo = "THU-2026-0001", Actor = "kcs01", CreatedAt = DateTime.Now.AddDays(-4), Note = "Ghép Serial - SP - Hộp - Thùng mẫu" },
                new InvSerialMapHistory { FlowCode = "BoxNoCanNo", ScreenName = "MapBoxNoCanNo.cshtml", DocNo = "THU-2026-0002", InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260003", BoxNo = $"{InvConst.PrefixBox}B0003", CanNo = "THU-2026-0002", Actor = "kcs01", CreatedAt = DateTime.Now.AddDays(-3), Note = "Ghép Mã hộp - Mã thùng mẫu" },
                new InvSerialMapHistory { FlowCode = "CanNoAgentCode", ScreenName = "CanNoAgentCode.cshtml", DocNo = "OUT20260001", InvCode = "HUNGYEN", PartCode = "SV-VG111", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260002", BoxNo = $"{InvConst.PrefixBox}B0002", CanNo = "THU-2026-0001", AgentCode = "DL-HN01", Actor = "minitrace", CreatedAt = DateTime.Now.AddDays(-2), Note = "Xuất hàng đại lý Cường Quốc Hà Nội" },
                new InvSerialMapHistory { FlowCode = "SerialNoCanNoPartCode", ScreenName = "MapSerialNoCanNoPartCode.cshtml", DocNo = "IN20260003", InvCode = "TIENSON", PartCode = "SU-C108", SerialNo_Actual = $"{InvConst.PrefixSerial}VGC20260031", CanNo = "THU-TS-20260001", Actor = "kcs02", CreatedAt = DateTime.Now.AddDays(-1), Note = "Ghép Serial - Thùng - SP Sứ Tiên Sơn" }
            );
        }

        await db.SaveChangesAsync();

        // 9. Phân cấp GS1 Pallet SSCC-18 (Serial -> Hộp -> Thùng -> Pallet)
        if (!await db.InvPallets.AnyAsync())
        {
            var p1 = "008935011100000016";
            var p2 = "008935011100000023";
            var p3 = "008935011100000030";

            var s1 = await db.InvBalanceSerials.Where(s => s.CanNo == "THU-2026-0001").ToListAsync();
            foreach (var s in s1) { s.FlagPallet = "1"; s.PalletSSCC = p1; s.PalletDTime = nowStr; s.PalletBy = "kcs01"; }

            var s2 = await db.InvBalanceSerials.Where(s => s.CanNo == "THU-TS-20260001").ToListAsync();
            foreach (var s in s2) { s.FlagPallet = "1"; s.PalletSSCC = p2; s.PalletDTime = nowStr; s.PalletBy = "kcs02"; }

            var s3 = await db.InvBalanceSerials.Where(s => s.CanNo == "THU-TS-20260003").ToListAsync();
            foreach (var s in s3) { s.FlagPallet = "1"; s.PalletSSCC = p3; s.PalletDTime = nowStr; s.PalletBy = "kcs02"; }

            db.InvPallets.AddRange(
                new InvInventoryPallet
                {
                    PalletSSCC = p1, InvCode = "HUNGYEN", DLCode = "HUNGYEN", AgentCode = "DL-HN01",
                    CartonCount = s1.Select(x => x.CanNo).Where(c => !string.IsNullOrEmpty(c)).Distinct().Count(),
                    SerialCount = s1.Count,
                    Status = "DISPATCHED", Location = "Đại lý Cường Quốc Hà Nội", SealedAt = nowStr, SealedBy = "kcs01",
                    Remark = "Pallet hàng mẫu xuất tuyến Hà Nội"
                },
                new InvInventoryPallet
                {
                    PalletSSCC = p2, InvCode = "TIENSON", DLCode = "TIENSON", AgentCode = "DL-BN01",
                    CartonCount = s2.Select(x => x.CanNo).Where(c => !string.IsNullOrEmpty(c)).Distinct().Count(),
                    SerialCount = s2.Count,
                    Status = "DISPATCHED", Location = "TT VLXD Kinh Bắc · Bắc Ninh", SealedAt = nowStr, SealedBy = "kcs02",
                    Remark = "Pallet Sứ Tiên Sơn xuất Bắc Ninh"
                },
                new InvInventoryPallet
                {
                    PalletSSCC = p3, InvCode = "TIENSON", DLCode = "TIENSON", AgentCode = null,
                    CartonCount = s3.Select(x => x.CanNo).Where(c => !string.IsNullOrEmpty(c)).Distinct().Count(),
                    SerialCount = s3.Count,
                    Status = "SEALED", Location = "Kho Thành phẩm Tiên Sơn", SealedAt = nowStr, SealedBy = "kcs02",
                    Remark = "Pallet đã đóng niêm phong GS1 chờ xuất kho"
                }
            );
            await db.SaveChangesAsync();
        }

        // 10. Serial chi tiết Nhập/Xuất kho TP + Nhật ký thay thế thùng/hộp + Ngoại lệ thùng ĐLC
        var seededSerials = await db.InvBalanceSerials.AsNoTracking().OrderBy(s => s.Id).Take(6).ToListAsync();
        if (seededSerials.Count > 0 && !await db.InvInFGInstSerials.AnyAsync())
        {
            foreach (var s in seededSerials)
            {
                db.InvInFGInstSerials.Add(new InvFInventoryInFGInstSerial
                {
                    IF_InvInFGNo = "IN20260001",
                    PartCode = s.PartCode,
                    SerialNo = s.SerialNo_Actual,
                    IF_InvInFGISStatus = "APPROVE",
                    LogLUDTime = nowStr,
                    LogLUBy = "kcs01",
                    CreateBy = "kcs01"
                });
            }
            await db.SaveChangesAsync();
        }
        if (seededSerials.Count > 0 && !await db.InvOutFGInstSerials.AnyAsync())
        {
            foreach (var s in seededSerials.Take(3))
            {
                db.InvOutFGInstSerials.Add(new InvFInventoryOutFGInstSerial
                {
                    IF_InvOutFGNo = "OUT20260001",
                    PartCode = s.PartCode,
                    SerialNo = s.SerialNo,
                    SerialNo_Actual = s.SerialNo_Actual,
                    IF_InvOutFGISStatus = "APPROVE",
                    LogLUDTime = nowStr,
                    LogLUBy = "kcs01",
                    CreateBy = "kcs01"
                });
            }
            await db.SaveChangesAsync();
        }
        if (!await db.InvCanBoxReplaceLogs.AnyAsync())
        {
            db.InvCanBoxReplaceLogs.Add(new InvCanBoxReplaceLog
            {
                DTimeImport = DateTime.Now.AddDays(-1).ToString("yyyyMMdd.HHmmss.fff"),
                ReplaceType = "CAN",
                CodeCurr = "THU-2026-0099",
                CodeNew = "THU-2026-0001",
                AffectedSerialCount = 12,
                InputStatus = "1",
                ReplacedBy = "kcs01",
                ReplacedAt = DateTime.Now.AddDays(-1)
            });
            await db.SaveChangesAsync();
        }
        if (!await db.InvCanDlcs.AnyAsync())
        {
            db.InvCanDlcs.AddRange(
                new InvInventoryCanDlc { CanNo = "THU-DLC-20260001", LogLUDTime = DateTime.Now, LogLUBy = "kcs01" },
                new InvInventoryCanDlc { CanNo = "THU-TS-20260001", LogLUDTime = DateTime.Now, LogLUBy = "kcs02" }
            );
            await db.SaveChangesAsync();
        }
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

        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            foreach (var s in sql)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = s;
                try { await cmd.ExecuteNonQueryAsync(); }
                catch (Exception ex) { Console.Error.WriteLine($"[MiniTrace.Seeder] Skip Postgres DDL statement: {ex.Message}"); }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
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
