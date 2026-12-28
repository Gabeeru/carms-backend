using CARMS.Core.Enums;

namespace CARMS.Core.Entities;

/// <summary>A Children at Risk (CAR) case opened for one child.</summary>
public class CarCase
{
    public int Id { get; set; }

    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public DateTime OpenedAt { get; set; }
    public CarCaseStatus Status { get; set; } = CarCaseStatus.Open;
    public string? RiskCategory { get; set; }
    public DateTime? ClosedAt { get; set; }

    public ICollection<CarCaseNote> Notes { get; set; } = [];
    public ICollection<CaseService> Services { get; set; } = [];
}
