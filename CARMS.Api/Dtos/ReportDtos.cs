namespace CARMS.Api.Dtos;

/// <summary>male/female pair for one barangay × month × age bracket cell.</summary>
public record ReportCell(int Male, int Female);

/// <summary>One barangay row of the CAR matrix: cells[monthIndex][bracketIndex].</summary>
public record CarMatrixRow(string Barangay, ReportCell[][] Months, ReportCell[] Total);

public record CarMatrixReport(
    int Year,
    int Quarter,
    string QuarterLabel,
    IReadOnlyList<string> Months,
    IReadOnlyList<string> Brackets,
    IReadOnlyList<CarMatrixRow> Rows,
    CarMatrixRow Total,
    int AgeNotRecordedCount,
    IReadOnlyDictionary<string, int> NonResidents);

public record LocationCountRow(string Barangay, string Location, int Count);

public record CurfewReport(
    int Year,
    int Quarter,
    string QuarterLabel,
    string AsOf,
    IReadOnlyList<LocationCountRow> Locations,
    int TotalCaught,
    IReadOnlyDictionary<string, int> NonResidents);

// ---- dashboard year overview ----

public record MonthCount(string Month, int Caught);
public record NameCount(string Name, int Count);
public record NameSex(string Name, int Male, int Female);

public record YearOverview(
    int Year,
    int TotalChildren,
    int TotalCaught,
    int OpenCases,
    IReadOnlyList<MonthCount> PerMonth,
    IReadOnlyList<NameCount> PerBarangay,
    IReadOnlyList<NameSex> PerBracket,
    IReadOnlyList<NameCount> TopLocations,
    IReadOnlyDictionary<string, int> NonResidents,
    int AgeNotRecordedCount);

public record AuditLogItem(
    long Id,
    string? UserId,
    string UserName,
    string Action,
    string Entity,
    string EntityId,
    DateTime At,
    string? Details);

public record PagedAuditLogs(
    IReadOnlyList<AuditLogItem> Items,
    int Total,
    int Page,
    int PageSize);

/// <summary>One child-apprehension instance for the flat "Records" sheet in Excel exports.</summary>
public record CarRecordRow(
    DateTime Date,
    string Month,
    string Barangay,
    string? Location,
    string? Unit,
    string ChildName,
    string Sex,
    int? Age,
    string BracketLabel,
    string? Disposition,
    string? ResidenceLgu,
    bool IsNonResident);
