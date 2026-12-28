using Microsoft.AspNetCore.Identity;

namespace CARMS.Infrastructure.Identity;

/// <summary>Social welfare office staff account. Roles: Admin, Social Worker, Encoder, Viewer.</summary>
public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}
