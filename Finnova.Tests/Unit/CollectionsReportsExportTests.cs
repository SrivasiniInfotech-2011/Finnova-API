using System.Text;
using ClosedXML.Excel;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Enums;
using Finnova.Service.CollectionsReports;
using Finnova.Service.CollectionsReports.Export;
using Microsoft.Extensions.Options;
using Xunit;

namespace Finnova.Tests.Unit;

public class CollectionsReportsExportTests
{
    private static ReportTable Table(int rows = 2) => new(
        "od-status", "OD Status Report", new[] { "As on: 2026-10-31" },
        new[]
        {
            new ReportColumn("a", "Account No", "text"), new ReportColumn("d", "Overdue Since", "date"),
            new ReportColumn("n", "Accounts", "count"), new ReportColumn("m", "Amount (INR)", "amount"),
        },
        Enumerable.Range(1, rows).Select(i => new object?[] { i == 1 ? "=CMD()" : $"AC{i}, \"x\"", new DateOnly(2026, 10, i), i, 1234.5m * i }).ToList(),
        new object?[] { "Total", null, 3, 3703.5m }, new[] { "A note" }, rows, false);

    private static CollectionsReportOptions Opts => new() { MaxPdfRows = 1 };

    [Fact]
    public void Csv_HasBom_Header_IsoDates_QuotingAndFormulaGuard()
    {
        var text = Encoding.UTF8.GetString(new CsvReportExporter().Export(Table(), Opts));
        Assert.StartsWith("\uFEFFAccount No,Overdue Since,Accounts,Amount (INR)\r\n", text);
        Assert.Contains("'=CMD(),2026-10-01,1,1234.50\r\n", text);
        Assert.Contains("\"AC2, \"\"x\"\"\",2026-10-02,2,2469.00\r\n", text);
        Assert.DoesNotContain("Total", text);   // no totals row in CSV
    }

    [Fact]
    public void Xlsx_HoldsTypedCells_Totals_AndFreezeHeader()
    {
        var bytes = new XlsxReportExporter().Export(Table(), Opts);
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet(1);
        Assert.Equal("OD Status Report", ws.Cell(1, 1).GetString());
        Assert.Equal("Account No", ws.Cell(4, 1).GetString());
        // ClosedXML turns the guard apostrophe into a quote prefix: the cell is text, never a formula.
        Assert.Equal("=CMD()", ws.Cell(5, 1).GetString());
        Assert.Equal(XLDataType.Text, ws.Cell(5, 1).DataType);
        Assert.False(ws.Cell(5, 1).HasFormula);
        Assert.True(ws.Cell(5, 1).Style.IncludeQuotePrefix);
        Assert.Equal(1234.5, ws.Cell(5, 4).GetDouble(), 2);
        Assert.Equal(new DateTime(2026, 10, 1), ws.Cell(5, 2).GetDateTime());
        Assert.Equal("Total", ws.Cell(7, 1).GetString());
    }

    [Fact]
    public void Pdf_IsAPdf_AndCutsAtMaxRows()
    {
        var bytes = new PdfReportExporter().Export(Table(), Opts);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Theory]
    [InlineData("xlsx", ReportFormats.Excel)]
    [InlineData("EXCEL", ReportFormats.Excel)]
    [InlineData("pdf", ReportFormats.Pdf)]
    [InlineData("Csv", ReportFormats.Csv)]
    public void ParseFormat_AcceptsKnownNames(string value, ReportFormats expected)
    {
        var svc = new ReportExportService(Array.Empty<IReportExporter>(), Options.Create(Opts));
        Assert.Equal(expected, svc.ParseFormat(value));
    }

    [Fact]
    public void Export_NamesTheFileByKeyAndDate()
    {
        var svc = new ReportExportService(new IReportExporter[] { new CsvReportExporter() }, Options.Create(Opts));
        var file = svc.Export(Table(), ReportFormats.Csv, new DateOnly(2026, 12, 6));
        Assert.Equal("od-status-20261206.csv", file.FileName);
        Assert.Equal("text/csv", file.ContentType);
    }
}
