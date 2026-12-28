using CARMS.Api.Dtos;
using CARMS.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARMS.Api.Controllers;

/// <summary>Quarterly reports: JSON previews + styled Excel exports with native charts.</summary>
[ApiController]
[Route("reports")]
[Authorize]
public class ReportsController(ReportService reports, ExcelExportService excel, PdfExportService pdf) : ControllerBase
{
    [HttpGet("car-cases")]
    public async Task<ActionResult<CarMatrixReport>> CarCases([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        return await reports.CarCasesAsync(year, quarter);
    }

    [HttpGet("curfew-implementation")]
    public async Task<ActionResult<CurfewReport>> CurfewImplementation([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        return await reports.CurfewAsync(year, quarter);
    }

    /// <summary>Excel export: Summary + charts, official CAR Matrix, and a flat Records sheet.</summary>
    [HttpGet("car-cases/export")]
    public async Task<IActionResult> ExportCarCases([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        var matrix = await reports.CarCasesAsync(year, quarter);
        var records = await reports.RecordsAsync(year, quarter);
        var file = excel.BuildCarCasesWorkbook(matrix, records);
        var label = ReportService.QuarterLabel(year, quarter).Replace(" - ", "-");
        return File(file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"CAR-Cases-Served-{label}.xlsx");
    }

    /// <summary>Excel export: Summary + charts, Locations table, and a flat Records sheet.</summary>
    [HttpGet("curfew-implementation/export")]
    public async Task<IActionResult> ExportCurfewImplementation([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        var report = await reports.CurfewAsync(year, quarter);
        var records = await reports.RecordsAsync(year, quarter);
        var file = excel.BuildCurfewWorkbook(report, records);
        var label = ReportService.QuarterLabel(year, quarter).Replace(" - ", "-");
        return File(file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Curfew-Implementation-{label}.xlsx");
    }

    /// <summary>PDF export: print-ready CAR matrix for signature copies.</summary>
    [HttpGet("car-cases/export-pdf")]
    public async Task<IActionResult> ExportCarCasesPdf([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        var matrix = await reports.CarCasesAsync(year, quarter);
        var file = pdf.BuildCarCasesDocument(matrix);
        var label = ReportService.QuarterLabel(year, quarter).Replace(" - ", "-");
        return File(file, "application/pdf", $"CAR-Cases-Served-{label}.pdf");
    }

    /// <summary>PDF export: print-ready curfew implementation report for signature copies.</summary>
    [HttpGet("curfew-implementation/export-pdf")]
    public async Task<IActionResult> ExportCurfewImplementationPdf([FromQuery] int year, [FromQuery] int quarter)
    {
        if (quarter is < 1 or > 4) return BadRequest(new { error = "quarter must be 1-4." });
        var report = await reports.CurfewAsync(year, quarter);
        var file = pdf.BuildCurfewDocument(report);
        var label = ReportService.QuarterLabel(year, quarter).Replace(" - ", "-");
        return File(file, "application/pdf", $"Curfew-Implementation-{label}.pdf");
    }
}
