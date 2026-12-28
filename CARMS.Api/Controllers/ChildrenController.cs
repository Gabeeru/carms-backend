using CARMS.Api.Dtos;
using CARMS.Core.Entities;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

[ApiController]
[Route("children")]
[Authorize]
public class ChildrenController(CARMSDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ChildListItem>>> GetAll(
        [FromQuery] string? q, [FromQuery] int? barangayId)
    {
        var query = db.Children
            .AsNoTracking()
            .Include(c => c.Barangay)
            .Include(c => c.ResidenceLgu)
            .Include(c => c.AgeBracket)
            .Include(c => c.Apprehensions)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c =>
                EF.Functions.ILike(c.FirstName, $"%{term}%") ||
                EF.Functions.ILike(c.LastName, $"%{term}%"));
        }

        if (barangayId is > 0)
            query = query.Where(c => c.BarangayId == barangayId);

        var children = await query.OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync();

        return children.Select(c => new ChildListItem(
            c.Id, c.FirstName, c.LastName, c.Sex, c.BirthDate,
            c.AgeBracket?.Label,
            c.Barangay?.Name,
            c.ResidenceLgu?.Name,
            c.MaskedInReports,
            c.Apprehensions.Count)).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Dtos.ChildDetail>> Get(int id)
    {
        var child = await db.Children
            .AsNoTracking()
            .Include(c => c.Barangay)
            .Include(c => c.ResidenceLgu)
            .Include(c => c.AgeBracket)
            .Include(c => c.Apprehensions).ThenInclude(ac => ac.Apprehension).ThenInclude(a => a!.Barangay)
            .Include(c => c.Apprehensions).ThenInclude(ac => ac.Apprehension).ThenInclude(a => a!.Location)
            .Include(c => c.Apprehensions).ThenInclude(ac => ac.Disposition)
            .Include(c => c.Cases)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (child is null) return NotFound();

        // Viewing a child's record is itself audited (RA 10173 / RA 9344 confidentiality).
        db.AuditLogs.Add(new AuditLog
        {
            UserName = User.Identity?.Name ?? "unknown",
            Action = "View",
            Entity = nameof(Child),
            EntityId = id.ToString(),
            At = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        return Ok(new ChildDetail(
            child.Id, child.FirstName, child.LastName, child.Sex, child.BirthDate,
            child.AgeBracket?.Label, child.AgeBracketId,
            child.BarangayId, child.Barangay?.Name,
            child.ResidenceLguId, child.ResidenceLgu?.Name,
            child.GuardianName, child.GuardianContact, child.MaskedInReports,
            child.Apprehensions.Count,
            child.Apprehensions
                .OrderByDescending(ac => ac.Apprehension!.OccurredAt)
                .Select(ac => new ApprehensionHistoryItem(
                    ac.ApprehensionId,
                    ac.Apprehension!.OccurredAt,
                    ac.Apprehension.Barangay?.Name ?? "",
                    ac.Apprehension.Location?.Name,
                    ac.Disposition?.Label)).ToList(),
            child.Cases
                .Select(cs => new CarCaseItem(cs.Id, cs.Status.ToString(), cs.OpenedAt, cs.ClosedAt, cs.RiskCategory)).ToList()));
    }

    [HttpPost]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> Create(ChildWrite request)
    {
        var validation = Validate(request);
        if (validation is not null) return validation;

        var child = new Child
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Sex = request.Sex,
            BirthDate = request.BirthDate,
            AgeBracketId = request.AgeBracketId,
            BarangayId = request.BarangayId,
            ResidenceLguId = request.ResidenceLguId,
            GuardianName = request.GuardianName?.Trim(),
            GuardianContact = request.GuardianContact?.Trim(),
            MaskedInReports = request.MaskedInReports,
            CreatedAt = DateTime.UtcNow
        };

        db.Children.Add(child);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = child.Id }, new { id = child.Id });
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> Update(int id, ChildWrite request)
    {
        var validation = Validate(request);
        if (validation is not null) return validation;

        var child = await db.Children.FindAsync(id);
        if (child is null) return NotFound();

        child.FirstName = request.FirstName.Trim();
        child.LastName = request.LastName.Trim();
        child.Sex = request.Sex;
        child.BirthDate = request.BirthDate;
        child.AgeBracketId = request.AgeBracketId;
        child.BarangayId = request.BarangayId;
        child.ResidenceLguId = request.ResidenceLguId;
        child.GuardianName = request.GuardianName?.Trim();
        child.GuardianContact = request.GuardianContact?.Trim();
        child.MaskedInReports = request.MaskedInReports;

        await db.SaveChangesAsync();
        return NoContent();
    }

    private static BadRequestObjectResult? Validate(ChildWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            return new BadRequestObjectResult(new { error = "First and last name are required." });
        if (request.Sex is not "Male" and not "Female")
            return new BadRequestObjectResult(new { error = "Sex must be \"Male\" or \"Female\"." });
        return null;
    }
}
