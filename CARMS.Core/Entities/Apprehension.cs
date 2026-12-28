namespace CARMS.Core.Entities;

/// <summary>A curfew apprehension incident — one row per operation, with N children caught.</summary>
public class Apprehension
{
    public int Id { get; set; }

    /// <summary>When it happened (local wall-clock time, Philippines).</summary>
    public DateTime OccurredAt { get; set; }

    public int BarangayId { get; set; }
    public MasterData.Barangay Barangay { get; set; } = null!;

    public int? LocationId { get; set; }
    public MasterData.Location? Location { get; set; }

    public int? ApprehendingUnitId { get; set; }
    public MasterData.ApprehendingUnit? ApprehendingUnit { get; set; }

    /// <summary>Identity user id of the staff member who encoded the incident.</summary>
    public string? EncodedById { get; set; }

    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }

    public ICollection<ApprehensionChild> Children { get; set; } = [];
}
