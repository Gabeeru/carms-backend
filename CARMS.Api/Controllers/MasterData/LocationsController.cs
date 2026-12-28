using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers.MasterData;

[Route("master-data/locations")]
public class LocationsController(CARMSDbContext db) : MasterDataControllerBase(db)
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<LocationListItem>>> GetAll() =>
        await Db.Locations.AsNoTracking()
            .Include(l => l.Barangay)
            .OrderBy(l => l.Barangay!.Name).ThenBy(l => l.Name)
            .Select(l => new LocationListItem(l.Id, l.Name, l.BarangayId, l.Barangay!.Name, l.IsActive))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LocationListItem>> Get(int id)
    {
        var item = await Db.Locations.AsNoTracking()
            .Include(l => l.Barangay)
            .FirstOrDefaultAsync(l => l.Id == id);
        return item is null
            ? NotFound()
            : new LocationListItem(item.Id, item.Name, item.BarangayId, item.Barangay!.Name, item.IsActive);
    }

    [HttpPost]
    [Authorize(Policy = "Contributor")]
    [ProducesResponseType(typeof(LocationListItem), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(LocationWrite request)
    {
        var item = new Core.Entities.MasterData.Location
        {
            Name = request.Label.Trim(),
            BarangayId = request.BarangayId,
            IsActive = request.IsActive
        };
        Db.Locations.Add(item);
        try
        {
            await Db.SaveChangesAsync();
            var barangayName = await Db.Barangays.AsNoTracking()
                .Where(b => b.Id == item.BarangayId)
                .Select(b => b.Name)
                .FirstAsync();
            return CreatedAtAction(nameof(Get), new { id = item.Id },
                new LocationListItem(item.Id, item.Name, item.BarangayId, barangayName, item.IsActive));
        }
        catch (DbUpdateException ex) { return HandleSaveError(ex); }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, LocationWrite request)
    {
        var item = await Db.Locations.FindAsync(id);
        if (item is null) return NotFound();

        item.Name = request.Label.Trim();
        item.BarangayId = request.BarangayId;
        item.IsActive = request.IsActive;
        try
        {
            await Db.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException ex) { return HandleSaveError(ex); }
    }

    [HttpPost("{id:int}/toggle-active")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var item = await Db.Locations.FindAsync(id);
        if (item is null) return NotFound();
        item.IsActive = !item.IsActive;
        await Db.SaveChangesAsync();
        return NoContent();
    }
}
