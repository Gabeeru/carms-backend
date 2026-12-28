using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers.MasterData;

/// <summary>Age brackets are locked to the quarterly report format — read-only.</summary>
[Route("master-data/age-brackets")]
public class AgeBracketsController(CARMSDbContext db) : MasterDataControllerBase(db)
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AgeBracketDto>>> GetAll() =>
        await Db.AgeBrackets.AsNoTracking()
            .OrderBy(a => a.SortOrder)
            .Select(a => new AgeBracketDto(a.Id, a.Label, a.SortOrder, a.IsActive))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AgeBracketDto>> Get(int id)
    {
        var item = await Db.AgeBrackets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return item is null ? NotFound() : new AgeBracketDto(item.Id, item.Label, item.SortOrder, item.IsActive);
    }
}
