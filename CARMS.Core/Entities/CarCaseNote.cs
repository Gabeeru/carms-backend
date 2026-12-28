namespace CARMS.Core.Entities;

/// <summary>Append-only case note — never edited or deleted, for confidentiality integrity.</summary>
public class CarCaseNote
{
    public int Id { get; set; }

    public int CarCaseId { get; set; }
    public CarCase CarCase { get; set; } = null!;

    /// <summary>Identity user id of the author.</summary>
    public string? AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
