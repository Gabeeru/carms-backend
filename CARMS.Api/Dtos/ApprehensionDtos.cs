namespace CARMS.Api.Dtos;

// ---- reads ----

public record ApprehensionListItem(
    int Id,
    DateTime OccurredAt,
    string BarangayName,
    string? LocationName,
    string? UnitLabel,
    int ChildrenCount);

public record ApprehensionChildItem(
    int Id,
    int ChildId,
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    string? AgeBracketLabel,
    string? ResidenceDisplay,
    bool IsRepeat,
    int? DispositionId,
    string? DispositionLabel);

public record ApprehensionDetail(
    int Id,
    DateTime OccurredAt,
    int BarangayId,
    string BarangayName,
    int? LocationId,
    string? LocationName,
    int? ApprehendingUnitId,
    string? UnitLabel,
    string? Notes,
    IReadOnlyList<ApprehensionChildItem> Children);

// ---- writes ----

public record CreateApprehensionRequest(
    DateTime OccurredAt,
    int BarangayId,
    int? LocationId,
    int? ApprehendingUnitId,
    string? Notes);

public record UpdateApprehensionRequest(
    DateTime OccurredAt,
    int BarangayId,
    int? LocationId,
    int? ApprehendingUnitId,
    string? Notes);

public record UpdateApprehensionChildRequest(
    int? DispositionId);

public record AttachChildRequest(
    int ChildId,
    int? DispositionId);

public record CreateAndAttachChildRequest(
    string FirstName,
    string LastName,
    string Sex,
    DateOnly? BirthDate,
    int? AgeBracketId,
    int? ResidenceLguId,
    int? BarangayId,
    int? DispositionId);
