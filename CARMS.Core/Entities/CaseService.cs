namespace CARMS.Core.Entities;

/// <summary>A service rendered within a CAR case.</summary>
public class CaseService
{
    public int Id { get; set; }

    public int CarCaseId { get; set; }
    public CarCase CarCase { get; set; } = null!;

    public int ServiceTypeId { get; set; }
    public MasterData.ServiceType ServiceType { get; set; } = null!;

    public DateOnly RenderedOn { get; set; }
    public string? Notes { get; set; }
}
