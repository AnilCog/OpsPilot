using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using OpsPilot.Api.Data;

namespace OpsPilot.Api.Auth;

public sealed class UserProvisioner(UserManager<IdentityUser> users, RoleManager<IdentityRole> roles, OpsPilotDbContext db)
{
    public async Task<IdentityResult> CreateAsync(string email, string password, string role)
    {
        if (email.Length > 256 || !new EmailAddressAttribute().IsValid(email.Trim()) || password.Length > 128)
            return IdentityResult.Failed(new IdentityError { Description = "Provide a valid email (maximum 256 characters) and password (maximum 128 characters)." });
        if (!AppRoles.All.Contains(role)) return IdentityResult.Failed(new IdentityError { Description = "Choose a supported role." });
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await roles.RoleExistsAsync(role))
            return IdentityResult.Failed(new IdentityError { Description = "Roles are not initialized. Run administrator provisioning first." });
        var user = new IdentityUser { UserName = email.Trim(), Email = email.Trim() };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) return result;
        result = await users.AddToRoleAsync(user, role);
        if (result.Succeeded) await transaction.CommitAsync();
        return result;
    }

    public async Task BootstrapAsync(IConfiguration configuration)
    {
        // This is an explicit local administrator operation, never a startup default or public endpoint.
        var email = configuration["Bootstrap:Email"]?.Trim();
        var password = configuration["Bootstrap:Password"];
        if (string.IsNullOrEmpty(email) || !new EmailAddressAttribute().IsValid(email) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Set Bootstrap:Email and Bootstrap:Password securely before provisioning.");
        if ((await users.GetUsersInRoleAsync(AppRoles.Admin)).Count != 0)
            throw new InvalidOperationException("An administrator already exists. Sign in as an Admin to provision users.");
        foreach (var role in AppRoles.All)
        {
            if (await roles.RoleExistsAsync(role)) continue;
            var result = await roles.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded) throw new InvalidOperationException("Unable to initialize roles.");
        }
        var created = await CreateAsync(email, password, AppRoles.Admin);
        if (!created.Succeeded) throw new InvalidOperationException(string.Join(" ", created.Errors.Select(e => e.Description)));
    }
}

