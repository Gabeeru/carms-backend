namespace CARMS.Core.Entities.MasterData;

/// <summary>Where an apprehended child resides — the home LGU itself or a neighboring partner LGU.</summary>
public class ResidenceLgu : IMasterDataItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>True for the home LGU itself (resident children).</summary>
    public bool IsLocal { get; set; }
    public bool IsActive { get; set; } = true;

    public string DisplayName => Name;
}
