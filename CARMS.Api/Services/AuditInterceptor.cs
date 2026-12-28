using CARMS.Core.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CARMS.Api.Services;

/// <summary>
/// Writes an AuditLog row for every Create/Update/Delete on sensitive entities.
/// Runs inside the same SaveChanges transaction as the change itself.
/// "View" events on child records are written explicitly by controllers.
/// </summary>
public class AuditInterceptor(IHttpContextAccessor httpContextAccessor) : SaveChangesInterceptor
{
    private static readonly HashSet<string> AuditedEntities =
    [
        nameof(Child), nameof(Apprehension), nameof(ApprehensionChild),
        nameof(CarCase), nameof(CarCaseNote), nameof(CaseService),
        "Barangay", "Location", "ResidenceLgu", "AgeBracket",
        "Disposition", "ServiceType", "ApprehendingUnit"
    ];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            CollectAudits(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            CollectAudits(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void CollectAudits(DbContext context)
    {
        var identity = httpContextAccessor.HttpContext?.User.Identity;
        if (identity?.IsAuthenticated != true)
            return; // boot-time seeding has no user to attribute

        var userName = identity.Name ?? "unknown";

        // Snapshot BEFORE adding AuditLog rows — adding while enumerating
        // the change tracker throws "collection was modified".
        var audited = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                        && AuditedEntities.Contains(e.Entity.GetType().Name))
            .ToList();

        foreach (var entry in audited)
        {
            var id = entry.Properties
                .FirstOrDefault(p => p.Metadata.Name == "Id")?
                .CurrentValue?.ToString() ?? "";

            var changes = entry.State == EntityState.Added
                ? "(new record)"
                : string.Join("; ", entry.Properties
                    .Where(p => p.IsModified && p.Metadata.Name != "ConcurrencyStamp")
                    .Select(p => $"{p.Metadata.Name}: {p.OriginalValue} → {p.CurrentValue}"));

            context.Add(new AuditLog
            {
                UserName = userName,
                Action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Modified => "Update",
                    _ => "Delete"
                },
                Entity = entry.Entity.GetType().Name,
                EntityId = id,
                At = DateTime.UtcNow,
                Details = changes
            });
        }
    }
}
