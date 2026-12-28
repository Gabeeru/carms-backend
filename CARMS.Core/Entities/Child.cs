namespace CARMS.Core.Entities;

/// <summary>One child record — shared across apprehensions and CAR cases.</summary>
public class Child
{
    public int Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    /// <summary>"Male" / "Female" — matches the quarterly report columns.</summary>
    public string Sex { get; set; } = string.Empty;

    public DateOnly? BirthDate { get; set; }

    /// <summary>Report age bracket — fallback when birthdate is unknown (e.g. backfilled records).</summary>
    public int? AgeBracketId { get; set; }
    public MasterData.AgeBracket? AgeBracket { get; set; }

    /// <summary>Residence barangay — null for non-resident children.</summary>
    public int? BarangayId { get; set; }
    public MasterData.Barangay? Barangay { get; set; }

    /// <summary>Home LGU for non-resident children (neighboring cities/municipalities).</summary>
    public int? ResidenceLguId { get; set; }
    public MasterData.ResidenceLgu? ResidenceLgu { get; set; }

    public string? GuardianName { get; set; }
    public string? GuardianContact { get; set; }

    /// <summary>When true, shared/exported reports must mask this child's name.</summary>
    public bool MaskedInReports { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<ApprehensionChild> Apprehensions { get; set; } = [];
    public ICollection<CarCase> Cases { get; set; } = [];
}
