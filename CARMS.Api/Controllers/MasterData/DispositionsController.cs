using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using CARMS.Core.Entities.MasterData;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers.MasterData;

[Route("master-data/dispositions")]
public class DispositionsController(CARMSDbContext db) : MasterDataControllerBase(db)
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<LookupItemDto>>> GetAll() =>
        await Db.Dispositions.AsNoTracking()
            .OrderBy(d => d.Label)
            .Select(d => new LookupItemDto(d.Id, d.Label, d.IsActive))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LookupItemDto>> Get(int id)
    {
        var item = await Db.Dispositions.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        return item is null ? NotFound() : new LookupItemDto(item.Id, item.Label, item.IsActive);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(LookupWrite request)
    {
        var item = new Disposition { Label = request.Label.Trim(), IsActive = request.IsActive };
        Db.Dispositions.Add(item);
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
        var item = await Db.Dispositions.FindAsync(id);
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
        var item = await Db.Dispositions.FindAsync(id);
        if (item is null) return NotFound();
        item.IsActive = !item.IsActive;
        await Db.SaveChangesAsync();
        return NoContent();
    }
}
