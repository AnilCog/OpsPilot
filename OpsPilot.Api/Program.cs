using OpsPilot.Api.Services;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers(options => options.Filters.Add<CsrfFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DataConflictHandler>();
builder.Services.AddScoped<ProjectAccess>();
builder.Services.AddScoped<ReleaseReadiness>();
builder.Services.AddSingleton(TimeProvider.System);
var connectionString = builder.Configuration.GetConnectionString("OpsPilot")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:OpsPilot in appsettings.json.");
builder.Services.AddDbContext<OpsPilotDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddIdentityCore<IdentityUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<OpsPilotDbContext>().AddSignInManager();
builder.Services.AddScoped<UserProvisioner>();
builder.Services.AddAuthentication();
// Provisioning is an explicit CLI operation; it does not need a JWT key or start an HTTP listener.
var provisioning = builder.Configuration.GetValue<bool>("ProvisionAdmin");
if (!provisioning)
{
    builder.Services.AddScoped<AuthService>();
    var jwt = JwtSettings.Load(builder.Configuration);
    builder.Services.AddSingleton(jwt);
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwt.Validation;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(JwtSettings.CookieName, out var token)) context.Token = token;
                else context.NoResult(); // Browser-only cookie transport; do not accept a second token channel.
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                if (!await context.HttpContext.RequestServices.GetRequiredService<AuthService>().ValidateSessionAsync(context.Principal!))
                    context.Fail("Session is invalid or expired.");
            }
        };
    });
}
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy(AppRoles.Read, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.All));
    options.AddPolicy(AppRoles.Write, policy => policy.RequireAuthenticatedUser().RequireRole(AppRoles.Admin, AppRoles.Manager));
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "opspilot.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? (builder.Environment.IsDevelopment() ? ["http://localhost:5173"] : Array.Empty<string>());
builder.Services.AddCors(options => options.AddPolicy("ReactClient", policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
var app = builder.Build();
if (provisioning)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<UserProvisioner>().BootstrapAsync(builder.Configuration);
    app.Logger.LogInformation("Administrator provisioned. Clear Bootstrap credentials from your environment.");
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseCors("ReactClient");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
// Authenticated project responses must not remain in shared/browser caches after logout.
app.Use(async (context, next) => { context.Response.Headers.CacheControl = "no-store"; await next(); });
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "running" })).AllowAnonymous();
app.Run();

public partial class Program { }





