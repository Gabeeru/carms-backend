namespace CARMS.Core.Entities.MasterData;

/// <summary>An apprehension spot/landmark (e.g. "Poblacion crossroads", "Bangbang Gym"), tagged to its barangay.</summary>
public class Location : IMasterDataItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int BarangayId { get; set; }
    public Barangay Barangay { get; set; } = null!;
    public bool IsActive { get; set; } = true;

    public string DisplayName => Name;
}
