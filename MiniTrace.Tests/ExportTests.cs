using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniTrace.Controllers;
using MiniTrace.Data;
using MiniTrace.Models;
using MiniTrace.Services;
using Xunit;

namespace MiniTrace.Tests;

public class ExportTests
{
    private static (AppDbContext db, TraceExportService svc, ExportController ctrl, SqliteConnection conn) CreateHarness()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        db.Database.EnsureCreated();

        db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Test Trace Org", ApiKey = "test-trace" });
        var prod = new Product { OrgId = TenantContext.DefaultOrgId, Code = "8931234567", Name = "Sen vòi nóng lạnh VG", Origin = "Hưng Yên", Manufacturer = "Viglacera" };
        db.Products.Add(prod);
        db.SaveChanges();

        var unit = new TraceUnit
        {
            OrgId = TenantContext.DefaultOrgId,
            Code = "TRC-UNIT-001",
            ProductId = prod.Id,
            LotNo = "LOT-2026-01",
            Events = new List<TraceEvent>
            {
                new() { OrgId = TenantContext.DefaultOrgId, Type = EventType.Produced, Location = "Nhà máy HY", Actor = "KCS 01" },
                new() { OrgId = TenantContext.DefaultOrgId, Type = EventType.QualityChecked, Location = "Phòng Lab", Actor = "QC 02" }
            }
        };
        db.Units.Add(unit);
        db.InvBalanceSerials.Add(new InvInventoryBalanceSerial
        {
            OrgId = TenantContext.DefaultOrgId,
            InvCode = "HUNGYEN",
            PartCode = "SV-VG111",
            SerialNo = "SN-001",
            SerialNo_Actual = "VGC20260001",
            BoxNo = "BOX-01",
            CanNo = "THU-01"
        });
        db.SaveChanges();

        var svc = new TraceExportService(db, tenant);
        var ctrl = new ExportController(svc, new InventoryReportAndSerialService(db));
        return (db, svc, ctrl, conn);
    }

    private static void AssertValidPdf(byte[] bytes)
    {
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
        Assert.Equal((byte)'-', bytes[4]);
    }

    private static XLWorkbook AssertValidXlsx(byte[] bytes)
    {
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
        Assert.Equal(0x03, bytes[2]);
        Assert.Equal(0x04, bytes[3]);
        return new XLWorkbook(new MemoryStream(bytes));
    }

    [Fact]
    public async Task ExportTraceExcel_ReturnsValidWorkbook()
    {
        var (_, svc, _, conn) = CreateHarness();
        using (conn)
        {
            var bytes = await svc.ExportTraceExcelAsync();
            using var wb = AssertValidXlsx(bytes);
            Assert.Equal(3, wb.Worksheets.Count);
            Assert.Equal("TRC-UNIT-001", wb.Worksheet(1).Cell(2, 1).GetString());
        }
    }

    [Fact]
    public async Task ExportTracePdf_ReturnsValidPdf()
    {
        var (_, svc, _, conn) = CreateHarness();
        using (conn)
        {
            var bytes = await svc.ExportTracePdfAsync();
            AssertValidPdf(bytes);
        }
    }

    [Fact]
    public void ExportUniversalTable_ReturnsValidXlsxAndPdf()
    {
        var (_, _, ctrl, conn) = CreateHarness();
        using (conn)
        {
            var req = new TableExportRequest(
                "Ton Serial",
                "Bao cao ton",
                "serial-export",
                new List<string> { "Kho", "Mã SP", "Serial" },
                new List<List<object?>> { new() { "HUNGYEN", "SV-VG111", "VGC20260001" } },
                null);

            var xlsxRes = Assert.IsType<FileContentResult>(ctrl.ExportTableExcel(req));
            using var wb = AssertValidXlsx(xlsxRes.FileContents);
            Assert.Equal("HUNGYEN", wb.Worksheet(1).Cell(2, 1).GetString());

            var pdfRes = Assert.IsType<FileContentResult>(ctrl.ExportTablePdf(req));
            AssertValidPdf(pdfRes.FileContents);
        }
    }

    [Fact]
    public async Task ExportTraceabilityBi_ReturnsValidExcelAndPdf()
    {
        var (_, _, ctrl, conn) = CreateHarness();
        using (conn)
        {
            var xlsxRes = Assert.IsType<FileContentResult>(await ctrl.ExportTraceabilityBi("xlsx"));
            using var wb = AssertValidXlsx(xlsxRes.FileContents);
            Assert.Equal(3, wb.Worksheets.Count);
            Assert.NotNull(wb.Worksheet("TongQuan_BI"));

            var pdfRes = Assert.IsType<FileContentResult>(await ctrl.ExportTraceabilityBi("pdf"));
            AssertValidPdf(pdfRes.FileContents);
        }
    }
}
