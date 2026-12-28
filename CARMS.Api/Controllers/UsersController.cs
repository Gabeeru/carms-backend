using CARMS.Api.Dtos;
using CARMS.Core.SeedData;
using CARMS.Infrastructure.Data;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Api.Controllers;

/// <summary>Admin-only staff account management. Self-service password change lives in /auth.</summary>
[ApiController]
[Route("users")]
public class UsersController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) : ControllerBase
{
    private static readonly IReadOnlyList<string> AllowedRoles = DefaultMasterData.Roles;

    private string CurrentUserId =>
        User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<UserListItem>>> GetAll()
    {
        var users = await userManager.Users.AsNoTracking().OrderBy(u => u.DisplayName).ToListAsync();
        var list = new List<UserListItem>();
        foreach (var u in users)
        {
            var roles = await userManager.GetRolesAsync(u);
            var isActive = u.LockoutEnd is null || u.LockoutEnd <= DateTimeOffset.UtcNow;
            list.Add(new UserListItem(u.Id, u.Email ?? "", u.DisplayName, roles.ToList(), isActive));
        }
        return list;
    }

    [HttpGet("roles")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetRoles() => Ok(AllowedRoles);

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateUserRequest request)
    {
        var email = request.Email.Trim();
        if (!AllowedRoles.Contains(request.Role))
            return BadRequest(new { error = $"Role must be one of: {string.Join(", ", AllowedRoles)}." });
        if (await userManager.FindByEmailAsync(email) is not null)
            return Conflict(new { error = "A user with this email already exists." });

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, request.Role);
        return StatusCode(StatusCodes.Status201Created, new { id = user.Id });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(string id, UpdateUserRequest request)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (!AllowedRoles.Contains(request.Role))
            return BadRequest(new { error = $"Role must be one of: {string.Join(", ", AllowedRoles)}." });

        // Guard: an admin cannot strip their own Admin role (lockout protection).
        if (id == CurrentUserId && request.Role != "Admin")
            return BadRequest(new { error = "You cannot remove your own Admin role." });

        user.DisplayName = request.DisplayName.Trim();
        await userManager.UpdateAsync(user);

        var currentRoles = await userManager.GetRolesAsync(user);
        if (!currentRoles.Contains(request.Role))
        {
            await userManager.RemoveFromRolesAsync(user, currentRoles);
            await userManager.AddToRoleAsync(user, request.Role);
        }

        return NoContent();
    }

    /// <summary>Sets a new password for a staff member (admin override).</summary>
    [HttpPost("{id}/reset-password")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest request)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

        return NoContent();
    }

    /// <summary>Deactivates an account (lockout) — records are never deleted.</summary>
    [HttpPost("{id}/deactivate")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deactivate(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (id == CurrentUserId)
            return BadRequest(new { error = "You cannot deactivate your own account." });

        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        await userManager.UpdateAsync(user);
        return NoContent();
    }

    [HttpPost("{id}/reactivate")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reactivate(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.LockoutEnd = null;
        await userManager.UpdateAsync(user);
        return NoContent();
    }
}
