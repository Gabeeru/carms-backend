using System.Globalization;
using CARMS.Api.Dtos;
using ClosedXML.Excel;

namespace CARMS.Api.Services;

/// <summary>
/// Builds the Excel exports with ClosedXML (tables + styling + a hidden ChartData
/// sheet), then ExcelChartInjector embeds native Excel charts into the package.
/// Layout: "Summary" sheet (KPIs + charts), the official table sheet, and a flat
/// "Records" sheet (one row per child caught) for pivots and verification.
/// </summary>
public class ExcelExportService
{
    private static readonly XLColor Navy = XLColor.FromHtml("#1F4E79");

    private static readonly XLColor HeaderFill = XLColor.FromHtml("#1F4E79");
    private static readonly XLColor TotalFill = XLColor.FromHtml("#FCE4D6");

    // ────────────────────────────── public API ──────────────────────────────

    public byte[] BuildCarCasesWorkbook(CarMatrixReport matrix, IReadOnlyList<CarRecordRow> records)
    {
        using var wb = new XLWorkbook();
        var summary = wb.Worksheets.Add("Summary");
        var matrixSheet = wb.Worksheets.Add("CAR Matrix");
        var recordsSheet = wb.Worksheets.Add("Records");
        var chartData = wb.Worksheets.Add("ChartData");

        // ── ChartData (hidden): aggregated ranges the charts reference ──
        var perBarangay = matrix.Rows
            .Select(r => (name: r.Barangay, caught: r.Months.Sum(mo => mo.Sum(c => c.Male + c.Female))))
            .OrderByDescending(x => x.caught)
            .ToList();
        chartData.Cell(1, 1).Value = "Barangay";
        chartData.Cell(1, 2).Value = "Caught";
        var row = 2;
        foreach (var (name, caught) in perBarangay)
        {
            chartData.Cell(row, 1).Value = name;
            chartData.Cell(row, 2).Value = caught;
            row++;
        }
        var barangayRows = row - 2;

        chartData.Cell(1, 4).Value = "Month";
        chartData.Cell(1, 5).Value = "Male";
        chartData.Cell(1, 6).Value = "Female";
        for (var m = 0; m < matrix.Months.Count; m++)
        {
            chartData.Cell(m + 2, 4).Value = matrix.Months[m];
            chartData.Cell(m + 2, 5).Value = matrix.Total.Months[m].Sum(c => c.Male);
            chartData.Cell(m + 2, 6).Value = matrix.Total.Months[m].Sum(c => c.Female);
        }

        var official = matrix.Brackets.Count - 1;
        chartData.Cell(1, 8).Value = "Bracket";
        chartData.Cell(1, 9).Value = "Male";
        chartData.Cell(1, 10).Value = "Female";
        for (var b = 0; b < matrix.Brackets.Count; b++)
        {
            chartData.Cell(b + 2, 8).Value = matrix.Brackets[b];
            chartData.Cell(b + 2, 9).Value = matrix.Total.Total[b].Male;
            chartData.Cell(b + 2, 10).Value = matrix.Total.Total[b].Female;
        }

        // ── Summary: title + KPIs ──
        summary.Cell(2, 2).Value = "CAR Cases Served";
        summary.Cell(2, 2).Style.Font.SetBold().Font.SetFontSize(18).Font.SetFontColor(Navy);
        summary.Cell(3, 2).Value = "Children at Risk (CAR) Cases Served — Social Welfare Development Office";
        summary.Cell(3, 2).Style.Font.SetFontColor(XLColor.FromHtml("#808080"));
        summary.Cell(4, 2).Value = $"{matrix.QuarterLabel} · generated {DateTime.Now:MMM d, yyyy}";
        summary.Cell(4, 2).Style.Font.SetFontColor(XLColor.FromHtml("#808080"));

        Kpi(summary, "B6", "B7", "Children caught", perBarangay.Sum(x => x.caught).ToString());
        Kpi(summary, "D6", "D7", "Busiest barangay",
            perBarangay[0].caught > 0 ? $"{perBarangay[0].name} ({perBarangay[0].caught})" : "—");
        Kpi(summary, "F6", "F7", "Non-resident children", matrix.NonResidents.Values.Sum().ToString());
        Kpi(summary, "H6", "H7", "Age not recorded", matrix.AgeNotRecordedCount.ToString());
        chartData.Hide();

        // ── CAR Matrix sheet: the official quarterly table ──
        BuildMatrixSheet(matrixSheet, matrix, official);

        // ── Records sheet: flat rows ──
        WriteRecordsSheet(recordsSheet, records);

        // chart ranges (1-based rows on ChartData)
        return ExcelChartInjector.Inject(
            wb,
            summarySheetName: "Summary",
            charts: new[]
            {
                new ChartSpec
                {
                    Title = "Children caught per barangay",
                    Anchor = ("B", 9, "J", 39),
                    Horizontal = true,
                    CatRef = $"ChartData!$A$2:$A${barangayRows + 1}",
                    Series = new[]
                    {
                        new ChartSeries
                        {
                            Name = "Children caught",
                            ValRef = $"ChartData!$B$2:$B${barangayRows + 1}",
                            Categories = perBarangay.Select(x => x.name).ToArray(),
                            Values = perBarangay.Select(x => (double)x.caught).ToArray(),
                            Color = "14B8A6",
                        },
                    },
                },
                new ChartSpec
                {
                    Title = "Caught per month",
                    Anchor = ("L", 9, "S", 26),
                    Horizontal = false,
                    CatRef = $"ChartData!$D$2:$D${matrix.Months.Count + 1}",
                    Series = new[]
                    {
                        new ChartSeries
                        {
                            Name = "Male",
                            ValRef = $"ChartData!$E$2:$E${matrix.Months.Count + 1}",
                            Categories = matrix.Months.ToArray(),
                            Values = matrix.Total.Months.Select(mo => (double)mo.Sum(c => c.Male)).ToArray(),
                            Color = "3B82F6",
                        },
                        new ChartSeries
                        {
                            Name = "Female",
                            ValRef = $"ChartData!$F$2:$F${matrix.Months.Count + 1}",
                            Categories = matrix.Months.ToArray(),
                            Values = matrix.Total.Months.Select(mo => (double)mo.Sum(c => c.Female)).ToArray(),
                            Color = "EC4899",
                        },
                    },
                },
                new ChartSpec
                {
                    Title = "By age bracket",
                    Anchor = ("L", 28, "S", 45),
                    Horizontal = false,
                    CatRef = $"ChartData!$H$2:$H${matrix.Brackets.Count + 1}",
                    Series = new[]
                    {
                        new ChartSeries
                        {
                            Name = "Male",
                            ValRef = $"ChartData!$I$2:$I${matrix.Brackets.Count + 1}",
                            Categories = matrix.Brackets.ToArray(),
                            Values = matrix.Total.Total.Select(t => (double)t.Male).ToArray(),
                            Color = "3B82F6",
                        },
                        new ChartSeries
                        {
                            Name = "Female",
                            ValRef = $"ChartData!$J$2:$J${matrix.Brackets.Count + 1}",
                            Categories = matrix.Brackets.ToArray(),
                            Values = matrix.Total.Total.Select(t => (double)t.Female).ToArray(),
                            Color = "EC4899",
                        },
                    },
                },
            });
    }

    public byte[] BuildCurfewWorkbook(CurfewReport report, IReadOnlyList<CarRecordRow> records)
    {
        using var wb = new XLWorkbook();
        var summary = wb.Worksheets.Add("Summary");
        var locationsSheet = wb.Worksheets.Add("Locations");
        var recordsSheet = wb.Worksheets.Add("Records");
        var chartData = wb.Worksheets.Add("ChartData");

        // ── ChartData ──
        var byLocation = report.Locations
            .Where(l => l.Count > 0)
            .Select(l => (name: $"{l.Barangay} — {l.Location}", count: l.Count))
            .OrderByDescending(x => x.count)
            .ToList();
        chartData.Cell(1, 1).Value = "Location";
        chartData.Cell(1, 2).Value = "Caught";
        var row = 2;
        foreach (var (name, count) in byLocation)
        {
            chartData.Cell(row, 1).Value = name;
            chartData.Cell(row, 2).Value = count;
            row++;
        }
        var locationRows = row - 2;

        chartData.Cell(1, 4).Value = "LGU";
        chartData.Cell(1, 5).Value = "Children";
        var lrow = 2;
        foreach (var (lgu, count) in report.NonResidents)
        {
            chartData.Cell(lrow, 4).Value = lgu;
            chartData.Cell(lrow, 5).Value = count;
            lrow++;
        }
        var nonResidentRows = lrow - 2;

        // ── Summary ──
        summary.Cell(2, 2).Value = "Curfew Implementation";
        summary.Cell(2, 2).Style.Font.SetBold().Font.SetFontSize(18).Font.SetFontColor(Navy);
        summary.Cell(3, 2).Value = $"Curfew Implementation {report.QuarterLabel} Report — Social Welfare Development Office";
        summary.Cell(3, 2).Style.Font.SetFontColor(XLColor.FromHtml("#808080"));
        summary.Cell(4, 2).Value = $"as of {report.AsOf} · generated {DateTime.Now:MMM d, yyyy}";
        summary.Cell(4, 2).Style.Font.SetFontColor(XLColor.FromHtml("#808080"));

        Kpi(summary, "B6", "B7", "Children caught", report.TotalCaught.ToString());
        Kpi(summary, "D6", "D7", "Locations with catches", byLocation.Count.ToString());
        Kpi(summary, "F6", "F7", "Non-resident children", report.NonResidents.Values.Sum().ToString());
        chartData.Hide();

        // ── Locations sheet: official table ──
        locationsSheet.Cell(1, 1).Value = "LOCATION:";
        locationsSheet.Cell(1, 2).Value = "No. of children";
        locationsSheet.Range(1, 1, 1, 2).Style.Font.SetBold().Fill.SetBackgroundColor(HeaderFill)
            .Font.SetFontColor(XLColor.White);
        var lr = 2;
        foreach (var l in report.Locations)
        {
            locationsSheet.Cell(lr, 1).Value = $"{l.Barangay.ToUpper()}, ({l.Location})";
            locationsSheet.Cell(lr, 2).Value = l.Count;
            locationsSheet.Range(lr, 1, lr, 2).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            lr++;
        }
        locationsSheet.Cell(lr, 1).Value = "TOTAL (all locations)";
        locationsSheet.Cell(lr, 2).Value = report.TotalCaught;
        locationsSheet.Range(lr, 1, lr, 2).Style.Font.SetBold().Fill.SetBackgroundColor(TotalFill);
        locationsSheet.Column(1).Width = 55;
        locationsSheet.Column(2).Width = 18;

        // ── Records sheet ──
        WriteRecordsSheet(recordsSheet, records);

        return ExcelChartInjector.Inject(
            wb,
            summarySheetName: "Summary",
            charts: new[]
            {
                new ChartSpec
                {
                    Title = "Children caught per location",
                    Anchor = ("B", 9, "J", 39),
                    Horizontal = true,
                    CatRef = $"ChartData!$A$2:$A${locationRows + 1}",
                    Series = new[]
                    {
                        new ChartSeries
                        {
                            Name = "Children caught",
                            ValRef = $"ChartData!$B$2:$B${locationRows + 1}",
                            Categories = byLocation.Select(x => x.name).ToArray(),
                            Values = byLocation.Select(x => (double)x.count).ToArray(),
                            Color = "F59E0B",
                        },
                    },
                },
                new ChartSpec
                {
                    Title = "Non-resident children by home LGU",
                    Anchor = ("L", 9, "S", 27),
                    Horizontal = true,
                    CatRef = $"ChartData!$D$2:$D${nonResidentRows + 1}",
                    Series = new[]
                    {
                        new ChartSeries
                        {
                            Name = "Children",
                            ValRef = $"ChartData!$E$2:$E${nonResidentRows + 1}",
                            Categories = report.NonResidents.Keys.ToArray(),
                            Values = report.NonResidents.Values.Select(v => (double)v).ToArray(),
                            Color = "8B5CF6",
                        },
                    },
                },
            });
    }

    // ────────────────────────────── helpers ──────────────────────────────

    private static void Kpi(IXLWorksheet sheet, string labelCell, string valueCell, string label, string value)
    {
        sheet.Cell(valueCell).Value = value;
        sheet.Cell(valueCell).Style.Font.SetBold().Font.SetFontSize(20).Font.SetFontColor(Navy);
        sheet.Cell(labelCell).Value = label;
        sheet.Cell(labelCell).Style.Font.SetFontColor(XLColor.FromHtml("#808080"));
    }

    private static void WriteRecordsSheet(IXLWorksheet recordsSheet, IReadOnlyList<CarRecordRow> records)
    {
        var headers = new[] { "Date", "Barangay", "Location", "Unit", "Child", "Sex", "Age", "Age bracket", "Disposition", "Residence LGU" };
        for (var i = 0; i < headers.Length; i++)
        {
            recordsSheet.Cell(1, i + 1).Value = headers[i];
            recordsSheet.Cell(1, i + 1).Style.Font.SetBold().Fill.SetBackgroundColor(HeaderFill)
                .Font.SetFontColor(XLColor.White);
        }
        var r = 2;
        foreach (var rec in records)
        {
            recordsSheet.Cell(r, 1).Value = rec.Date.ToString("yyyy-MM-dd HH:mm");
            recordsSheet.Cell(r, 2).Value = rec.Barangay;
            recordsSheet.Cell(r, 3).Value = rec.Location ?? "—";
            recordsSheet.Cell(r, 4).Value = rec.Unit ?? "—";
            recordsSheet.Cell(r, 5).Value = rec.ChildName;
            recordsSheet.Cell(r, 6).Value = rec.Sex;
            recordsSheet.Cell(r, 7).Value = rec.Age?.ToString() ?? "";
            recordsSheet.Cell(r, 8).Value = rec.BracketLabel;
            recordsSheet.Cell(r, 9).Value = rec.Disposition ?? "—";
            recordsSheet.Cell(r, 10).Value = rec.ResidenceLgu ?? "—";
            r++;
        }
        recordsSheet.Columns().AdjustToContents(1, Math.Max(r - 1, 1));
        recordsSheet.SheetView.FreezeRows(1);
    }

    private static void BuildMatrixSheet(IXLWorksheet ws, CarMatrixReport r, int official)
    {
        ws.Cell(2, 2).Value = "Children at Risk (CAR) Cases Served — SOCIAL WELFARE DEVELOPMENT OFFICE";
        ws.Range(2, 2, 2, 2 + r.Months.Count * (official * 2 + 2)).Merge()
            .Style.Font.SetBold().Font.SetFontSize(13).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        ws.Cell(3, 2).Value = $"Month of. ({r.QuarterLabel})";
        ws.Range(3, 2, 3, 2 + r.Months.Count * (official * 2 + 2)).Merge()
            .Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        // header row 4: barangay col + month groups
        ws.Cell(4, 1).Value = "BARANGAYS";
        ws.Range(4, 1, 6, 1).Merge().Style.Font.SetBold()
            .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
        ws.Range(4, 1, 6, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        for (var m = 0; m < r.Months.Count; m++)
        {
            var c0 = 2 + m * (official * 2 + 2);
            ws.Cell(4, c0).Value = $"Month of ({r.Months[m]})";
            ws.Range(4, c0, 4, c0 + official * 2 + 1).Merge().Style.Font.SetBold()
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            for (var b = 0; b < official; b++)
            {
                ws.Cell(5, c0 + b * 2).Value = r.Brackets[b];
                ws.Range(5, c0 + b * 2, 5, c0 + b * 2 + 1).Merge().Style.Font.SetBold()
                    .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ws.Cell(6, c0 + b * 2).Value = "Male";
                ws.Cell(6, c0 + b * 2 + 1).Value = "Female";
            }
            ws.Cell(5, c0 + official * 2).Value = $"Total ({r.Months[m]})";
            ws.Range(5, c0 + official * 2, 5, c0 + official * 2 + 1).Merge().Style.Font.SetBold()
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            ws.Cell(6, c0 + official * 2).Value = "Male";
            ws.Cell(6, c0 + official * 2 + 1).Value = "Female";
        }
        ws.Range(4, 1, 6, 2 + r.Months.Count * (official * 2 + 1)).Style
            .Fill.SetBackgroundColor(XLColor.FromHtml("#DDEBF7"))
            .Border.SetOutsideBorder(XLBorderStyleValues.Thin)
            .Border.SetInsideBorder(XLBorderStyleValues.Thin);

        var row = 7;
        foreach (var br in r.Rows)
        {
            ws.Cell(row, 1).Value = br.Barangay.ToUpper();
            AppendMatrixValues(ws, row, br, official);
            row++;
        }

        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 1).Style.Font.SetBold();
        AppendMatrixValues(ws, row, r.Total, official, bold: true);
        ws.Range(row, 1, row, 2 + r.Months.Count * (official * 2 + 1)).Style
            .Fill.SetBackgroundColor(TotalFill);

        ws.Column(1).Width = 22;
        ws.SheetView.FreezeColumns(1);
        ws.SheetView.FreezeRows(6);
    }

    private static void AppendMatrixValues(IXLWorksheet ws, int row, CarMatrixRow br, int official, bool bold = false)
    {
        var col = 2;
        for (var m = 0; m < br.Months.Length; m++)
        {
            int monthMale = 0, monthFemale = 0;
            for (var b = 0; b < official; b++)
            {
                ws.Cell(row, col).Value = br.Months[m][b].Male;
                ws.Cell(row, col).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                col++;
                ws.Cell(row, col).Value = br.Months[m][b].Female;
                ws.Cell(row, col).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                col++;
                monthMale += br.Months[m][b].Male;
                monthFemale += br.Months[m][b].Female;
            }
            ws.Cell(row, col).Value = monthMale;
            ws.Cell(row, col).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Font.SetBold();
            col++;
            ws.Cell(row, col).Value = monthFemale;
            ws.Cell(row, col).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Font.SetBold();
            col++;
        }
        if (bold) ws.Range(row, 2, row, col - 1).Style.Font.SetBold();
    }
}
