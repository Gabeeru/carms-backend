namespace CARMS.Core.Entities.MasterData;

/// <summary>What happened to the child after apprehension (e.g. released to parent/guardian).</summary>
public class Disposition : IMasterDataItem
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public string DisplayName => Label;
}
