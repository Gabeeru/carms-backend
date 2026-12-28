using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CARMS.Api.Controllers.MasterData;

/// <summary>Shared plumbing for lookup-list resources. Reads: any signed-in user. Writes: Admin only.</summary>
[Authorize]
[ApiController]
public abstract class MasterDataControllerBase(CARMSDbContext db) : ControllerBase
{
    protected readonly CARMSDbContext Db = db;

    /// <summary>Maps a unique-index violation to 409; anything else to 500.</summary>
    protected IActionResult HandleSaveError(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: "23505" }
            ? Conflict(new { error = "An entry with this name already exists." })
            : StatusCode(StatusCodes.Status500InternalServerError, new { error = "Could not save." });
}
