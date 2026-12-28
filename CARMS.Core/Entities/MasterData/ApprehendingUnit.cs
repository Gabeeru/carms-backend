namespace CARMS.Core.Entities.MasterData;

/// <summary>Who made the apprehension (Barangay Tanod, PNP, social welfare staff).</summary>
public class ApprehendingUnit : IMasterDataItem
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public string DisplayName => Label;
}
