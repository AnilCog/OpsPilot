using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpsPilot.Api.Auth;
using static OpsPilot.Api.Tests.ApiFactory;

namespace OpsPilot.Api.Tests;

public sealed class AuthenticationFailureTests
{
    // Injection exercises the failure contract; it does not reproduce or explain the historic SQL stall.
    private sealed class RevocationFailure : DbCommandInterceptor
    {
        public bool Fail { get; set; }
        public int Attempts { get; private set; }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("[AuthSessions]", StringComparison.Ordinal))
            {
                Attempts++;
                if (Fail) throw new TimeoutException("Injected revocation command failure for regression verification.");
            }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Revocation_failure_does_not_delete_cookie_claim_success_or_retry_and_explicit_retry_revokes_replay()
    {
        var fault = new RevocationFailure();
        var factory = new ApiFactory { Observer = fault };
        try
        {
            await factory.InitializeAsync();
            using var client = factory.Browser();
            var login = await factory.Login(client, AppRoles.Admin);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

            fault.Fail = true;
            var failure = await Post(client, "/api/auth/logout");
            Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
            Assert.False(failure.Headers.TryGetValues("Set-Cookie", out _));
            Assert.DoesNotContain("Injected revocation", await failure.Content.ReadAsStringAsync());
            Assert.Equal(1, fault.Attempts); // No hidden retry or false claim of completed logout.

            using var replay = factory.Browser(cookies: false);
            replay.DefaultRequestHeaders.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.OK, (await replay.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

            fault.Fail = false;
            Assert.Equal(HttpStatusCode.NoContent, (await Post(client, "/api/auth/logout")).StatusCode);
            Assert.Equal(2, fault.Attempts); // A second request is an explicit retry by the caller.
            Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        }
        finally { await ((IAsyncLifetime)factory).DisposeAsync(); }
    }
}
