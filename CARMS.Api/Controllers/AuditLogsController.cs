using CARMS.Api.Dtos;
using CARMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

/// <summary>Admin-only audit trail access (RA 10173 / RA 9344 accountability).</summary>
[ApiController]
[Route("audit-logs")]
[Authorize(Roles = "Admin")]
public class AuditLogsController(CARMSDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedAuditLogs>> GetAll(
        [FromQuery] string? action,
        [FromQuery] string? entity,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;

        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(l => l.Action == action.Trim());
        if (!string.IsNullOrWhiteSpace(entity))
            query = query.Where(l => l.Entity == entity.Trim());

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(l => l.At)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedAuditLogs(
            items.Select(l => new AuditLogItem(
                l.Id, l.UserId, l.UserName, l.Action, l.Entity, l.EntityId, l.At, l.Details)).ToList(),
            total, page, pageSize);
    }
}
