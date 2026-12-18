using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using static OpsPilot.Api.Tests.ApiFactory;

namespace OpsPilot.Api.Tests;

public sealed class AuthenticationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly object Project = new { name = "Authenticated test", ownerName = "Test owner", description = "Regression", status = "Active" };

    [Fact]
    public async Task Anonymous_cannot_read_or_write_protected_resources()
    {
        using var client = factory.Browser();
        foreach (var path in new[] { "/api/projects", "/api/projects/1", "/api/tasks", "/api/auth/me" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/projects", Project)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/users", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Theory]
    [InlineData(AppRoles.Admin, true)]
    [InlineData(AppRoles.Manager, true)]
    [InlineData(AppRoles.Developer, false)]
    [InlineData(AppRoles.Tester, false)]
    public async Task Roles_enforce_reads_and_project_CRUD(string role, bool canWrite)
    {
        using var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await factory.Login(client, role)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/tasks")).StatusCode);
        var created = await Post(client, "/api/projects", Project);
        if (!canWrite)
        {
            Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, "/api/projects/1", Project, HttpMethod.Put)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, "/api/projects/1", method: HttpMethod.Delete)).StatusCode);
            return;
        }
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.EndsWith($"/api/Projects/{id}", created.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/projects/{id}")).StatusCode);
        var update = new { name = "Changed", ownerName = "Owner", status = "Archived" };
        Assert.Equal(HttpStatusCode.OK, (await Post(client, $"/api/projects/{id}", update, HttpMethod.Put)).StatusCode);
        // A new scope reads the actual SQL record, outside the controller's DbContext.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var saved = await scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>().Projects.AsNoTracking().SingleAsync(p => p.Id == id);
            Assert.Equal("Archived", saved.Status);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/projects", new { name = " ", ownerName = "Owner" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Post(client, $"/api/projects/{id}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/projects/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("unknown@example.test")]
    [InlineData("developer@example.test")]
    public async Task Invalid_credentials_return_generic_401_without_cookie(string email)
    {
        using var client = factory.Browser();
        var response = await Post(client, "/api/auth/login", new { email, password = "incorrect" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Email or password is incorrect", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out _));
    }

    [Fact]
    public async Task Login_cookie_is_HttpOnly_strict_and_logout_revokes_replay()
    {
        using var client = factory.Browser();
        var login = await factory.Login(client, AppRoles.Admin);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api", cookie);
        var body = await login.Content.ReadAsStringAsync();
        Assert.DoesNotContain("eyJ", body); // No JWT returned to JavaScript.
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var restored = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.EndsWith("Z", restored.GetProperty("expiresAtUtc").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await Post(client, "/api/auth/logout")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/projects")).StatusCode);
        using var replay = factory.Browser(cookies: false);
        replay.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/projects")).StatusCode);
    }

    [Fact]
    public async Task CSRF_is_required_for_login_logout_and_project_writes()
    {
        using var client = factory.Browser();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login", new { email = Email(AppRoles.Admin), password = factory.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.Login(client, AppRoles.Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/projects", Project)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var restored = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.EndsWith("Z", restored.GetProperty("expiresAtUtc").GetString());
    }

    [Theory]
    [InlineData(AppRoles.Admin, true)]
    [InlineData(AppRoles.Manager, false)]
    [InlineData(AppRoles.Developer, false)]
    [InlineData(AppRoles.Tester, false)]
    public async Task Only_admin_can_provision_users_and_passwords_are_hashed(string role, bool allowed)
    {
        using var client = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await factory.Login(client, role)).StatusCode);
        var email = Guid.NewGuid() + "@example.test";
        var response = await Post(client, "/api/users", new { email, password = factory.Password, role = AppRoles.Tester });
        Assert.Equal(allowed ? HttpStatusCode.Created : HttpStatusCode.Forbidden, response.StatusCode);
        if (!allowed) return;
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.NotEqual(factory.Password, user.PasswordHash);
        Assert.True(await users.CheckPasswordAsync(user, factory.Password));
        Assert.True(await users.IsInRoleAsync(user, AppRoles.Tester));
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/users", new { email = Guid.NewGuid() + "@example.test", password = "weak", role = AppRoles.Tester })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/users", new { email = Guid.NewGuid() + "@example.test", password = factory.Password, role = "Superuser" })).StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("malformed")]
    public async Task Invalid_JWT_is_rejected(string failure)
    {
        using var loginClient = factory.Browser();
        var login = await factory.Login(loginClient, AppRoles.Admin);
        var raw = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0].Split('=', 2)[1];
        var original = new JwtSecurityTokenHandler().ReadJwtToken(raw);
        var key = failure == "signature" ? RandomNumberGenerator.GetBytes(64) : Convert.FromBase64String(factory.SigningKey);
        var jwt = new JwtSecurityToken(failure == "issuer" ? "Other" : "OpsPilot.Api", failure == "audience" ? "Other" : "OpsPilot.Browser",
            original.Claims.Where(c => c.Type is not "exp" and not "nbf" and not "iss" and not "aud"),
            notBefore: DateTime.UtcNow.AddMinutes(-5), expires: failure == "expired" ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256));
        using var client = factory.Browser(cookies: false);
        client.DefaultRequestHeaders.Add("Cookie", $"opspilot.access={(failure == "malformed" ? "not-a-jwt" : new JwtSecurityTokenHandler().WriteToken(jwt))}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/projects")).StatusCode);
    }

    [Fact]
    public async Task Removed_role_takes_effect_on_next_request()
    {
        using var client = factory.Browser();
        // Separate user avoids affecting the shared role test accounts.
        var email = Guid.NewGuid() + "@example.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<UserProvisioner>();
        Assert.True((await provisioner.CreateAsync(email, factory.Password, AppRoles.Manager)).Succeeded);
        Assert.Equal(HttpStatusCode.OK, (await Post(client, "/api/auth/login", new { email, password = factory.Password })).StatusCode);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = (await users.FindByEmailAsync(email))!;
        Assert.True((await users.RemoveFromRoleAsync(user, AppRoles.Manager)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, AppRoles.Tester)).Succeeded);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, "/api/projects", Project)).StatusCode);
    }
    [Fact]
    public async Task Repeated_bad_passwords_lock_the_account()
    {
        var email = Guid.NewGuid() + "@example.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<UserProvisioner>();
        Assert.True((await provisioner.CreateAsync(email, factory.Password, AppRoles.Developer)).Succeeded);
        using var client = factory.Browser();
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "/api/auth/login", new { email, password = "incorrect" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(client, "/api/auth/login", new { email, password = factory.Password })).StatusCode);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>().ChangeTracker.Clear();
        Assert.True(await users.IsLockedOutAsync((await users.FindByEmailAsync(email))!));
    }

    [Fact]
    public async Task Production_uses_secure_HttpOnly_cookies()
    {
        using var production = factory.WithWebHostBuilder(builder => builder.UseSetting("environment", "Production"));
        using var client = production.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var csrf = await client.GetAsync("/api/auth/csrf");
        Assert.Contains("secure", csrf.Headers.GetValues("Set-Cookie").Single(), StringComparison.OrdinalIgnoreCase);
        var login = await factory.Login(client, AppRoles.Admin);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = login.Headers.GetValues("Set-Cookie").Single();
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
    }
}


