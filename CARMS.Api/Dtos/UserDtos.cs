namespace CARMS.Api.Dtos;

// ---- reads ----

public record UserListItem(
    string Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsActive);

// ---- writes ----

public record CreateUserRequest(string Email, string Password, string DisplayName, string Role);

public record UpdateUserRequest(string DisplayName, string Role);

public record ResetPasswordRequest(string Password);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
