namespace CARMS.Api.Dtos;

/// <summary>Read model for the simple lookup lists (Barangay, Disposition, ServiceType, ApprehendingUnit).</summary>
public record LookupItemDto(int Id, string Label, bool IsActive);

/// <summary>Read model for age brackets (locked list).</summary>
public record AgeBracketDto(int Id, string Label, int SortOrder, bool IsActive);

/// <summary>Write model for name/label-based lookup lists (Barangay, Disposition, ServiceType, ApprehendingUnit).</summary>
public record LookupWrite(string Label, bool IsActive = true);

/// <summary>Write model for ResidenceLgu (adds IsLocal).</summary>
public record ResidenceLguWrite(string Label, bool IsLocal, bool IsActive = true);

/// <summary>Write model for Location (tagged to a barangay).</summary>
public record LocationWrite(string Label, int BarangayId, bool IsActive = true);

public record LocationListItem(int Id, string Name, int BarangayId, string BarangayName, bool IsActive);

public record ResidenceLguListItem(int Id, string Name, bool IsLocal, bool IsActive);
