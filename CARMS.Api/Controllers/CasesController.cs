using CARMS.Api.Dtos;
using CARMS.Core.Entities;
using CARMS.Core.Enums;
using CARMS.Infrastructure.Data;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

/// <summary>CAR case management: open cases per child, append-only notes, services rendered, status flow.</summary>
[ApiController]
[Route("cases")]
[Authorize(Policy = "Contributor")]
public class CasesController(
    CARMSDbContext db,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    /// <summary>List cases, newest first. Optional filters: status, childId.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CaseListItem>>> GetAll(
        [FromQuery] CarCaseStatus? status, [FromQuery] int? childId)
    {
        var query = db.CarCases
            .AsNoTracking()
            .Include(c => c.Child)
            .Include(c => c.Notes)
            .Include(c => c.Services)
            .AsQueryable();

        if (status is not null)
            query = query.Where(c => c.Status == status);
        if (childId is > 0)
            query = query.Where(c => c.ChildId == childId);

        var cases = await query
            .OrderByDescending(c => c.OpenedAt)
            .ToListAsync();

        return cases.Select(c => new CaseListItem(
            c.Id,
            c.ChildId,
            $"{c.Child!.LastName}, {c.Child.FirstName}",
            c.Status,
            c.OpenedAt,
            c.ClosedAt,
            c.RiskCategory,
            c.Notes.Count,
            c.Services.Count)).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CaseDetail>> Get(int id)
    {
        var c = await db.CarCases
            .AsNoTracking()
            .Include(x => x.Child)
            .Include(x => x.Notes.OrderByDescending(n => n.CreatedAt))
            .Include(x => x.Services).ThenInclude(s => s.ServiceType)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (c is null) return NotFound();

        return new CaseDetail(
            c.Id,
            c.ChildId,
            $"{c.Child!.LastName}, {c.Child.FirstName}",
            c.Status,
            c.OpenedAt,
            c.ClosedAt,
            c.RiskCategory,
            c.Notes.Select(n => new CaseNoteItem(n.Id, n.AuthorName, n.Note, n.CreatedAt)).ToList(),
            c.Services
                .OrderByDescending(s => s.RenderedOn)
                .Select(s => new CaseServiceItem(s.Id, s.ServiceType.Label, s.RenderedOn, s.Notes)).ToList());
    }

    /// <summary>Opens a case for a child. Only one open case per child at a time.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreateCaseRequest request)
    {
        var child = await db.Children.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ChildId);
        if (child is null) return BadRequest(new { error = "Unknown child." });

        var hasOpen = await db.CarCases.AnyAsync(c =>
            c.ChildId == request.ChildId &&
            (c.Status == CarCaseStatus.Open || c.Status == CarCaseStatus.Monitoring));
        if (hasOpen)
            return Conflict(new { error = "This child already has an open case. Close it before opening another." });

        var carCase = new CarCase
        {
            ChildId = request.ChildId,
            OpenedAt = DateTime.Now,
            Status = CarCaseStatus.Open,
            RiskCategory = request.RiskCategory?.Trim()
        };

        db.CarCases.Add(carCase);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = carCase.Id }, new { id = carCase.Id });
    }

    /// <summary>Updates status and/or risk category. Closing stamps ClosedAt; reopening clears it.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateCaseRequest request)
    {
        var carCase = await db.CarCases.FindAsync(id);
        if (carCase is null) return NotFound();

        if (request.Status is not null)
        {
            carCase.Status = request.Status.Value;
            carCase.ClosedAt = request.Status.Value is CarCaseStatus.Closed or CarCaseStatus.Transferred
                ? DateTime.Now
                : null;
        }
        if (request.RiskCategory is not null)
            carCase.RiskCategory = request.RiskCategory.Trim();

        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Appends a case note. Notes are append-only (never edited or deleted).</summary>
    [HttpPost("{id:int}/notes")]
    public async Task<IActionResult> AddNote(int id, AddNoteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Note))
            return BadRequest(new { error = "Note text is required." });

        var carCase = await db.CarCases.FindAsync(id);
        if (carCase is null) return NotFound();

        var user = await userManager.FindByIdAsync(CurrentUserId);

        db.CarCaseNotes.Add(new CarCaseNote
        {
            CarCaseId = id,
            AuthorId = CurrentUserId,
            AuthorName = user?.DisplayName ?? User.Identity?.Name ?? "unknown",
            Note = request.Note.Trim(),
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Records a service rendered within the case.</summary>
    [HttpPost("{id:int}/services")]
    public async Task<IActionResult> AddService(int id, AddServiceRequest request)
    {
        var carCase = await db.CarCases.FindAsync(id);
        if (carCase is null) return NotFound();

        var serviceTypeExists = await db.ServiceTypes.AnyAsync(s => s.Id == request.ServiceTypeId);
        if (!serviceTypeExists)
            return BadRequest(new { error = "Unknown service type." });

        db.CaseServices.Add(new CaseService
        {
            CarCaseId = id,
            ServiceTypeId = request.ServiceTypeId,
            RenderedOn = request.RenderedOn,
            Notes = request.Notes?.Trim()
        });

        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Removes a mistakenly-entered service entry. Notes cannot be deleted.</summary>
    [HttpDelete("{id:int}/services/{caseServiceId:int}")]
    public async Task<IActionResult> RemoveService(int id, int caseServiceId)
    {
        var service = await db.CaseServices
            .FirstOrDefaultAsync(s => s.Id == caseServiceId && s.CarCaseId == id);
        if (service is null) return NotFound();

        db.CaseServices.Remove(service);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private string CurrentUserId =>
        User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
}
