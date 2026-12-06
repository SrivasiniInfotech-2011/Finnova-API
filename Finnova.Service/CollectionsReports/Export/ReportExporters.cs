using System.Text;
using ClosedXML.Excel;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Finnova.Service.CollectionsReports.Export;

public interface IReportExporter
{
    ReportFormats Format { get; }
    string Extension { get; }
    string ContentType { get; }
    byte[] Export(ReportTable table, CollectionsReportOptions options);
}

public sealed class CsvReportExporter : IReportExporter
{
    public ReportFormats Format => ReportFormats.Csv;
    public string Extension => "csv";
    public string ContentType => "text/csv";

    public byte[] Export(ReportTable table, CollectionsReportOptions options)
    {
        var sb = new StringBuilder();
        sb.Append('\uFEFF');   // UTF-8 BOM so Excel opens it as UTF-8
        AppendLine(sb, table.Columns.Select(c => c.Header));
        foreach (var row in table.Rows) AppendLine(sb, row.Select(ReportText.Csv));
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static void AppendLine(StringBuilder sb, IEnumerable<string> cells)
    {
        sb.Append(string.Join(',', cells.Select(Quote))).Append("\r\n");
    }

    private static string Quote(string cell) =>
        cell.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
}

public sealed class XlsxReportExporter : IReportExporter
{
    public ReportFormats Format => ReportFormats.Excel;
    public string Extension => "xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public byte[] Export(ReportTable table, CollectionsReportOptions options)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(SheetName(table.Title));
        var row = 1;
        ws.Cell(row, 1).Value = ReportText.Safe(table.Title);
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 14;
        row++;
        foreach (var p in table.Parameters) { ws.Cell(row, 1).Value = ReportText.Safe(p); row++; }
        row++;

        var headerRow = row;
        for (var c = 0; c < table.Columns.Count; c++)
        {
            var cell = ws.Cell(headerRow, c + 1);
            cell.Value = table.Columns[c].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }
        row++;
        foreach (var r in table.Rows) { WriteRow(ws, row, r, false); row++; }
        if (table.Totals is not null) { WriteRow(ws, row, table.Totals, true); row++; }
        row++;
        foreach (var n in table.Notes) { ws.Cell(row, 1).Value = ReportText.Safe(n); row++; }

        ws.SheetView.FreezeRows(headerRow);
        if (table.Columns.Count > 0)
            ws.Columns(1, table.Columns.Count).AdjustToContents(headerRow, Math.Min(headerRow + 200, row));

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void WriteRow(IXLWorksheet ws, int row, object?[] values, bool bold)
    {
        for (var c = 0; c < values.Length; c++)
        {
            var cell = ws.Cell(row, c + 1);
            switch (values[c])
            {
                case null: break;
                case decimal d: cell.Value = (double)d; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                case int i: cell.Value = i; break;
                case long l: cell.Value = (double)l; break;
                case DateOnly date: cell.Value = date.ToDateTime(TimeOnly.MinValue); cell.Style.NumberFormat.Format = "dd-mmm-yyyy"; break;
                case DateTime dt: cell.Value = dt; cell.Style.NumberFormat.Format = "dd-mmm-yyyy hh:mm"; break;
                case bool b: cell.Value = b; break;
                default: cell.Value = ReportText.Safe(Convert.ToString(values[c], System.Globalization.CultureInfo.InvariantCulture)); break;
            }
            if (bold) cell.Style.Font.Bold = true;
        }
    }

    private static string SheetName(string title)
    {
        var clean = new string(title.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray()).Trim();
        if (clean.Length == 0) clean = "Report";
        return clean.Length > 31 ? clean[..31] : clean;
    }
}

public sealed class PdfReportExporter : IReportExporter
{
    public ReportFormats Format => ReportFormats.Pdf;
    public string Extension => "pdf";
    public string ContentType => "application/pdf";

    public byte[] Export(ReportTable table, CollectionsReportOptions options)
    {
        QuestPDF.Settings.License = LicenseType.Community;   // same licence setting as the Demand PDF export
        var notes = table.Notes.ToList();
        var rows = table.Rows;
        if (rows.Count > options.MaxPdfRows)
        {
            notes.Add($"The PDF shows the first {options.MaxPdfRows:N0} of {rows.Count:N0} rows. Use Excel or CSV for the full list.");
            rows = rows.Take(options.MaxPdfRows).ToList();
        }

        return QuestPDF.Fluent.Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(20);
            page.DefaultTextStyle(x => x.FontSize(7));
            page.Header().Column(col =>
            {
                col.Item().Text(table.Title).FontSize(14).Bold();
                foreach (var p in table.Parameters) col.Item().Text(p);
            });
            page.Content().PaddingVertical(6).Column(col =>
            {
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cd =>
                    {
                        foreach (var c in table.Columns) cd.RelativeColumn(c.Type == "text" ? 2f : 1f);
                    });
                    t.Header(h =>
                    {
                        foreach (var c in table.Columns)
                            h.Cell().Background(Colors.Grey.Lighten3).Padding(2).Text(c.Header).Bold();
                    });
                    foreach (var r in rows)
                        foreach (var v in r)
                            t.Cell().BorderBottom(0.25f).Padding(2).Text(ReportText.Display(v));
                    if (table.Totals is not null)
                        foreach (var v in table.Totals)
                            t.Cell().BorderTop(0.5f).Padding(2).Text(ReportText.Display(v)).Bold();
                });
                foreach (var n in notes) col.Item().PaddingTop(2).Text(n).Italic();
            });
            page.Footer().AlignCenter().Text(x =>
            {
                x.Span("Page ");
                x.CurrentPageNumber();
                x.Span(" of ");
                x.TotalPages();
            });
        })).GeneratePdf();
    }
}

public interface IReportExportService
{
    ReportFileResult Export(ReportTable table, ReportFormats format, DateOnly today);
    /// <summary>Accepts xlsx, excel, pdf, csv (any case).</summary>
    ReportFormats ParseFormat(string value);
}

public sealed class ReportExportService(IEnumerable<IReportExporter> exporters, IOptions<CollectionsReportOptions> options)
    : IReportExportService
{
    public ReportFileResult Export(ReportTable table, ReportFormats format, DateOnly today)
    {
        var exporter = exporters.FirstOrDefault(e => e.Format == format)
                       ?? throw new CollectionsReportValidationException("Export format must be xlsx, pdf, or csv.");
        return new ReportFileResult(exporter.Export(table, options.Value), exporter.ContentType,
            $"{table.ReportKey}-{today:yyyyMMdd}.{exporter.Extension}");
    }

    public ReportFormats ParseFormat(string value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "xlsx" or "excel" => ReportFormats.Excel,
        "pdf" => ReportFormats.Pdf,
        "csv" => ReportFormats.Csv,
        _ => throw new CollectionsReportValidationException("Export format must be xlsx, pdf, or csv.")
    };
}
