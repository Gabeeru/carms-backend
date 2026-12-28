using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using CARMS.Core.Entities.MasterData;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers.MasterData;

[Route("master-data/residence-lgus")]
public class ResidenceLgusController(CARMSDbContext db) : MasterDataControllerBase(db)
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ResidenceLguListItem>>> GetAll() =>
        await Db.ResidenceLgus.AsNoTracking()
            .OrderBy(l => l.Name)
            .Select(l => new ResidenceLguListItem(l.Id, l.Name, l.IsLocal, l.IsActive))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResidenceLguListItem>> Get(int id)
    {
        var item = await Db.ResidenceLgus.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id);
        return item is null
            ? NotFound()
            : new ResidenceLguListItem(item.Id, item.Name, item.IsLocal, item.IsActive);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(ResidenceLguWrite request)
    {
        var item = new ResidenceLgu
        {
            Name = request.Label.Trim(),
            IsLocal = request.IsLocal,
            IsActive = request.IsActive
        };
        Db.ResidenceLgus.Add(item);
        try
        {
            await Db.SaveChangesAsync();
            return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
        }
        catch (DbUpdateException ex) { return HandleSaveError(ex); }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, ResidenceLguWrite request)
    {
        var item = await Db.ResidenceLgus.FindAsync(id);
        if (item is null) return NotFound();

        item.Name = request.Label.Trim();
        item.IsLocal = request.IsLocal;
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
        var item = await Db.ResidenceLgus.FindAsync(id);
        if (item is null) return NotFound();
        item.IsActive = !item.IsActive;
        await Db.SaveChangesAsync();
        return NoContent();
    }
}
