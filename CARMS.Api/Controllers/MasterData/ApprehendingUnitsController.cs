using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using CARMS.Core.Entities.MasterData;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers.MasterData;

[Route("master-data/apprehending-units")]
public class ApprehendingUnitsController(CARMSDbContext db) : MasterDataControllerBase(db)
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<LookupItemDto>>> GetAll() =>
        await Db.ApprehendingUnits.AsNoTracking()
            .OrderBy(u => u.Label)
            .Select(u => new LookupItemDto(u.Id, u.Label, u.IsActive))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LookupItemDto>> Get(int id)
    {
        var item = await Db.ApprehendingUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        return item is null ? NotFound() : new LookupItemDto(item.Id, item.Label, item.IsActive);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(LookupWrite request)
    {
        var item = new ApprehendingUnit { Label = request.Label.Trim(), IsActive = request.IsActive };
        Db.ApprehendingUnits.Add(item);
        try
        {
            await Db.SaveChangesAsync();
            return CreatedAtAction(nameof(Get), new { id = item.Id },
                new LookupItemDto(item.Id, item.Label, item.IsActive));
        }
        catch (DbUpdateException ex) { return HandleSaveError(ex); }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, LookupWrite request)
    {
        var item = await Db.ApprehendingUnits.FindAsync(id);
        if (item is null) return NotFound();

        item.Label = request.Label.Trim();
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
        var item = await Db.ApprehendingUnits.FindAsync(id);
        if (item is null) return NotFound();
        item.IsActive = !item.IsActive;
        await Db.SaveChangesAsync();
        return NoContent();
    }
}
