namespace CARMS.Core.Entities.MasterData;

/// <summary>Report age bracket. Locked to the official quarterly report format — must not be renamed or removed.</summary>
public class AgeBracket : IMasterDataItem
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsLocked { get; set; }
    public bool IsActive { get; set; } = true;

    public string DisplayName => Label;
}
