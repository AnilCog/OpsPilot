using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;

namespace OpsPilot.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string database = "OpsPilot_AuthTests_" + Guid.NewGuid().ToString("N");
    public TimeProvider Clock { get; set; } = TimeProvider.System;
    public DbCommandInterceptor? Observer { get; set; }
    public string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    public string Password { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1!";
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services => {
            services.AddSingleton(Clock);
            if (Observer is not null) services.AddDbContext<OpsPilotDbContext>(options => options.AddInterceptors(Observer));
        });
        builder.UseEnvironment("Development");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("ConnectionStrings:OpsPilot", $"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=true;TrustServerCertificate=true");
        builder.UseSetting("Logging:LogLevel:Default", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Error));
    }
    public async Task InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();
        await db.Database.MigrateAsync();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All) Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);
        var provisioner = scope.ServiceProvider.GetRequiredService<UserProvisioner>();
        foreach (var role in AppRoles.All)
            Assert.True((await provisioner.CreateAsync(Email(role), Password, role)).Succeeded);
    }
    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();
            if (db.Database.GetDbConnection().Database != database || !database.StartsWith("OpsPilot_AuthTests_"))
                throw new InvalidOperationException("Refusing to delete an unexpected test database.");
            await db.Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }
    public static string Email(string role) => role.Replace(" ", "").ToLowerInvariant() + "@example.test";
    public HttpClient Browser(bool cookies = true) => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost"), AllowAutoRedirect = false, HandleCookies = cookies });
    public static async Task<HttpResponseMessage> Post(HttpClient client, string path, object? body = null, HttpMethod? method = null)
    {
        var csrf = await client.GetFromJsonAsync<Csrf>("/api/auth/csrf");
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, path);
        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
    public async Task<HttpResponseMessage> Login(HttpClient client, string role) => await Post(client, "/api/auth/login", new { email = Email(role), password = Password });
    private sealed record Csrf(string Token);
}


