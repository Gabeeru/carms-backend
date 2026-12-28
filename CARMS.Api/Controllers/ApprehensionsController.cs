using CARMS.Api.Dtos;
using CARMS.Core.Entities;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

[ApiController]
[Route("apprehensions")]
[Authorize]
public class ApprehensionsController(CARMSDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ApprehensionListItem>>> GetAll()
    {
        var items = await db.Apprehensions
            .AsNoTracking()
            .Include(a => a.Barangay)
            .Include(a => a.Location)
            .Include(a => a.ApprehendingUnit)
            .Include(a => a.Children)
            .OrderByDescending(a => a.OccurredAt)
            .Take(100)
            .ToListAsync();

        return items.Select(a => new ApprehensionListItem(
            a.Id, a.OccurredAt, a.Barangay?.Name ?? "", a.Location?.Name,
            a.ApprehendingUnit?.Label, a.Children.Count)).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Dtos.ApprehensionDetail>> Get(int id)
    {
        var a = await db.Apprehensions
            .AsNoTracking()
            .Include(x => x.Barangay)
            .Include(x => x.Location)
            .Include(x => x.ApprehendingUnit)
            .Include(x => x.Children).ThenInclude(ac => ac.Child).ThenInclude(c => c!.ResidenceLgu)
            .Include(x => x.Children).ThenInclude(ac => ac.Child).ThenInclude(c => c!.AgeBracket)
            .Include(x => x.Children).ThenInclude(ac => ac.Disposition)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (a is null) return NotFound();

        // Total apprehensions per attached child (for the "repeat" flag) — a grouped
        // query instead of a Child->Apprehensions include, which cycles in no-tracking queries.
        var childIds = a.Children.Select(x => x.ChildId).ToList();
        var catchCounts = await db.ApprehensionChildren
            .Where(x => childIds.Contains(x.ChildId))
            .GroupBy(x => x.ChildId)
            .Select(g => new { ChildId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ChildId, x => x.Count);

        return Ok(new ApprehensionDetail(
            a.Id, a.OccurredAt, a.BarangayId, a.Barangay?.Name ?? "",
            a.LocationId, a.Location?.Name,
            a.ApprehendingUnitId, a.ApprehendingUnit?.Label,
            a.Notes,
            a.Children.Select(ac => new ApprehensionChildItem(
                ac.Id,
                ac.ChildId,
                ac.Child!.FirstName,
                ac.Child.LastName,
                ac.Child.Sex,
                ac.Child.BirthDate,
                ac.Child.AgeBracket?.Label,
                ac.Child.Barangay?.Name ?? ac.Child.ResidenceLgu?.Name,
                catchCounts.GetValueOrDefault(ac.ChildId) > 1,
                ac.DispositionId,
                ac.Disposition?.Label)).ToList()));
    }

    [HttpPost]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> Create(CreateApprehensionRequest request)
    {
        if (request.OccurredAt == default)
            return BadRequest(new { error = "OccurredAt is required." });
        if (request.OccurredAt > DateTime.Now.AddHours(12))
            return BadRequest(new { error = "OccurredAt cannot be in the future." });
        if (!await db.Barangays.AnyAsync(b => b.Id == request.BarangayId))
            return BadRequest(new { error = "Unknown barangay." });
        if (request.LocationId is not null &&
            !await db.Locations.AnyAsync(l => l.Id == request.LocationId))
            return BadRequest(new { error = "Unknown location." });

        // The column is 'timestamp without time zone' (local wall-clock, PH).
        // Normalize the Kind so Npgsql never receives Kind=Utc (clients that
        // send a trailing Z are converted back to server-local wall-clock).
        var occurredAt = request.OccurredAt.Kind == DateTimeKind.Utc
            ? DateTime.SpecifyKind(request.OccurredAt.ToLocalTime(), DateTimeKind.Unspecified)
            : DateTime.SpecifyKind(request.OccurredAt, DateTimeKind.Unspecified);

        var apprehension = new Apprehension
        {
            OccurredAt = occurredAt,
            BarangayId = request.BarangayId,
            LocationId = request.LocationId,
            ApprehendingUnitId = request.ApprehendingUnitId,
            Notes = request.Notes?.Trim(),
            EncodedById = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            CreatedAt = DateTime.UtcNow
        };

        db.Apprehensions.Add(apprehension);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = apprehension.Id }, new { id = apprehension.Id });
    }

    /// <summary>Correct an incident's date/time, barangay, location, unit, or notes (audit-logged).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> Update(int id, UpdateApprehensionRequest request)
    {
        var a = await db.Apprehensions.FirstOrDefaultAsync(x => x.Id == id);
        if (a is null) return NotFound();

        if (request.OccurredAt == default)
            return BadRequest(new { error = "OccurredAt is required." });
        if (request.OccurredAt > DateTime.Now.AddHours(12))
            return BadRequest(new { error = "OccurredAt cannot be in the future." });
        if (!await db.Barangays.AnyAsync(b => b.Id == request.BarangayId))
            return BadRequest(new { error = "Unknown barangay." });
        if (request.LocationId is not null &&
            !await db.Locations.AnyAsync(l => l.Id == request.LocationId))
            return BadRequest(new { error = "Unknown location." });
        if (request.ApprehendingUnitId is not null &&
            !await db.ApprehendingUnits.AnyAsync(u => u.Id == request.ApprehendingUnitId))
            return BadRequest(new { error = "Unknown apprehending unit." });

        var occurredAt = request.OccurredAt.Kind == DateTimeKind.Utc
            ? DateTime.SpecifyKind(request.OccurredAt.ToLocalTime(), DateTimeKind.Unspecified)
            : DateTime.SpecifyKind(request.OccurredAt, DateTimeKind.Unspecified);

        a.OccurredAt = occurredAt;
        a.BarangayId = request.BarangayId;
        a.LocationId = request.LocationId;
        a.ApprehendingUnitId = request.ApprehendingUnitId;
        a.Notes = request.Notes?.Trim();

        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Search children to attach to an incident; excludes already-attached children.</summary>
    [HttpGet("{id:int}/child-search")]
    public async Task<ActionResult<IEnumerable<ChildSearchItem>>> ChildSearch(int id, [FromQuery] string? q)
    {
        if (!await db.Apprehensions.AnyAsync(a => a.Id == id))
            return NotFound();

        if (string.IsNullOrWhiteSpace(q))
            return Array.Empty<ChildSearchItem>();

        var term = q.Trim();
        var attachedIds = await db.ApprehensionChildren
            .Where(ac => ac.ApprehensionId == id)
            .Select(ac => ac.ChildId)
            .ToListAsync();

        var matches = await db.Children
            .AsNoTracking()
            .Include(c => c.Barangay)
            .Include(c => c.ResidenceLgu)
            .Include(c => c.AgeBracket)
            .Where(c => EF.Functions.ILike(c.FirstName, $"%{term}%") ||
                        EF.Functions.ILike(c.LastName, $"%{term}%"))
            .OrderBy(c => c.LastName)
            .Take(20)
            .ToListAsync();

        return matches
            .Where(c => !attachedIds.Contains(c.Id))
            .Select(c => new ChildSearchItem(
                c.Id, c.FirstName, c.LastName, c.Sex, c.BirthDate,
                c.AgeBracket?.Label,
                c.Barangay?.Name ?? c.ResidenceLgu?.Name)).ToList();
    }

    /// <summary>Attach an existing child to the incident.</summary>
    [HttpPost("{id:int}/children")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> AttachChild(int id, AttachChildRequest request)
    {
        if (!await db.Apprehensions.AnyAsync(a => a.Id == id))
            return NotFound();
        if (!await db.Children.AnyAsync(c => c.Id == request.ChildId))
            return BadRequest(new { error = "Unknown child." });

        if (await db.ApprehensionChildren.AnyAsync(ac => ac.ApprehensionId == id && ac.ChildId == request.ChildId))
            return Conflict(new { error = "That child is already attached to this incident." });

        db.ApprehensionChildren.Add(new ApprehensionChild
        {
            ApprehensionId = id,
            ChildId = request.ChildId,
            DispositionId = request.DispositionId
        });

        try
        {
            await db.SaveChangesAsync();
            return Ok(new { ok = true });
        }
        catch (DbUpdateException)
        {
            return Conflict(new { error = "Could not attach that child." });
        }
    }

    /// <summary>Create a new child record and attach it to the incident in one step.</summary>
    [HttpPost("{id:int}/children/new")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> CreateAndAttach(int id, CreateAndAttachChildRequest request)
    {
        if (!await db.Apprehensions.AnyAsync(a => a.Id == id))
            return NotFound();
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            return BadRequest(new { error = "First and last name are required." });
        if (request.Sex is not "Male" and not "Female")
            return BadRequest(new { error = "Sex must be \"Male\" or \"Female\"." });

        var child = new Child
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Sex = request.Sex,
            BirthDate = request.BirthDate,
            AgeBracketId = request.AgeBracketId,
            ResidenceLguId = request.ResidenceLguId,
            BarangayId = request.BarangayId,
            CreatedAt = DateTime.UtcNow
        };

        db.Children.Add(child);
        db.ApprehensionChildren.Add(new ApprehensionChild
        {
            ApprehensionId = id,
            Child = child,
            DispositionId = request.DispositionId
        });

        try
        {
            await db.SaveChangesAsync();
            return CreatedAtAction(nameof(Get), new { id }, new { childId = child.Id });
        }
        catch (DbUpdateException)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Could not save." });
        }
    }

    /// <summary>Change the disposition recorded for one attached child (audit-logged).</summary>
    [HttpPut("{id:int}/children/{apprehensionChildId:int}")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> UpdateChild(
        int id, int apprehensionChildId, UpdateApprehensionChildRequest request)
    {
        var link = await db.ApprehensionChildren
            .FirstOrDefaultAsync(ac => ac.Id == apprehensionChildId && ac.ApprehensionId == id);

        if (link is null) return NotFound();
        if (request.DispositionId is not null &&
            !await db.Dispositions.AnyAsync(d => d.Id == request.DispositionId))
            return BadRequest(new { error = "Unknown disposition." });

        link.DispositionId = request.DispositionId;
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Remove a child from the incident.</summary>
    [HttpDelete("{id:int}/children/{apprehensionChildId:int}")]
    [Authorize(Policy = "Contributor")]
    public async Task<IActionResult> RemoveChild(int id, int apprehensionChildId)
    {
        var link = await db.ApprehensionChildren
            .FirstOrDefaultAsync(ac => ac.Id == apprehensionChildId && ac.ApprehensionId == id);

        if (link is null) return NotFound();

        db.ApprehensionChildren.Remove(link);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
