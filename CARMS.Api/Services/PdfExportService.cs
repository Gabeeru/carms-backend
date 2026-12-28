using CARMS.Api.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CARMS.Api.Services;

/// <summary>
/// Print-ready PDF exports of the two official quarterly reports, mirroring the
/// Excel versions' titles, official matrix layout, and footnotes. Intended for
/// signature copies; the Excel export remains the detailed submission artifact.
/// </summary>
public class PdfExportService
{
    private const string HeaderFill = "#DDEBF7";
    private const string TotalFill = "#FDF2D0";
    private const string Navy = "#1F3A5F";

    public byte[] BuildCarCasesDocument(CarMatrixReport matrix)
    {
        var official = matrix.Brackets.Count - 1; // "(age not recorded)" stays a footnote
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(8));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("Children at Risk (CAR) Cases Served — SOCIAL WELFARE DEVELOPMENT OFFICE")
                        .FontSize(13).Bold().FontColor(Navy);
                    col.Item().AlignCenter().Text($"Month of. ({matrix.QuarterLabel})").FontSize(9).SemiBold();
                    col.Item().PaddingTop(2).AlignCenter().Text($"Generated {DateTime.Now:MMM d, yyyy}")
                        .FontSize(7).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(6).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(78);
                        for (var i = 0; i < matrix.Months.Count * (official * 2 + 2); i++)
                            columns.RelativeColumn();
                    });

                    // header: barangay + month groups / bracket groups / M-F (repeats on page breaks)
                    table.Header(header =>
                    {
                        header.Cell().RowSpan(3).Element(HeaderCell).AlignMiddle().Text("BARANGAYS").SemiBold();
                        foreach (var m in matrix.Months)
                            header.Cell().ColumnSpan((uint)(official * 2 + 2)).Element(HeaderCell).AlignCenter()
                                .Text($"Month of ({m})").SemiBold();

                        for (var mi = 0; mi < matrix.Months.Count; mi++)
                        {
                            for (var b = 0; b < official; b++)
                                header.Cell().ColumnSpan(2).Element(HeaderCell).AlignCenter()
                                    .Text(matrix.Brackets[b]).FontSize(6).SemiBold();
                            header.Cell().ColumnSpan(2).Element(HeaderCell).AlignCenter()
                                .Text($"Total ({matrix.Months[mi]})").FontSize(6.5f).SemiBold();
                        }

                        for (var mi = 0; mi < matrix.Months.Count; mi++)
                        {
                            for (var b = 0; b < official + 1; b++)
                            {
                                header.Cell().Element(HeaderCell).AlignCenter().Text("M").FontSize(6.5f).SemiBold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("F").FontSize(6.5f).SemiBold();
                            }
                        }
                    });

                    foreach (var row in matrix.Rows)
                    {
                        table.Cell().Element(BodyCell).Text(row.Barangay).FontSize(6.5f);
                        foreach (var mo in row.Months)
                            foreach (var cell in mo)
                                AppendSexPair(table, cell, bold: false);
                        AppendMonthTotals(table, row);
                    }

                    // TOTAL row
                    table.Cell().Element(TotalCell).Text("TOTAL").SemiBold();
                    foreach (var mo in matrix.Total.Months)
                        foreach (var cell in mo)
                            AppendSexPair(table, cell, bold: true);
                    AppendMonthTotals(table, matrix.Total, total: true);
                });

                page.Footer().Column(col =>
                {
                    if (matrix.AgeNotRecordedCount > 0)
                        col.Item().Text($"{matrix.AgeNotRecordedCount} apprehension(s) counted under \"{matrix.Brackets.Last()}\".")
                            .FontSize(7).Italic();
                    if (matrix.NonResidents.Count > 0)
                        col.Item().Text("Non-resident children by home LGU: " + string.Join(
                            ", ", matrix.NonResidents.Select(kv => $"{kv.Key} ({kv.Value})"))).FontSize(7);
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Element(c => SignatureLine(c, "Prepared by:"));
                        row.ConstantItem(24);
                        row.RelativeItem().Element(c => SignatureLine(c, "Noted by:"));
                    });
                    col.Item().PaddingTop(6).AlignCenter().Text(t =>
                    {
                        t.DefaultTextStyle(x => x.FontSize(6.5f).FontColor(Colors.Grey.Darken1));
                        t.Span("Generated by CARMS · Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    public byte[] BuildCurfewDocument(CurfewReport report)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("Curfew Implementation").FontSize(13).Bold().FontColor(Navy);
                    col.Item().AlignCenter().Text($"Curfew Implementation {report.QuarterLabel} Report - Social Welfare Development Office")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingTop(2).AlignCenter().Text($"as of {report.AsOf} · generated {DateTime.Now:MMM d, yyyy}")
                        .FontSize(7).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.ConstantColumn(70);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("LOCATION:").SemiBold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("No. of children").SemiBold();
                        });

                        foreach (var l in report.Locations)
                        {
                            table.Cell().Element(BodyCell).Text($"{l.Barangay.ToUpper()}, ({l.Location})");
                            table.Cell().Element(BodyCell).AlignCenter().Text(l.Count.ToString());
                        }

                        table.Cell().Element(TotalCell).Text("TOTAL (all locations)").SemiBold();
                        table.Cell().Element(TotalCell).AlignCenter().Text(report.TotalCaught.ToString()).SemiBold();
                    });

                    if (report.NonResidents.Count > 0)
                    {
                        col.Item().PaddingTop(14).Text("Non-resident children by home LGU").SemiBold().FontSize(9);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn();
                                columns.ConstantColumn(70);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(HeaderCell).Text("HOME CITY/MUNICIPALITY").SemiBold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Children").SemiBold();
                            });

                            foreach (var (lgu, count) in report.NonResidents)
                            {
                                table.Cell().Element(BodyCell).Text(lgu);
                                table.Cell().Element(BodyCell).AlignCenter().Text(count.ToString());
                            }
                        });
                    }
                });

                page.Footer().Column(col =>
                {
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Element(c => SignatureLine(c, "Prepared by:"));
                        row.ConstantItem(24);
                        row.RelativeItem().Element(c => SignatureLine(c, "Noted by:"));
                    });
                    col.Item().PaddingTop(6).AlignCenter().Text(t =>
                    {
                        t.DefaultTextStyle(x => x.FontSize(6.5f).FontColor(Colors.Grey.Darken1));
                        t.Span("Generated by CARMS · Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    // ---- shared cell styles ----

    private static IContainer HeaderCell(IContainer c) =>
        c.Border(0.5f).Background(HeaderFill).PaddingVertical(2).PaddingHorizontal(2).AlignMiddle();

    private static IContainer BodyCell(IContainer c) =>
        c.Border(0.5f).PaddingVertical(2).PaddingHorizontal(3).AlignMiddle();

    private static IContainer TotalCell(IContainer c) =>
        c.Border(0.5f).Background(TotalFill).PaddingVertical(2).PaddingHorizontal(3).AlignMiddle();

    private static void AppendSexPair(TableDescriptor table, ReportCell cell, bool bold)
    {
        var male = table.Cell().Element(BodyCell).AlignCenter().Text(cell.Male.ToString()).FontSize(7);
        var female = table.Cell().Element(BodyCell).AlignCenter().Text(cell.Female.ToString()).FontSize(7);
        if (bold)
        {
            male.Bold();
            female.Bold();
        }
    }

    private static void AppendMonthTotals(TableDescriptor table, CarMatrixRow row, bool total = false)
    {
        for (var m = 0; m < row.Months.Length; m++)
        {
            var male = 0;
            var female = 0;
            foreach (var cell in row.Months[m])
            {
                male += cell.Male;
                female += cell.Female;
            }
            table.Cell().Element(total ? TotalCell : BodyCell).AlignCenter().Text(male.ToString())
                .FontSize(7).SemiBold();
            table.Cell().Element(total ? TotalCell : BodyCell).AlignCenter().Text(female.ToString())
                .FontSize(7).SemiBold();
        }
    }

    private static void SignatureLine(IContainer c, string label) =>
        c.Column(col =>
        {
            col.Item().Text(label).FontSize(8).SemiBold();
            col.Item().PaddingTop(18).PaddingRight(24).BorderBottom(0.7f);
        });
}
