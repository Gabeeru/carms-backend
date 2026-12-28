using CARMS.Api.Dtos;
using CARMS.Api.Models;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace CARMS.Api.Controllers;

[ApiController]
[Route("auth")]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    /// <summary>Sign in with email + password. Returns the user + sets the auth cookie. Rate-limited per IP.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return Unauthorized(new { error = "Invalid email or password." });

        var result = await signInManager.PasswordSignInAsync(
            user, request.Password, isPersistent: true, lockoutOnFailure: true);

        if (result.IsLockedOut)
            return StatusCode(StatusCodes.Status423Locked, new { error = "Account locked. Try again later." });

        if (!result.Succeeded)
            return Unauthorized(new { error = "Invalid email or password." });

        var roles = await userManager.GetRolesAsync(user);
        Response.Headers.CacheControl = "no-store";
        return Ok(new MeResponse
        {
            Email = user.Email ?? "",
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        });
    }

    /// <summary>Current signed-in user with roles. 401 when not signed in.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        var roles = await userManager.GetRolesAsync(user);
        Response.Headers.CacheControl = "no-store";
        return Ok(new MeResponse
        {
            Email = user.Email ?? "",
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        });
    }

    /// <summary>Sign out. Clears the auth cookie.</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    /// <summary>Change the signed-in user's own password (requires the current one).</summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

        // Refresh the cookie so the new security stamp takes effect immediately.
        await signInManager.RefreshSignInAsync(user);
        return NoContent();
    }
}
