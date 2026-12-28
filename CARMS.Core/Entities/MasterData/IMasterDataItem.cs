namespace CARMS.Core.Entities.MasterData;

/// <summary>Common shape for admin-managed lookup lists (enables shared CRUD screens).</summary>
public interface IMasterDataItem
{
    int Id { get; }
    string DisplayName { get; }
    bool IsActive { get; set; }
}
