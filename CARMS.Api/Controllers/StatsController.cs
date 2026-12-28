using CARMS.Api.Dtos;
using CARMS.Api.Services;
using CARMS.Core.Enums;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

[ApiController]
[Route("stats")]
[Authorize]
public class StatsController(CARMSDbContext db, ReportService reports) : ControllerBase
{
    public record StatsResponse(int TotalChildren, int ApprehensionsThisMonth, int OpenCases);

    [HttpGet]
    public async Task<StatsResponse> Get()
    {
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        return new StatsResponse(
            await db.Children.CountAsync(),
            await db.Apprehensions.CountAsync(a => a.OccurredAt >= monthStart),
            await db.CarCases.CountAsync(c =>
                c.Status == CarCaseStatus.Open || c.Status == CarCaseStatus.Monitoring));
    }

    /// <summary>Year-level dashboard aggregation (per month, barangay, bracket, top locations).</summary>
    [HttpGet("overview")]
    public async Task<YearOverview> Overview([FromQuery] int? year) =>
        await reports.OverviewAsync(year ?? DateTime.Now.Year);
}
