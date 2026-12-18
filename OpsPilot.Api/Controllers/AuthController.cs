using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;

namespace OpsPilot.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn,
    AuthService auth, OpsPilotDbContext db, IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf() => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
            return Unauthorized(new { message = "Email or password is incorrect, or sign-in is temporarily unavailable." });
        // Replace any previous session in this browser on successful login.
        var oldSession = User.FindFirstValue("jti");
        if (oldSession is not null)
            await db.AuthSessions.Where(s => s.Id == oldSession).ExecuteUpdateAsync(update => update.SetProperty(s => s.RevokedAtUtc, DateTime.UtcNow));
        var expiresAtUtc = await auth.SignInAsync(user, Response);
        return Ok(new { user = new { id = user.Id, email = user.Email, roles = await users.GetRolesAsync(user) }, expiresAtUtc });
    }

    [HttpGet("me")]
    [Authorize(Policy = AppRoles.Read)]
    public async Task<IActionResult> Me()
    {
        var session = await db.AuthSessions.AsNoTracking().SingleAsync(s => s.Id == User.FindFirstValue("jti"));
        return Ok(new { user = new { id = User.FindFirstValue("sub"), email = User.Identity!.Name,
            roles = User.FindAll("role").Select(c => c.Value) }, expiresAtUtc = DateTime.SpecifyKind(session.ExpiresAtUtc, DateTimeKind.Utc) });
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        var sessionId = User.FindFirstValue("jti");
        if (sessionId is not null)
            await db.AuthSessions.Where(s => s.Id == sessionId).ExecuteUpdateAsync(update => update.SetProperty(s => s.RevokedAtUtc, DateTime.UtcNow));
        Response.Cookies.Delete(JwtSettings.CookieName, auth.Cookie());
        return NoContent();
    }
}

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
    [Required, MaxLength(128)] public string Password { get; set; } = string.Empty;
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = AppRoles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsersController(UserProvisioner provisioner, OpsPilotDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await db.Users.AsNoTracking().OrderBy(u => u.Email)
        .Select(u => new { u.Id, u.Email, roles = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name).ToList() }).ToListAsync(ct));
    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest request)
    {
        var result = await provisioner.CreateAsync(request.Email, request.Password, request.Role);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("user", error.Description);
            return ValidationProblem(ModelState);
        }
        return StatusCode(StatusCodes.Status201Created, new { email = request.Email.Trim(), role = request.Role });
    }
}

public sealed class CreateUserRequest
{
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
    [Required, MinLength(12), MaxLength(128)] public string Password { get; set; } = string.Empty;
    [Required] public string Role { get; set; } = string.Empty;
}


