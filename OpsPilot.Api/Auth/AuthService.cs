using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpsPilot.Api.Data;

namespace OpsPilot.Api.Auth;

public sealed class JwtSettings
{
    public const string CookieName = "opspilot.access";
    public const int LifetimeMinutes = 15;
    public string Issuer { get; init; } = "OpsPilot.Api";
    public string Audience { get; init; } = "OpsPilot.Browser";
    public byte[] Key { get; init; } = [];
    public static JwtSettings Load(IConfiguration configuration)
    {
        byte[] key;
        try { key = Convert.FromBase64String(configuration["Jwt:SigningKey"] ?? ""); }
        catch (FormatException) { throw new InvalidOperationException("Jwt:SigningKey must be a base64-encoded random key of at least 32 bytes."); }
        if (key.Length < 32) throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 random bytes using environment variables or user-secrets.");
        return new JwtSettings { Key = key, Issuer = configuration["Jwt:Issuer"] ?? "OpsPilot.Api", Audience = configuration["Jwt:Audience"] ?? "OpsPilot.Browser" };
    }
    public TokenValidationParameters Validation => new()
    {
        ValidateIssuer = true, ValidIssuer = Issuer,
        ValidateAudience = true, ValidAudience = Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Key),
        ValidateLifetime = true, RequireExpirationTime = true, RequireSignedTokens = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ClockSkew = TimeSpan.Zero,
        NameClaimType = "name", RoleClaimType = "role"
    };
}

public sealed class AuthService(OpsPilotDbContext db, UserManager<IdentityUser> users, JwtSettings settings, IWebHostEnvironment environment)
{
    public CookieOptions Cookie(DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true, Secure = !environment.IsDevelopment(), SameSite = SameSiteMode.Strict,
        Path = "/api", Expires = expires, IsEssential = true
    };

    public async Task<DateTime> SignInAsync(IdentityUser user, HttpResponse response)
    {
        var session = new AuthSession { UserId = user.Id, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(JwtSettings.LifetimeMinutes) };
        db.AuthSessions.Add(session);
        // Clean expired sessions on sign-in; no raw JWT or password is persisted in session records.
        await db.AuthSessions.Where(s => s.ExpiresAtUtc < DateTime.UtcNow).ExecuteDeleteAsync();
        await db.SaveChangesAsync();
        var claims = new List<Claim>
        {
            new("sub", user.Id), new("name", user.Email!), new("jti", session.Id),
            new("stamp", user.SecurityStamp!)
        };
        claims.AddRange((await users.GetRolesAsync(user)).Select(role => new Claim("role", role)));
        var jwt = new JwtSecurityToken(settings.Issuer, settings.Audience, claims,
            notBefore: DateTime.UtcNow, expires: session.ExpiresAtUtc,
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(settings.Key), SecurityAlgorithms.HmacSha256));
        response.Cookies.Append(JwtSettings.CookieName, new JwtSecurityTokenHandler().WriteToken(jwt), Cookie(session.ExpiresAtUtc));
        return session.ExpiresAtUtc;
    }

    public async Task<bool> ValidateSessionAsync(ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue("sub");
        var sessionId = principal.FindFirstValue("jti");
        var user = userId is null ? null : await users.FindByIdAsync(userId);
        if (user is null || user.SecurityStamp != principal.FindFirstValue("stamp") || await users.IsLockedOutAsync(user)) return false;
        if (!await db.AuthSessions.AnyAsync(s => s.Id == sessionId && s.UserId == userId && s.RevokedAtUtc == null && s.ExpiresAtUtc > DateTime.UtcNow)) return false;
        // Use current database roles, so removing a role takes effect on the next request.
        var identity = (ClaimsIdentity)principal.Identity!;
        foreach (var claim in identity.FindAll("role").ToArray()) identity.RemoveClaim(claim);
        identity.AddClaims((await users.GetRolesAsync(user)).Select(role => new Claim("role", role)));
        return true;
    }
}

