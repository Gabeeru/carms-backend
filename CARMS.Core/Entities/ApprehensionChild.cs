namespace CARMS.Core.Entities;

/// <summary>Join record: one child caught in one apprehension, with the disposition applied.</summary>
public class ApprehensionChild
{
    public int Id { get; set; }

    public int ApprehensionId { get; set; }
    public Apprehension Apprehension { get; set; } = null!;

    public int ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public int? DispositionId { get; set; }
    public MasterData.Disposition? Disposition { get; set; }
}
