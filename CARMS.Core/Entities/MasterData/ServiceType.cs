namespace CARMS.Core.Entities.MasterData;

/// <summary>An intervention rendered to a child within a CAR case (counseling, referral, etc.).</summary>
public class ServiceType : IMasterDataItem
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public string DisplayName => Label;
}
