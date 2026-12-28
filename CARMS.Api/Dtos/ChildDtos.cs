namespace CARMS.Api.Dtos;

// ---- reads ----

public record ChildListItem(
    int Id,
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    string? AgeBracketLabel,
    string? BarangayName,
    string? ResidenceLguName,
    bool MaskedInReports,
    int TimesCaught);

public record ApprehensionHistoryItem(
    int ApprehensionId,
    DateTime OccurredAt,
    string BarangayName,
    string? LocationName,
    string? DispositionLabel);

public record CarCaseItem(
    int Id,
    string Status,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    string? RiskCategory);

public record ChildDetail(
    int Id,
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    string? AgeBracketLabel,
    int? AgeBracketId,
    int? BarangayId,
    string? BarangayName,
    int? ResidenceLguId,
    string? ResidenceLguName,
    string? GuardianName,
    string? GuardianContact,
    bool MaskedInReports,
    int TimesCaught,
    IReadOnlyList<ApprehensionHistoryItem> Apprehensions,
    IReadOnlyList<CarCaseItem> Cases);

public record ChildSearchItem(
    int Id,
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    string? AgeBracketLabel,
    string? ResidenceDisplay);

// ---- writes ----

public record ChildWrite(
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    int? AgeBracketId,
    int? BarangayId,
    int? ResidenceLguId,
    string? GuardianName,
    string? GuardianContact,
    bool MaskedInReports);
