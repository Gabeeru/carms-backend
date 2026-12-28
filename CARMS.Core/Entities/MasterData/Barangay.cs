namespace CARMS.Core.Entities.MasterData;

/// <summary>A barangay of the local government unit. Groups apprehensions and feeds the CAR report rows.</summary>
public class Barangay : IMasterDataItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public string DisplayName => Name;

    public ICollection<Location> Locations { get; set; } = [];
}
