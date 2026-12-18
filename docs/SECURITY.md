# Authentication security decisions

## Scope and trust boundary

ASP.NET Core Identity manages first-party accounts and password hashes in SQL Server. `AddIdentityCore` with EF stores is compatible with the existing .NET 10 stack. Identity's built-in API tokens are proprietary tokens rather than JWTs, so this increment uses Identity for accounts and a small app-specific JWT issuer for the explicit JWT requirement. This is a single-app login/session design, not an OAuth/OIDC authorization server or a third-party token service. If external clients/federation are added, use a proper OIDC provider rather than expanding this password endpoint into a general identity provider.

Backend roles and project membership now combine through ProjectAccess and scoped queries. Admin has explicit administrative access. A non-Admin must be a member to read project/task data; managing PM needs CanManage plus the global PM role. Developers edit assigned content/development transitions, and Testers update testing notes/testing transitions as documented in MEMBERSHIP_POLICY.md. Guessed resource IDs return 404; unscoped lists remain filtered. Only Admin changes membership and accesses the minimal account directory. OwnerName never grants access.

Task writes validate same-project eligible assignees, immutable project association and server-controlled creator/timestamps. Serializable mutation transactions coordinate membership/assignment checks with concurrent removal; SQL rowversion and conditional updates reject stale task writes. An explicit integration test also sends two updates simultaneously and verifies one succeeds and one conflicts. Archived tasks/projects are read-only. Removing members with unarchived assignments is blocked. Archived historical assignment information remains attached to the task.

## JWT transport and lifecycle

`Auth/JwtSettings` accepts only a configured base64 signing key of at least 32 bytes. Use cryptographically random keys; the setup/tests generate 64 bytes. HS256 JWTs require valid issuer, audience, signature, allowed algorithm and expiry with zero clock skew. Access is limited to 15 minutes. There is no refresh flow, persistent-login option, localStorage token or token response body.

Cookie: `opspilot.access`, HttpOnly, SameSite Strict, path `/api`, host-only, expiry aligned with JWT. Secure is required outside Development. Localhost HTTP is an explicit development exception; production cookies are tested with HTTPS. No secondary Authorization-header transport is accepted.

Each JWT includes a random session identifier. SQL `AuthSessions` stores only identifiers/expiry/revocation, not the raw JWT. Every authenticated request checks the session, current user/security stamp, lockout and current role assignments. Logout marks the session revoked and deletes the browser cookie; replay of the old cookie is denied. Password/security-stamp changes and role removal take effect on subsequent requests. Expired sessions are cleaned on successful sign-in. SQL availability is required for authenticated requests; this trades stateless performance for immediate revocation.

The UI restores `/auth/me`, tracks expiry and clears its user state on protected API 401 responses. It never claims a successful logout if revocation fails. A 403 keeps the session and reports insufficient permission. Multiple tabs observe revocation on the next API request; there is no cross-tab broadcast feature.

## CSRF, browser configuration and caching

All unsafe controller actions, including login/logout, validate ASP.NET antiforgery tokens via `CsrfFilter`. `/api/auth/csrf` issues an HttpOnly SameSite cookie and returns a request token for the JavaScript client to keep in memory and send in `X-CSRF-TOKEN`. The client resets its cached token after identity changes. Invalid CSRF requests receive 400 and must be retried intentionally, not automatically replayed.

Vite proxies same-origin `/api` requests in development. Production should use a same-origin reverse proxy; any cross-origin setup must remain same-site and explicitly allow the frontend origin with credentials. No wildcard origin/credentials configuration is used. Cookies and request caching cannot substitute for authorization; API responses set no-store. HTTPS/HSTS apply outside Development.

HttpOnly reduces token theft through JavaScript, but does not make XSS harmless: injected code could still issue authenticated requests. Continue escaping untrusted content and avoid unsafe HTML. CORS alone is not CSRF protection.

## Provisioning and credentials

There is no public registration. First administrator provisioning is an explicit command which requires supplied credentials, refuses if an Admin exists and exits without starting a listener. Run it serially as a trusted database administrator. Subsequent users are created through Admin-only `POST /api/users`; user creation and role assignment share a database transaction. Unsupported roles and invalid/weak credentials are rejected. Passwords are never returned, logged deliberately or stored as plaintext.

Identity requires 12-character passwords with its uppercase/lowercase/digit/symbol rules. Five failed attempts trigger a 15-minute lockout. Login is limited to 30 requests per minute per remote IP per API instance; there is no trusted-forwarded-header configuration by default. Distributed deployments need a coordinated edge limit and trusted proxy configuration. Invalid credentials use a generic error including lockout; this is not a guarantee of identical response timing for unknown and known accounts.

## Explicit remaining limitations

No MFA, email confirmation, password-reset/change UI, forced initial password change, user disabling/role editing UI, refresh tokens, external federation or full production deployment has been added. Administrators must deliver initial credentials through an approved secure channel; do not use this sample as a complete enterprise identity service. Project membership enforcement is implemented in increment 3; finer-grained field policies beyond the documented task rules remain future work. Secret rotation invalidates current JWTs; a coordinated key-ring strategy is needed for smooth multi-instance rotation. Production secrets and Data Protection keys require deployment-owned secure storage.

## Reference guidance consulted

- [Microsoft JWT bearer validation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0)
- [Microsoft antiforgery protection](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)
- [Identity configuration](https://github.com/dotnet/AspNetCore.Docs/blob/main/aspnetcore/security/authentication/identity-configuration.md)

These references informed the design; test evidence for this implementation is recorded in TESTING.md and PROGRESS.md.



## Increment 4 security boundaries

Issue/risk queries apply current project visibility before materialization. Writes run scoped authorization, per-field/transition checks, same-project task/member checks and rowversion inside serializable transactions. Admin bypasses membership for administration; assignment still requires eligible membership. Identity/score/timestamps cannot be set through request DTOs. Member removal is blocked for non-Closed issue/risk ownership. Generic 404 covers hidden resources. SQL deadlock/optimistic race errors return 409 without leaking record contents. React consumes permission hints but the API enforces every write. The existing HttpOnly cookie/CSRF/session controls remain; no new token storage or secrets were introduced. Automated SQL/live tests verify the new boundaries; no full browser walkthrough or production deployment occurred.

## Increment 5 governance boundary

GOVERNANCE_POLICY.md defines current membership/manager/action-owner boundaries. Every governance read is project scoped. Managing PM requires current global role plus management membership; review owner/participants grant no extra rights. Server supplies maker/actor/decision date, and snapshots serialize explicit fields rather than Identity entities. Child task/issue/risk IDs must be in the authorized parent project; new links must be active. Serializable writes/parent and action rowversions coordinate lifecycle/reference/member checks; stale and SQL races return 409. Every successful mutation and corresponding actor/before/after history commit atomically; failures leave no history. Decisions/history have no mutation API. Existing administrative project deletion cascades history: this is application history, not an externally immutable compliance audit. No new authentication/token storage mechanism or secrets were added. Full browser/production deployment checks remain unperformed.

## Increment 6 release security

RELEASE_POLICY.md documents scope/roles/separation. Release queries are membership scoped (Admin explicit access). Only Admin/managing PM administers releases; ownership/view/Admin alone never grants approval. Named distinct Tester/managing-PM approvers cannot be creator/owner/requestor; releaser cannot be an approver. SQL/current membership, exact role, PM CanManage and lockout eligibility are checked at request/affirmative vote/release. Rejection remains possible for an eligible named actor when readiness deteriorates. Decisions are immutable after casting; withdrawn pending requests retain round history.

Serializable readiness queries check recorded tasks/testing evidence and all relevant project blockers at the point of release; included-work fingerprints prevent reusing approvals over changed evidence. No CI or deployment capability is implied. All commands require release rowversion and decisions also require approval rowversion. History/actor/evidence snapshots commit with state; failed commands add no history. Evidence URLs are HTTPS references without credentials and are never fetched by the backend. Existing project deletion cascades release history; no regulatory immutability claim. Existing HttpOnly cookies, CSRF/session handling and no-store responses remain; no new runtime dependency, token storage or secret values.

## Increment 7 dashboard boundary

DashboardController applies ProjectAccess to project totals before deriving operational IDs. Every work/approval/readiness/highlight/history query uses those IDs; hidden/missing projectId returns404 and hidden-only searches are empty. Admin access is explicit, other roles require current membership. Recent activity projects only action/actor/time/parent metadata, not comments or JSON snapshots. All three non-Admin roles are tested against private totals/details/highlights/history. Pending requests never grant authority to approve; release mutation rules remain enforced in release endpoints.

GET is read-only, authenticated and no-store. Serializable scoped reads keep related calculations consistent; invalid scope/errors clear UI data rather than retaining stale metrics. Existing HttpOnly cookie/session/CSRF behavior remains; no token storage or new credentials/dependencies were added. Shared readiness is regression-tested against release detail and existing release-gate tests. No browser/production deployment claim is made.

## Increment 8 learning security

The protected /learning route accepts workspace roles and performs no business writes. Existing API authentication, HttpOnly JWT cookies, CSRF, logout revocation and role/project membership policies remain authoritative. Lazy boundaries authorize before mounting features. Generic chunk/render errors show no raw payload. Public environment display is an allowlist (mode/API base); VITE values are downloadable build configuration, never server secrets.

Storage examples accept only comfortable/compact, using opspilot.learning.density in local/session storage and opspilot-learning-density cookie (one hour, /learning, SameSite=Strict, Secure on HTTPS). These are JavaScript-readable preferences, not auth storage. Cookie Path is not an isolation boundary. Clear removes only dedicated keys, preserving unrelated entries. Blocked storage errors are handled. Redux contains only topic selection/practice booleans, in memory per mounted learning route; no credentials/server data/persistence. Debug simulations do not contact API/change sessions. XSS can read JS storage and act through HttpOnly cookies, so token storage is not used as a teaching shortcut.

## Increment 9 verification / unresolved authentication reliability

Real browser login/logout/provisioning, Tester Admin-route denial, Developer assignment restrictions, membership-scoped dashboard/hidden-ID exclusion and expired SQL-session401 redirect were exercised. Direct live scripts cover four-role API/membership/CSRF/approval restrictions; auth cookie HttpOnly/path/api and no-store were checked without exposing token values. Learning storage used only compact preference through controls and cleared it; source/tests verify no credentials in Web Storage/Redux. This is scoped verification, not a penetration test.

An independent all-module/restart smoke run encountered logout500: SQL AuthSessions revocation UPDATE exceeded30s command timeout (36.6s execution, SQL error-2). The UI correctly refuses to claim logout success when revocation fails, but the underlying availability/revocation reliability finding remains OPEN. Earlier isolated login500 also lacks established cause. Ten controlled logout/replay cycles passed without resolving root cause; see RELEASE_READINESS.md/PROGRESS.md. No timeout inflation, automatic retries or bypass of revocation/CSRF was introduced. Production readiness remains on hold pending investigation and deployment-specific HTTPS/proxy/secrets/identity/monitoring review.

## Release hold remediation evidence

AuthenticationFailureTests injects a revocation-command failure and proves logout cannot report204/delete its cookie or silently retry before durable revocation succeeds. Original and replayed cookie remain valid after failure (the UI must not claim logout); an explicit subsequent successful logout invalidates both. This tests the security failure contract, not the cause of the historical SqlException-2. No production authentication/cookie/CSRF/member policy changes or timeout increases were made.

Read-only metadata diagnostics and repeated isolated smoke runs did not reproduce the historical timeout; cause remains unknown, so release stays HOLD. Capture filters only disposable test databases and exports no raw SQL/bind values/user identifiers/JWT tokens. Database names/SQL numeric SPIDs and process aggregate metrics are diagnostic metadata, not JWT session IDs. Existing report/progress and AUTH_TIMEOUT_INVESTIGATION.md describe actual evidence and remaining gates. No security penetration test or production sign-off is implied by passing tests.
