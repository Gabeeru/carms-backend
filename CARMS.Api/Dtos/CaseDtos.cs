using CARMS.Core.Enums;

namespace CARMS.Api.Dtos;

public record CaseListItem(
    int Id,
    int ChildId,
    string ChildName,
    CarCaseStatus Status,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    string? RiskCategory,
    int NotesCount,
    int ServicesCount);

public record CaseNoteItem(int Id, string AuthorName, string Note, DateTime CreatedAt);

public record CaseServiceItem(int Id, string ServiceType, DateOnly RenderedOn, string? Notes);

public record CaseDetail(
    int Id,
    int ChildId,
    string ChildName,
    CarCaseStatus Status,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    string? RiskCategory,
    IReadOnlyList<CaseNoteItem> Notes,
    IReadOnlyList<CaseServiceItem> Services);

public record CreateCaseRequest(int ChildId, string? RiskCategory);

public record UpdateCaseRequest(CarCaseStatus? Status, string? RiskCategory);

public record AddNoteRequest(string Note);

public record AddServiceRequest(int ServiceTypeId, DateOnly RenderedOn, string? Notes);
