namespace CARMS.Core.Entities;

/// <summary>One audit trail entry: who did what to which record, when.</summary>
public class AuditLog
{
    public long Id { get; set; }

    public string? UserId { get; set; }
    public string UserName { get; set; } = string.Empty;

    /// <summary>View / Create / Update / Delete / Export.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Entity name, e.g. "Child".</summary>
    public string Entity { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;

    public DateTime At { get; set; }
    public string? Details { get; set; }
}
