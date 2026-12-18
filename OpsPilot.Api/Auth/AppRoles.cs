using Microsoft.AspNetCore.Identity;

namespace OpsPilot.Api.Auth;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Project Manager";
    public const string Developer = "Developer";
    public const string Tester = "Tester";
    public static readonly string[] All = [Admin, Manager, Developer, Tester];
    public const string Read = "WorkspaceRead";
    public const string Write = "ProjectWrite";
}

public sealed class AuthSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserId { get; set; } = string.Empty;
    public IdentityUser User { get; set; } = null!;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
