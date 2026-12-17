using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Models;

namespace MiniTrace.Data;

/// <summary>
/// Seed và đảm bảo index/DDL idempotent cho 7 nhóm API InBrand + bizSupplier.web + ApprInvBal.Console.
/// Toàn bộ DDL thực thi qua ADO.NET DbCommand (tuyệt đối không dùng ExecuteSqlRawAsync).
/// </summary>
public static class TraceClosingSeeder
{
    private static async Task EnsureIndexesAsync(AppDbContext db)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var schemaPrefix = db.Database.IsNpgsql() ? "minitrace." : "";
            string[] idxSql =
            [
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Inv_InventoryVerifiedID_OrgId_IDNo\" ON {schemaPrefix}\"Inv_InventoryVerifiedID\" (\"OrgId\", \"IDNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_ELTS_SyncLog_OrgId_SyncBatchNo\" ON {schemaPrefix}\"ELTS_SyncLog\" (\"OrgId\", \"SyncBatchNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Que_Sync_OrgId_QueueNo\" ON {schemaPrefix}\"Que_Sync\" (\"OrgId\", \"QueueNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Map_IDInBox_OrgId_BoxNo_IDNo\" ON {schemaPrefix}\"Map_IDInBox\" (\"OrgId\", \"BoxNo\", \"IDNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Mst_NNT_OrgId_MST\" ON {schemaPrefix}\"Mst_NNT\" (\"OrgId\", \"MST\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Mst_Supplier_OrgId_SupCode\" ON {schemaPrefix}\"Mst_Supplier\" (\"OrgId\", \"SupCode\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Sup_LotSubmission_OrgId_SubmissionNo\" ON {schemaPrefix}\"Sup_LotSubmission\" (\"OrgId\", \"SubmissionNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Sup_AsnShipment_OrgId_AsnNo\" ON {schemaPrefix}\"Sup_AsnShipment\" (\"OrgId\", \"AsnNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Sup_RecallResponse_OrgId_ResponseNo\" ON {schemaPrefix}\"Sup_RecallResponse\" (\"OrgId\", \"ResponseNo\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Inv_BalanceApprovalPeriod_OrgId_Period_Inv\" ON {schemaPrefix}\"Inv_BalanceApprovalPeriod\" (\"OrgId\", \"PeriodCode\", \"InvCode\")",
                $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Inv_BalanceApprovalLine_OrgId_Key\" ON {schemaPrefix}\"Inv_BalanceApprovalLine\" (\"OrgId\", \"PeriodCode\", \"InvCode\", \"PartCode\")"
            ];
            foreach (var sql in idxSql)
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                try { await cmd.ExecuteNonQueryAsync(); }
                catch (Exception ex) { Console.Error.WriteLine($"[MiniTrace.TraceClosingSeeder] Skip index creation: {ex.Message}"); }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    public static async Task SeedAsync(AppDbContext db)
    {
        await EnsureIndexesAsync(db);
        var now = DateTime.UtcNow;
        var nowStr = now.ToString("yyyy-MM-dd HH:mm:ss");

        // 1. InvInventoryVerifiedID (sync from existing InvBalanceSerials if empty)
        if (!await db.InvVerifiedIds.AnyAsync())
        {
            var serials = await db.InvBalanceSerials.AsNoTracking().Take(24).ToListAsync();
            var parts = await db.MstParts.AsNoTracking().ToDictionaryAsync(p => p.PartCode, p => p.PartName, StringComparer.OrdinalIgnoreCase);
            var list = serials.Select((s, idx) => new InvInventoryVerifiedId
            {
                IDNo = s.SerialNo_Actual,
                PIN = $"PIN{(100000 + idx):D6}",
                ProductCode = s.PartCode,
                ProductName = parts.TryGetValue(s.PartCode, out var pn) ? pn : s.PartCode,
                ProductionLotNo = s.PartLotNo ?? "LOT-2026-01",
                ProductionDate = s.ProductionDate ?? "2026-06-15",
                ShiftInCode = "CA1",
                UserKCS = s.UserKCS ?? "kcs01",
                BoxNo = s.BoxNo,
                CanNo = s.CanNo,
                InvCode = s.InvCode,
                CustomerCode = s.AgentCode,
                FlagNG = s.FlagNG,
                FlagMap = "1",
                FlagSales = s.FlagSales,
                FlagBox = s.FlagBox,
                FlagCan = s.FlagCan,
                FlagPIN = "1",
                FlagRecall = s.FlagRecall,
                FlagBlock = "0",
                IDType = "NORMAL",
                ScanCount = s.FlagSales == "1" ? 2 : 1,
                LastScanAtUtc = now.AddHours(-idx),
                LogLUDTimeUTC = nowStr,
                LogLUBy = "seed"
            }).ToList();

            if (list.Count == 0)
            {
                list.Add(new InvInventoryVerifiedId
                {
                    IDNo = $"{InvConst.PrefixSerial}VGC20269901",
                    PIN = "PIN990001",
                    ProductCode = "SV-VG111",
                    ProductName = "Vòi chậu nóng lạnh Viglacera VG111",
                    ProductionLotNo = "LOT-2026-01",
                    InvCode = "HUNGYEN",
                    FlagMap = "1",
                    FlagPIN = "1",
                    LogLUDTimeUTC = nowStr,
                    LogLUBy = "seed"
                });
            }
            db.InvVerifiedIds.AddRange(list);
            await db.SaveChangesAsync();
        }

        // 2. Map_IDInBox & Hist
        if (!await db.MapIdInBoxes.AnyAsync())
        {
            var boxed = await db.InvBalanceSerials.AsNoTracking().Where(s => s.BoxNo != null && s.BoxNo != "").Take(15).ToListAsync();
            foreach (var s in boxed)
            {
                db.MapIdInBoxes.Add(new MapIdInBox
                {
                    BoxNo = s.BoxNo!,
                    IDNo = s.SerialNo_Actual,
                    InvCode = s.InvCode,
                    ProductCode = s.PartCode,
                    ProductCodeUser = s.PartCode,
                    RefBoxNo = s.CanNo,
                    FlagActive = "1",
                    DTimeCreate = now.AddDays(-2),
                    LogLUDTimeUTC = nowStr,
                    LogLUBy = "seed"
                });
                db.MapIdInBoxHists.Add(new MapIdInBoxHist
                {
                    ActionType = "ADD",
                    BoxNo = s.BoxNo!,
                    IDNo = s.SerialNo_Actual,
                    Actor = "kcs01",
                    Note = $"Đóng gói hộp {s.BoxNo} tại kho {s.InvCode}",
                    CreatedAtUtc = now.AddDays(-2)
                });
            }
            await db.SaveChangesAsync();
        }

        // 3. Mst_NNT
        if (!await db.MstNnts.AnyAsync())
        {
            db.MstNnts.AddRange(
                new MstNnt { MST = "0100109206", OrgIDCode = "0100109206", NNTFullName = "Tổng Công ty Viglacera - CTCP", NetworkID = "4221896000", ProvinceCode = "01", DistrictCode = "004", DLCode = "HUNGYEN", NNTAddress = "Tòa nhà Viglacera, Số 1 Đại lộ Thăng Long, Hà Nội", NNTPhone = "02435536660", PresentBy = "Nguyễn Anh Tuấn", GovTaxID = "10100", ContactName = "Ban Truy xuất InBrand", ContactPhone = "02435536661", ContactEmail = "trace@viglacera.vn", BizType = "PRODUCTION", DealerType = "MANUFACTURER", RegisterStatus = "APPROVED", GLN = "8935011100001", FlagActive = "1", LogLUDTimeUTC = nowStr, LogLUBy = "seed" },
                new MstNnt { MST = "0900284511", OrgIDCode = "0900284511", NNTFullName = "Nhà máy Sen Vòi Viglacera Hưng Yên", NetworkID = "4221896000", MSTParent = "0100109206", ProvinceCode = "33", DistrictCode = "323", DLCode = "HUNGYEN", NNTAddress = "KCN Yên Mỹ, Hưng Yên", NNTPhone = "02213965123", PresentBy = "Trần Minh Hải", GovTaxID = "33100", ContactName = "KCS Hưng Yên", ContactEmail = "hy@viglacera.vn", BizType = "PRODUCTION", DealerType = "FACTORY", RegisterStatus = "APPROVED", GLN = "8935011100018", FlagActive = "1", LogLUDTimeUTC = nowStr, LogLUBy = "seed" },
                new MstNnt { MST = "2300319874", OrgIDCode = "2300319874", NNTFullName = "Nhà máy Sứ Viglacera Tiên Sơn", NetworkID = "4221896000", MSTParent = "0100109206", ProvinceCode = "27", DistrictCode = "264", DLCode = "TIENSON", NNTAddress = "KCN Tiên Sơn, Từ Sơn, Bắc Ninh", NNTPhone = "02223839456", PresentBy = "Lê Văn Đức", GovTaxID = "27100", ContactName = "KCS Tiên Sơn", ContactEmail = "ts@viglacera.vn", BizType = "PRODUCTION", DealerType = "FACTORY", RegisterStatus = "APPROVED", GLN = "8935011100025", FlagActive = "1", LogLUDTimeUTC = nowStr, LogLUBy = "seed" }
            );
            await db.SaveChangesAsync();
        }

        // 4. OSInos Packages, Licenses, Orders
        if (!await db.OsInosPackages.AnyAsync())
        {
            db.OsInosPackages.AddRange(
                new OsInosPackage { PackageCode = "INBRAND.STD", Name = "Gói InBrand Tiêu chuẩn (50.000 Tem/năm)", LicenseType = "STANDARD", Subscription = "YEARLY", Price = 12_000_000, StampQuota = 50_000, Description = "Truy xuất nguồn gốc 8 chặng, xác thực PIN bảo hành", FlagActive = "1" },
                new OsInosPackage { PackageCode = "INBRAND.PRO", Name = "Gói InBrand Doanh nghiệp (250.000 Tem/năm)", LicenseType = "PRO", Subscription = "YEARLY", Price = 36_000_000, StampQuota = 250_000, Description = "Gồm SSCC-18 Pallet, ELTS Sync, Supplier Portal & Recalls", FlagActive = "1" },
                new OsInosPackage { PackageCode = "INBRAND.ENT", Name = "Gói InBrand Tập đoàn (1.000.000 Tem/năm)", LicenseType = "ENTERPRISE", Subscription = "YEARLY", Price = 95_000_000, StampQuota = 1_000_000, Description = "Đa nhà máy, đa đại lý, chốt tồn ApprInvBal và BI toàn chuỗi", FlagActive = "1" }
            );
            db.OsInosOrgLicenses.Add(new OsInosOrgLicense
            {
                LicenseKey = "LIC-INBRAND-2026-001",
                PackageCode = "INBRAND.ENT",
                MST = "0100109206",
                OrgName = "Tổng Công ty Viglacera - CTCP",
                TotalQuota = 1_000_000,
                UsedQuota = 12_450,
                Status = "ACTIVE",
                StartAtUtc = now.AddMonths(-3),
                EndAtUtc = now.AddMonths(9)
            });
            db.OsInosLicOrders.Add(new OsInosLicOrder
            {
                OrderNo = "ORD-INOS-2026-01",
                PackageCode = "INBRAND.ENT",
                MST = "0100109206",
                Qty = 1,
                TotalAmount = 95_000_000,
                Status = "ACTIVATED",
                CreatedAtUtc = now.AddMonths(-3),
                ActivatedAtUtc = now.AddMonths(-3),
                Remark = "Đơn kích hoạt bản quyền chính thức"
            });
            await db.SaveChangesAsync();
        }

        // 5. ELTS Sync & QueSync
        if (!await db.EltsSyncLogs.AnyAsync())
        {
            var vidCount = await db.InvVerifiedIds.CountAsync();
            db.EltsSyncLogs.AddRange(
                new EltsSyncLog { SyncBatchNo = "ELTS-202606-001", SyncType = "VERIFIED_ID", TargetEntity = "Inv_InventoryVerifiedID", RecordCount = vidCount, SuccessCount = vidCount, ErrorCount = 0, Status = "SUCCESS", TriggeredBy = "seed", SyncedAtUtc = now.AddHours(-6) },
                new EltsSyncLog { SyncBatchNo = "ELTS-202606-002", SyncType = "SNAPSHOT", TargetEntity = "AllTraceIndices", RecordCount = vidCount + 20, SuccessCount = vidCount + 20, ErrorCount = 0, Status = "SUCCESS", TriggeredBy = "seed", SyncedAtUtc = now.AddHours(-2) }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.QueSyncItems.AnyAsync())
        {
            db.QueSyncItems.AddRange(
                new QueSyncItem { QueueNo = "QUE-202606-001", QueueType = "EVENT", RefKey = "89VGC2026001", PayloadJson = "{\"stage\":7,\"location\":\"Hà Nội\"}", Status = "DONE", RetryCount = 0, CreatedAtUtc = now.AddHours(-5), ProcessedAtUtc = now.AddHours(-5), CreatedBy = "seed" },
                new QueSyncItem { QueueNo = "QUE-202606-002", QueueType = "NNT", RefKey = "0100109206", PayloadJson = "{\"mst\":\"0100109206\",\"action\":\"SYNC\"}", Status = "DONE", RetryCount = 0, CreatedAtUtc = now.AddHours(-3), ProcessedAtUtc = now.AddHours(-3), CreatedBy = "seed" },
                new QueSyncItem { QueueNo = "QUE-202606-003", QueueType = "VERIFIED_ID_IN_OUT", RefKey = "OUT20260001", PayloadJson = "{\"docNo\":\"OUT20260001\",\"invCode\":\"HUNGYEN\"}", Status = "PENDING", RetryCount = 0, CreatedAtUtc = now.AddMinutes(-30), CreatedBy = "seed" }
            );
            await db.SaveChangesAsync();
        }

        // 6. P0 bizSupplier.web (Mst_Supplier, LotSubmission, AsnShipment, RecallResponse)
        if (!await db.MstSuppliers.AnyAsync())
        {
            db.MstSuppliers.AddRange(
                new MstSupplier { SupCode = "NCC-DONGTHAP", SupType = "MATERIAL", SupName = "Công ty Hợp kim Đồng Phú Thọ", TaxCode = "2600451122", ProvinceCode = "25", Address = "KCN Thụy Vân, Việt Trì, Phú Thọ", ContactName = "Nguyễn Văn Tùng", ContactPhone = "0912345111", ContactEmail = "tung@dongphutho.vn", CertIso = "ISO 9001:2015", OnboardingStatus = "APPROVED", FlagActive = "1", ApprovedBy = "admin", ApprovedAtUtc = now.AddDays(-20), Remark = "Nhà cung cấp phôi đồng thau van vòi" },
                new MstSupplier { SupCode = "NCC-MENVIET", SupType = "MATERIAL", SupName = "Nhà máy Men Gốm Sứ Hải Dương", TaxCode = "0800559922", ProvinceCode = "30", Address = "KCN Đại An, Hải Dương", ContactName = "Phạm Thị Lan", ContactPhone = "0912345222", ContactEmail = "lan@menviet.vn", CertIso = "ISO 14001:2015", OnboardingStatus = "APPROVED", FlagActive = "1", ApprovedBy = "admin", ApprovedAtUtc = now.AddDays(-15), Remark = "Nhà cung cấp men nano kháng khuẩn" },
                new MstSupplier { SupCode = "NCC-BAOBIHUY", SupType = "PACKAGING", SupName = "Công ty Bao bì Carton Hưng Yên", TaxCode = "0900778899", ProvinceCode = "33", Address = "Mỹ Hào, Hưng Yên", ContactName = "Đỗ Quốc Việt", ContactPhone = "0988776655", ContactEmail = "viet@baobihuy.vn", CertIso = "FSC-CoC", OnboardingStatus = "SUBMITTED", FlagActive = "1", Remark = "Đang chờ duyệt hồ sơ định kỳ 2026" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.SupplierLotSubmissions.AnyAsync())
        {
            db.SupplierLotSubmissions.AddRange(
                new SupplierLotSubmission { SubmissionNo = "LOTSUB-2026-001", SupCode = "NCC-DONGTHAP", SupName = "Công ty Hợp kim Đồng Phú Thọ", PartCode = "SV-VG111", PartName = "Vòi chậu nóng lạnh Viglacera VG111", LotNo = "LOT-DPT-2606A", ProductionDate = "2026-06-05", ExpiryDate = "2031-06-05", Quantity = 1200, UnitCode = "CAI", CoaFileName = "CoA-DPT-2606A.pdf", CoaRefNo = "COA-2026-0605", CooFileName = "CoO-VN-PT.pdf", CooOriginCountry = "Việt Nam (Phú Thọ)", ApprovalStatus = "VERIFIED", VerifiedBy = "kcs01", VerifiedAtUtc = now.AddDays(-5), Remark = "Đạt kiểm nghiệm hàm lượng chì < 0.25%" },
                new SupplierLotSubmission { SubmissionNo = "LOTSUB-2026-002", SupCode = "NCC-MENVIET", SupName = "Nhà máy Men Gốm Sứ Hải Dương", PartCode = "SU-V199", PartName = "Bàn cầu 1 khối Viglacera V199", LotNo = "LOT-MV-2606B", ProductionDate = "2026-06-10", ExpiryDate = "2036-06-10", Quantity = 450, UnitCode = "CAI", CoaFileName = "CoA-MenNano-2606B.pdf", CoaRefNo = "COA-2026-0610", CooFileName = "CoO-VN-HD.pdf", CooOriginCountry = "Việt Nam (Hải Dương)", ApprovalStatus = "PENDING", Remark = "Chờ QC xác nhận độ bám men" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.SupplierAsnShipments.AnyAsync())
        {
            db.SupplierAsnShipments.AddRange(
                new SupplierAsnShipment { AsnNo = "ASN-2026-001", SupCode = "NCC-DONGTHAP", SubmissionNo = "LOTSUB-2026-001", InvCode = "HUNGYEN", CarrierName = "Vận tải Bắc Việt", VehiclePlate = "19C-11289", TrackingNo = "TRK-BV-8812", ExpectedArrival = DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd"), ShippedQty = 1200, ReceivedQty = 1200, Status = "RECEIVED", Remark = "Đã nhập kho HUNGYEN đủ SL" },
                new SupplierAsnShipment { AsnNo = "ASN-2026-002", SupCode = "NCC-MENVIET", SubmissionNo = "LOTSUB-2026-002", InvCode = "TIENSON", CarrierName = "Logistics Hải Dương", VehiclePlate = "34C-22456", TrackingNo = "TRK-HD-9901", ExpectedArrival = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd"), ShippedQty = 450, ReceivedQty = 0, Status = "IN_TRANSIT", Remark = "Đang vận chuyển tuyến Hải Dương -> Tiên Sơn" }
            );
            await db.SaveChangesAsync();
        }
        if (!await db.SupplierRecallResponses.AnyAsync())
        {
            db.SupplierRecallResponses.Add(new SupplierRecallResponse
            {
                ResponseNo = "REC-SUP-2026-001",
                RecallRefNo = "THU-TS-20260003",
                SupCode = "NCC-MENVIET",
                LotNo = "LOT-MV-2605X",
                PartCode = "SU-C108",
                AffectedQty = 24,
                QuarantinedQty = 20,
                CorrectiveAction = "Đã cách ly 20 bộ tại kho Tiên Sơn và rà soát 4 bộ đã xuất đại lý",
                EvidenceDoc = "BienBan-CachLy-2605X.pdf",
                Status = "CONTAINED",
                RespondedBy = "lan@menviet.vn",
                RespondedAtUtc = now.AddDays(-1)
            });
            await db.SaveChangesAsync();
        }

        // 7. P0 ApprInvBal.Console (Period reconciliation snapshot)
        if (!await db.InvBalanceApprovalPeriods.AnyAsync())
        {
            var periodCode = DateTime.Now.ToString("yyyy-MM") + "-01";
            var balRows = await db.InvBalances.AsNoTracking().ToListAsync();
            var serCounts = await db.InvBalanceSerials.AsNoTracking()
                .Where(s => s.FlagSales != "1" && s.FlagNG != "1" && s.FlagRecall != "1")
                .GroupBy(s => new { s.InvCode, s.PartCode })
                .Select(g => new { g.Key.InvCode, g.Key.PartCode, Cnt = g.Count() })
                .ToListAsync();
            var parts = await db.MstParts.AsNoTracking().ToDictionaryAsync(p => p.PartCode, p => p.PartName, StringComparer.OrdinalIgnoreCase);

            var lines = new List<InvBalanceApprovalLine>();
            foreach (var b in balRows)
            {
                var sc = serCounts.FirstOrDefault(x => x.InvCode == b.InvCode && x.PartCode == b.PartCode)?.Cnt ?? 0;
                var diff = sc - b.QtyTotalOK;
                lines.Add(new InvBalanceApprovalLine
                {
                    PeriodCode = periodCode,
                    InvCode = b.InvCode,
                    PartCode = b.PartCode,
                    PartName = parts.TryGetValue(b.PartCode, out var pn) ? pn : b.PartCode,
                    BeginQty = b.QtyTotalOK,
                    InQty = 0,
                    OutQty = 0,
                    SystemEndQty = b.QtyTotalOK,
                    ScannedSerialQty = sc,
                    VarianceQty = diff,
                    VarianceStatus = Math.Abs(diff) < 0.001 ? "MATCH" : diff > 0 ? "SURPLUS" : "SHORTAGE",
                    AdjustmentNote = Math.Abs(diff) < 0.001 ? "Khớp sổ sách & Serial" : "Chênh lệch đối soát tự động",
                    Resolved = Math.Abs(diff) < 0.001
                });
            }
            if (lines.Count > 0) db.InvBalanceApprovalLines.AddRange(lines);

            db.InvBalanceApprovalPeriods.Add(new InvBalanceApprovalPeriod
            {
                PeriodCode = periodCode,
                InvCode = "ALL",
                Status = "RECONCILED",
                SystemTotalQty = lines.Sum(l => l.SystemEndQty),
                ScannedTotalQty = lines.Sum(l => l.ScannedSerialQty),
                VarianceQty = lines.Sum(l => l.VarianceQty),
                MatchedLines = lines.Count(l => l.VarianceStatus == "MATCH"),
                VarianceLines = lines.Count(l => l.VarianceStatus != "MATCH"),
                LastRunAtUtc = now,
                Note = "Đối soát khởi tạo tự động (ApprInvBal Engine)"
            });
            db.InvBalanceApprovalLogs.Add(new InvBalanceApprovalLog
            {
                PeriodCode = periodCode,
                ActionType = "RECONCILE",
                Actor = "seed",
                Summary = $"Đối soát kỳ {periodCode}: {lines.Count} dòng ({lines.Count(l => l.VarianceStatus != "MATCH")} dòng chênh lệch)",
                DetailText = "Khởi chạy từ ApprInvBal Reconciliation Engine",
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }
    }
}
