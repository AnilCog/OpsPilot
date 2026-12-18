# Progress — 28 October 2026

Current work: Release Hold Remediation. Investigation/reproduction and supported acceptance checks executed;199 backend/189 frontend tests pass. SQL timeout root cause remains unknown, no production auth fix justified. Final status HOLD; see latest remediation record, RELEASE_READINESS.md and AUTH_TIMEOUT_INVESTIGATION.md. Earlier increment records are historical.

## Previous increment: project CRUD foundation

- Inspected every starter source/configuration file, installed SDKs, SQL availability and Git status. No repository/branch or existing uncommitted Git work exists in this extraction. See ASSESSMENT.md.
- Preserved the React/Vite + ASP.NET Core/SQL Server stack and existing UI.
- Project create/list/detail/update/delete endpoints; editable statuses Planning, Active, Completed and Archived.
- Controlled edit/create form, edit cancellation, DOM focus and server validation messages.
- Reusable useProjects hook, refresh/error/loading/empty/success flows, stale load protection and data-derived project counters.
- SQL Server InitialCreate migration, snapshot and locally pinned EF tool.
- ProblemDetails exception handling and process health endpoint.
- Dependency lockfile and compatible package updates resolving starter vulnerability warnings.
- Six frontend automated tests, a repeatable live API integration script, setup instructions and learning documentation.

## Previous increment verification evidence

| Check | Actual outcome |
|---|---|
| dotnet build | Passed, 0 warnings / 0 errors |
| npm test | 2 files, 6 tests passed |
| npm run build | Passed, Vite 7.3.7 |
| dotnet ef database update | InitialCreate applied to a newly created SQL LocalDB OpsPilotDb |
| dotnet ef migrations has-pending-model-changes | No model changes since migration |
| scripts/Test-Api.ps1 | Passed health, POST/Location, GET, PUT/archive, list, invalid whitespace/null/status, DELETE, 404 |
| API process restart | Temporary project successfully retrieved after stopping/restarting API |
| Browser | Create/edit/archive/refresh succeeded against actual API; captured console had no warnings/errors |
| dotnet list package --vulnerable --include-transitive | No vulnerable packages reported by current sources |
| npm audit --omit=dev | 0 vulnerabilities |

Test records were removed. LocalDB OpsPilotDb remains with its migration schema. API and Vite were started for verification at localhost:5080 and localhost:5173. No Git commit was made because the workspace is not a Git repository. Browser evidence is stored in browser-verification.jpg; it shows the temporary archived project before cleanup.

## Learning status

Implemented and documented: environment files, controlled forms, custom hooks. Partial: DOM refs (forwardRef still pending), debugging workflow. All remaining topics are pending as specified in REACT_LEARNING_GUIDE.md. No claim of all-14 completion.

## Previous increment remaining scope (superseded by authentication update below)

- Authentication, secure JWT lifecycle, CSRF protection, roles, resource authorization and membership are unimplemented. Current API endpoints are unauthenticated; this is a local development foundation.
- Task API is read-only. Task writes, assignees and deadlines remain pending.
- Project dates, ownership identity, membership, search/filter/sort/pagination and concurrency handling remain pending.
- Issues, risks, audit history, releases, approvals, uploads and real dashboard metrics beyond project counts remain pending.
- Redux, router/protected routes, storage examples, uncontrolled inputs, fragments, forwardRef, HOC/render-prop examples, PureComponent/memo and lazy routes remain pending.
- No production deployment or full responsive/device test matrix was executed. Production environment URL remains a placeholder. Current CORS origin is development-only.
- No backend unit-test project yet; live SQL-backed smoke tests provide initial API coverage.

The full specification is not complete. Phase 0 and the project CRUD foundation of Phase 1 are delivered as the first verified increment. Next implement task operations and remaining fundamentals, followed by authentication before introducing restricted data.

## Authentication increment — proposed scope (before implementation)

Baseline re-inspected: no Git repository/branch exists in this extraction. API targets net10.0 with EF Core SQL Server 10.0.14; React remains 19.x/Vite 7.x. Projects support CRUD/archive, tasks support reads, and neither has authentication. Existing tests and migrations will be preserved.

Planned focused increment:
- ASP.NET Core Identity SQL tables and role assignments: Admin, Project Manager, Developer, Tester.
- Short-lived signed JWT in an HttpOnly same-site cookie; CSRF validation for unsafe requests, explicit expiry/re-login, server-side session revocation on logout. No authentication tokens in browser storage.
- Explicit administrator bootstrap command and Admin-only user provisioning; no public registration or fixed credentials.
- Authenticated project/task reads; Admin/Project Manager project writes; Admin-only user management. Resource membership remains a later increment.
- React login/logout/session state, real protected routes, readable 401/403 handling and role-aware project controls.
- SQL migration, backend integration tests, frontend authentication tests and authenticated CRUD smoke tests; update setup/security/API/progress documentation with actual results.


## Authentication increment — completed

### Implemented

- ASP.NET Core Identity 10.0.14 uses the existing SQL Server context for password hashes, lockout and persisted role assignments. No parallel account/password implementation.
- JWT bearer validation with cookie-only transport, configured random signing key, HS256/issuer/audience/lifetime checks, 15-minute expiry and no refresh tokens.
- HttpOnly, SameSite Strict auth cookie; Secure outside Development. Global unsafe-request antiforgery filter protects login/logout and business writes.
- SQL AuthSessions enable immediate logout/replay revocation and per-request security stamp/current-role checks. Protected responses are no-store.
- Login/me/logout endpoints; explicit CLI first-admin provisioning; Admin-only user creation with validated role/password and transactional role assignment. No public signup or default credentials.
- Backend: all recognized roles read projects/tasks; Admin/Project Manager create/update/archive/delete projects; only Admin provisions users. Anonymous access is denied by authorization middleware.
- Frontend: AuthProvider, login/logout states and errors, session restore/expiry, React Router protected routes, Admin provisioning route, role-aware existing CRUD controls and shared cookie/CSRF HTTP handling. No JWT is returned to JavaScript or persisted in browser storage.
- Same-origin `/api` environment setup with Vite development proxy; additive Identity migration, local initialization helper, updated authenticated smoke script and isolated live verification script.

### Actual verification

- `dotnet build OpsPilot.sln`: passed, zero warnings/errors.
- `dotnet test OpsPilot.Api.Tests`: 21 passed, zero failed/skipped, using actual SQL LocalDB with both migrations in an isolated database.
- `npm test`: 19 passed in four files, including the existing six regression tests and added authentication/authorization/CSRF flows.
- `npm run build`: passed.
- `dotnet ef database update`: AddIdentityAndSessions applied to existing OpsPilotDb; both migrations also applied from scratch in disposable integration/smoke databases.
- `dotnet ef migrations has-pending-model-changes`: no pending model changes.
- `scripts/Test-LocalAuthentication.ps1`: passed first-admin bootstrap, all-role provisioning, authenticated Admin/Project Manager CRUD smoke tests, Developer/Tester write denials, non-Admin user-creation denials, logout and session/project persistence after API restart. Temporary database/accounts/processes cleaned afterward.
- Production HTTPS Secure-cookie test, CSRF rejection, expired/invalid JWTs, account lockout and pre-logout cookie replay rejection all passed.
- Backend transitive dependency audit and full npm audit: no vulnerable packages reported by current sources.
- Session restoration serializes SQL expiry explicitly as UTC (Z), with a regression assertion to prevent local-time interpretation.
- All PowerShell scripts parsed successfully. Configuration/source inspection found no committed signing key, fixed backend password or browser-storage token use. There is no Git repository/commit in this extraction.

Initial test failures found an API-only MVC antiforgery service registration issue; the final implementation uses an injected IAntiforgery filter and the tests pass. A lockout assertion initially read stale EF tracked state in the test fixture; it now reloads persisted state. No failed checks are silently counted as passes.

### Files changed / added

- API: Program.cs, project references/UserSecretsId, Identity-aware Data/OpsPilotDbContext.cs, Data/DesignTimeDbContextFactory.cs, Auth/*, Controllers/AuthController.cs, project/task authorization attributes, additive migration and model snapshot.
- Backend testing: OpsPilot.sln and OpsPilot.Api.Tests with SQL-backed fixture/security/regression tests.
- Frontend: React Router dependency/lockfile, Root.jsx, auth/*, main.jsx, shared apiClient/authService, existing project service/App integration, role/error styling, Vite proxy and environment files, additional/updated tests.
- Scripts: Initialize-Development.ps1, ApiTestHelpers.ps1, updated Test-Api.ps1, Test-LocalAuthentication.ps1; ignored local test artifacts.
- Documentation: README, SECURITY, API, DATABASE, TESTING, PROJECT_PLAN, REACT_LEARNING_GUIDE and this progress file.

### Remaining work / checks not performed

- Project membership/resource-level confidentiality remains pending: recognized roles can read all current projects/tasks. OwnerName is still display text.
- Password reset/change/forced initial change, MFA, email verification, role editing/user disabling UI, federation and refresh tokens are outside this increment. Production key-ring/proxy/secret-store deployment is not verified.
- No new full browser login walkthrough or responsive device matrix was executed. Frontend tests cover React login/routing, and real API/SQL tests cover authentication end to end. The old browser image is evidence only for the prior increment.
- The interactive permanent-admin setup prompt was not run on the user's behalf; underlying migration/CLI provisioning was verified with random disposable accounts. OpsPilotDb has the new schema and no fixed seeded administrator. Run README setup to choose your account.
- Remaining business modules and React topics stay pending. Protected routes are now implemented/tested; storage comparison remains a partial lesson.

This focused authentication increment is complete. The full OpsPilot specification is not complete, and no later business module was implemented.



## Increment 3 — proposed scope before implementation

Inspected current README/progress, Identity/JWT/CSRF policies, SQL context/models/migrations, project/task/auth controllers, React components/hooks/services/router and existing tests. No Git repository or AGENTS.md was found in the workspace. Current packages remain net10.0/EF 10.0.14 and React 19/Vite 7; no unrelated dependency is planned.

Implement task CRUD/detail/archive, project/assignee/status/priority filters, validated same-project assignments, due dates/creator/timestamps, SQL rowversion concurrency and explicit membership administration. Final rules are recorded before implementation in MEMBERSHIP_POLICY.md. Preserve project/auth regression tests; extend SQL integration/live smoke and React tests. Use migrations, verify restart persistence, update setup/API/schema/security/progress documentation, and stop at this increment.


## Increment 3 — implemented and verified

### Delivered scope

- Tasks: list/detail/create/edit/soft archive, combined project/assignee/status/priority/archive filters, controlled forms, valid user assignment/unassignment, due date, server-controlled creator, testing notes and UTC timestamps.
- Membership: composite ProjectMembers model, Admin grant/update/remove UI/API, Admin-only minimal user directory, PM creator management membership and explicit global-role plus resource checks.
- Authorization: scoped project/task queries; Admin administrative bypass; management only for authorized PM; assigned developer content/development transitions; member tester testing notes/transitions. Guessed hidden IDs cannot expose or change another project. Assignees must be current eligible project members. Task project is immutable.
- Concurrency: required SQL rowversion on edit/archive, 409 and retained draft with explicit reload, serializable membership/assignment authorization checks and database race mapping. One of two simultaneous editor requests succeeds; the other conflicts.
- Archive/removal: archived tasks and tasks under archived projects are read-only; membership removal is blocked while unarchived assignments remain. Existing project-delete cascade remains documented. No task hard delete/restore endpoint.
- Existing JWT/HttpOnly/CSRF/revocation and project CRUD functionality retained. No additional runtime dependency was needed.

### Final executed verification

| Command/check | Actual result |
|---|---|
| Baseline dotnet test | 21 passed before changes |
| Baseline npm test / build | 19 passed / build passed before changes |
| dotnet build OpsPilot.sln | Passed; zero warnings/errors |
| dotnet test OpsPilot.Api.Tests | 40 passed, zero failed/skipped, real SQL LocalDB |
| npm test | 34 passed in five files, including prior auth/project regressions |
| npm run build | Passed, Vite 7.3.7 |
| dotnet ef database update --project OpsPilot.Api | AddTasksAndMembership applied to existing OpsPilotDb |
| dotnet ef migrations has-pending-model-changes | No model changes since last migration |
| Previous-schema upgrade test | Legacy task content/creation time preserved; UpdatedAt backfilled; creator remains null; no invented membership |
| Simultaneous task edits | Exactly one success and one 409 |
| scripts/Test-LocalAuthentication.ps1 | Passed project/auth regressions plus task/member workflows and restart persistence |
| dotnet list OpsPilot.Api package --vulnerable --include-transitive | No vulnerable packages reported by current sources |
| npm audit | Zero vulnerabilities |
| PowerShell script parsing | All setup/smoke helpers parse successfully |

The live wrapper ran Test-Api as both Admin and PM and Test-TasksApi with all four roles. It checked creator identity, assignment, filters, developer/tester workflow, stale update, archive visibility, blocked member removal, cross-project denials, then restarted the hidden API and verified the persisted Done task, assignee, testing notes, project, membership and session. It cleaned the temporary database and process. Test credentials/keys were generated in memory; no fixed account or secret was added to application source.

Frontend coverage also checks missing detail, invalid input, server-rejected project/user references, loading/error/empty/success states, failed roster retry, and draft preservation. A filter/mutation race was addressed so completion of an earlier save reloads the current filters rather than overwriting them with an old filter snapshot.

### Files changed

- Models: ProjectMember, extended WorkTask/ProjectItem, TaskRequests/TaskRules; Identity-aware context relationships/indexes and AddTasksAndMembership migration/snapshot.
- API: scoped ProjectsController, full TasksController, MembersController, Admin directory action, ProjectAccess service, DataConflictHandler registration.
- Client: TasksPage, ProjectMembers, useTasks/useMembers, taskService, protected routes, project navigation/permission controls, task/member styles and empty/error messages.
- Tests: TaskMembershipTests, MigrationTests and Tasks.test.jsx; original authentication/project tests retained.
- Scripts: Test-TasksApi and extended Test-LocalAuthentication; original authenticated project smoke retained.
- Docs: README, MEMBERSHIP_POLICY (written before implementation), API, DATABASE, SECURITY, TESTING, PROJECT_PLAN, REACT_LEARNING_GUIDE and PROGRESS.

### Limits / stopping point

- No full browser walkthrough or responsive/device matrix was performed. React behavior is verified by automated frontend tests; real API/SQL and restart behavior by integration/live tests. The old browser image only documents increment 1.
- Existing projects without members require Admin assignment before non-Admin access. OwnerName grants nothing. Admin access is explicit and tested without membership.
- Task restoration/movement, task hard delete, pagination, notifications and richer activity history are not part of this increment. Existing project deletion still cascades.
- Production proxy/key deployment and the interactive permanent-account prompt were not executed on the user's behalf. Existing authentication limitations (MFA/password reset/change flows etc.) remain documented separately.
- No Git repository exists in this extraction, so branch/status/commit are unavailable. Source changes were made in place without initializing Git.
- Issues, risks, governance, release management and unrelated React topics remain pending. This increment stops after task management and project membership authorization.

## Increment 4 — scope before implementation

Inspected current README/progress, models/migrations, scoped project/task/member APIs, JWT/CSRF and concurrency policies, React task/member screens/hooks/services/routes and SQL/frontend tests. No Git repository/AGENTS.md was found. Existing implementation will be extended in place without new unrelated dependencies.

Implement project/task-linked Issues and Risks with scoped reads, validated references, controlled role/owner/assignee writes, transitions/closure, filters, dates, rowversions, accessible React screens, SQL migration and tests. Risk assessment uses the documented 1–5 product and API-supplied level bounds. The final policy is recorded before implementation in ISSUES_RISKS_POLICY.md. Extend existing regression/live-restart tests and documentation; stop before governance, releases or dashboard work.


## Increment 4 — implemented and verified (27 October 2026)

### Implemented scope

Issues: report/create, scoped list/detail, update, resolve/verify/terminal close; project and optional task links; category/severity/priority/status/assignee/reporter/date/notes/timestamps. Combined project/status/severity/priority/assignee filters; include-closed support. Risks: create/list/detail/update/terminal close; project/task link, required owner/creator, probability/impact, computed score/level, mitigation/contingency/closure plans, review date and timestamps; project/status/owner/level filters. SQL migration includes rowversions, FK/indexes and assessment check constraints. No unrelated runtime dependency was introduced.

Authorization matrix and transitions are in ISSUES_RISKS_POLICY.md, recorded before implementation and clarified to distinguish initial reporting classification from subsequent management triage. Admin all-project access; all other access requires current membership. Managing PM requires role plus management membership. Members report Open unassigned issues; managers triage/assign, assigned Developers work/resolve, Testers verify Resolved issues. Managers assess/administer risks; current owner maintains plans/review/progress only. Backend enforces field restrictions, references, transitions and scoped reads/writes. Hidden IDs return 404. Closed/archived-parent records are read-only. New links must use active same-project tasks. Assignments/owners must be eligible same-project members. Non-Closed assignments block member removal; closed history is retained. Serializability protects these checks.

Risk scale: probability 1 Rare through 5 Almost certain, impact 1 Negligible through 5 Severe; score = probability × impact, persisted computed by SQL. Low 1–4, Moderate 5–9, High 10–16, Critical 17–25. Canonical API bounds drive filtering/classification and `/api/risks/scale` UI preview metadata. All 25 combinations verified on SQL and frontend. These are application-specific categories.

React protected Issues/Risks routes and sidebar links reuse AuthProvider, shared cookie/CSRF HTTP handling and existing project/member hooks. Controlled accessible labels/forms, API permissions, link/member choices, filters, scale preview, loading/error/empty/success states and explicit conflict reload are implemented. Tokens remain in HttpOnly cookies; no localStorage token or new credential storage. Stale conflicts preserve drafts. Database deadlocks wrapped by EF now map to 409 even with multiple exception wrappers; no silent retry is introduced.

### Executed verification

| Command / check | Actual result |
|---|---|
| Baseline dotnet test OpsPilot.Api.Tests | 40 passed |
| Baseline npm test / build | Initial default workers had startup timeout errors; isolated single-worker retry passed 34; build passed |
| dotnet build OpsPilot.sln | Passed, zero warnings/errors |
| dotnet test OpsPilot.Api.Tests --logger console;verbosity=minimal | Final 97 passed, zero failed/skipped; real SQL LocalDB |
| New simultaneous issue/risk write tests | Exactly one 200 and one 409; initial issue test found nested SQL deadlock returning 500, fixed before final full pass |
| npm test | Final 76 passed in 6 files; maxWorkers=1 retains isolation and avoids observed startup contention |
| npm run build | Passed, Vite 7.3.7, 58 modules |
| dotnet ef migrations add AddIssuesAndRisks --project OpsPilot.Api | Generated migration and snapshot |
| dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build | No changes since last migration |
| dotnet ef database update --project OpsPilot.Api --no-build | Applied 20261027124855_AddIssuesAndRisks to existing OpsPilotDb |
| sqlcmd migration-history query | All four migrations confirmed in OpsPilotDb |
| MigrationTests legacy upgrade | Passed; old project/task data preserved; new tables initially empty |
| ./scripts/Test-LocalAuthentication.ps1 | Passed project/auth/task/member regressions and new issue/risk live checks; API restart persistence passed; cleanup completed |
| dotnet list OpsPilot.Api package --vulnerable --include-transitive | No known vulnerable packages reported by configured sources |
| npm audit | Zero vulnerabilities |
| PowerShell parser checks on scripts/*.ps1 | Passed |
| Scoped source/config credential/token-storage review | No new secret values/default credentials/localStorage token storage found |
| Full browser walkthrough | Not executed |

Migration commands explicitly used the existing integrated LocalDB connection when required: Server=(localdb)\MSSQLLocalDB;Database=OpsPilotDb;Integrated Security=true;TrustServerCertificate=true. No production credential was created. Dotnet/npm checks required sandbox access to the existing SDK/cache directories; they executed successfully. Test logs reside under ignored .test-artifacts, not source fixtures. No Git metadata exists, so Git status/diff/commit verification cannot run and nothing was committed.

Backend added 57 cases for issues/risks, including role matrix, creator/score spoof protection, successful and forbidden transitions/fields, invalid references, combined filters, anonymous/CSRF, rowversion, concurrent writes, cross-project access, archived task/project rules, member removal/history and actual SQL project cascade. Frontend added 42 cases; original 34 regressions remain. Live smoke exercised all four role sessions, issue report/assignment/developer resolution/tester closure, risk owner mitigation and assessment denial, filters/scoring, stale edits, missing references, member-removal blocking, unauthorized IDs and missing authentication/CSRF. After restart the same sessions retrieved a Closed issue with resolution notes/task link and a Mitigating risk with score 20/Critical, owner and mitigation plan. Existing project/task/membership/session persistence also passed. The disposable database/process were cleaned in finally.

### Changed files

- API models: Models/IssueRiskItems.cs, Models/IssueRiskRequests.cs.
- API logic: Controllers/IssuesController.cs, Controllers/RisksController.cs, Services/IssueRiskRules.cs, Services/ProjectAccess.cs, Controllers/MembersController.cs and Data/DataConflictHandler.cs.
- Database: Data/OpsPilotDbContext.cs; Migrations/20261027124855_AddIssuesAndRisks.cs and .Designer.cs; OpsPilotDbContextModelSnapshot.cs.
- Client: src/records/RecordWorkspace.jsx, src/hooks/useProjectRecords.js, src/services/recordService.js, src/Root.jsx, src/App.jsx, src/App.css and vite.config.js under supportpilot-client.
- Tests: OpsPilot.Api.Tests/IssueRiskTests.cs, MigrationTests.cs; supportpilot-client/src/records/RecordWorkspace.test.jsx.
- Live verification: scripts/Test-IssuesRisksApi.ps1 and scripts/Test-LocalAuthentication.ps1.
- Documentation: README.md, docs/PROGRESS.md, ISSUES_RISKS_POLICY.md, API.md, DATABASE.md, TESTING.md, SECURITY.md and PROJECT_PLAN.md.

### Remaining work / stopping point

Increment 4 is complete within the documented policy. No full browser/accessibility/device walkthrough was performed; no claim that automated component tests prove visual quality. Production deployment/reverse-proxy and earlier authentication limitations remain. Pagination, notifications, activity history, reopening Closed issues/risks and risk hard-delete/restore are not included. Closure retains records instead of per-record archiving. Existing administrative project deletion continues to cascade and was tested. Existing projects still need Admin membership grants for non-Admins. Governance, releases and dashboard development remain pending and were not started.

## Increment 5 — scope before implementation

Inspected actual README/progress, .NET 10/EF Identity architecture, four migrations, membership scopes, task/issue/risk controllers and serializable rowversion conventions, React routes/screens/hooks/services and SQL/frontend tests. No Git repository or AGENTS.md found; preserve the extraction in place. Proposed model, relationships, lifecycle, history semantics and role/owner permissions are recorded before changes in GOVERNANCE_POLICY.md. Implement reviews/participants, immutable decisions, accountable follow-up actions linked to existing work, transactional history, scoped APIs/React UI, migration and regression/live-restart verification. Stop before releases/dashboard.


## Increment 5 — implemented and verified (27 October 2026)

### Model, lifecycle and authorization

The model and permission matrix were documented in GOVERNANCE_POLICY.md before implementation. Reviews belong to an existing project and store title/description, scheduled/actual dates, eligible member owner, distinct participants, status, creator/timestamps and SQL rowversion. Decisions are append-only review records with text/rationale, authenticated maker/server UTC date and optional links to the project's existing task, issue and risk. Actions are governance commitments with owner/due date/status/completion details/links/timestamps/rowversion; they do not copy or mutate existing execution modules. History records actor/email snapshot, UTC time, action/type/affected ID and before/after JSON for every successful mutation in the same SQL transaction. Failed writes add no history. No preexisting audit/governance model was duplicated.

Review: Draft → Scheduled → In Progress → Completed, or Cancelled from a nonterminal status. Scheduled date is required from Scheduled onward; actual review date is required from In Progress onward, not future and not before schedule. Completion requires a decision; completion/cancellation require all actions finished. Actions: Open ↔ In Progress → Completed; managers may Cancel. Completion/cancellation requires details. Terminal review/actions and archived projects are read-only. There are no governance hard-delete/reopen endpoints or decision/history rewrite APIs. Corrections are subsequent decisions.

| Action | Admin / managing PM | Other recognized project members |
|---|---|---|
| View reviews, participants, decisions, actions, history | Admin all projects; PM member scope | Member project scope |
| Create/edit/transition reviews; assign owners/participants | Yes | No |
| Record decisions during In Progress | Yes; maker=self | No |
| Create/assign/edit/cancel actions | Yes | No |
| Progress action and edit completion details | Yes | Current owner only |

PM management requires current global role plus CanManage membership. Review ownership/participation is not a grant. Eligible owner/participants are unlocked supported-role members of the same project (including assigned Admin). Missing/hidden project/review IDs return 404. All field restrictions, lifecycle/reference and membership rules are rechecked by the backend. New task/issue/risk links must be active and same-project; historical links can remain. Membership removal is blocked by nonterminal review ownership/participation or outstanding action ownership. Completed/cancelled history survives membership removal.

Serializable mutations validate the parent scope first. Every child write advances the review rowversion; action updates additionally require their own rowversion. Actual simultaneous writes return exactly one success and one 409. The UI keeps review/action drafts after conflicts and requires explicit Reload review. History is saved after generated child IDs are available, inside the same transaction. Existing Admin project deletion still cascades all governance data/history; this is application history, not an externally immutable compliance ledger.

Outstanding = Open/In Progress. Overdue = outstanding and due date before today's UTC date. Server flags/counts/asOfDate drive the UI. Required title ≤160, review description/decision/rationale/details ≤2000, action description ≤1000; up to 50 distinct eligible participants; action due date required. Calendar dates use ISO format and past due dates are allowed. Actor/maker/creation time cannot be client spoofed. No secret/default credential/token-storage behavior changed.

### API and frontend

API base `/api/governance/reviews`:

- GET list (projectId, status, ownerId, actionOwnerId, outstandingOnly, overdueOnly); POST Draft review (201 + Location).
- GET/PUT `/{id}` for detail, manager edits and lifecycle; full body plus last rowVersion.
- POST `/{id}/decisions` with decisionText/rationale/business links/reviewRowVersion.
- POST `/{id}/actions` with description/ownerId/dueDate/status/details/business links/reviewRowVersion.
- PUT `/{id}/actions/{actionId}` additionally carries action rowVersion.
- GET `/{id}/history` for immutable-through-API change records.

Child mutations return updated full review with current parent/child versions. Invalid input/reference/date=400; forbidden role/field/transition=403; hidden/missing=404; stale/terminal/archived/outstanding-action conflict=409; unauthenticated=401. Existing cookie/CSRF/no-store/session-expiry behavior is retained.

Protected `/governance` route and active sidebar link expose reviews, participants, append-only decisions, follow-up action forms and history. Controlled labels/forms, eligible member/reference choices, combined filters, status/count/overdue indicators, validation, loading/error/empty/success states, reference/history retry and authorization-aware controls reuse existing architecture. All linked work stays in its original module. No release or dashboard functionality was added; the existing dashboard placeholders are unchanged.

### Commands and actual results

| Executed command / check | Actual result |
|---|---|
| Baseline dotnet test OpsPilot.Api.Tests | 97 passed, zero failed/skipped |
| Baseline npm test | 76 passed in 6 files |
| dotnet build OpsPilot.sln | Passed, zero warnings/errors |
| dotnet ef migrations add AddGovernance --project OpsPilot.Api --no-build | Generated migration/designer/snapshot |
| dotnet test OpsPilot.Api.Tests --logger 'console;verbosity=minimal' | 131 passed, zero failed/skipped; real SQL LocalDB |
| npm test (supportpilot-client) | 94 passed in 7 files; existing isolated maxWorkers=1 configuration |
| npm run build (supportpilot-client) | Passed, Vite 7.3.7, 61 modules |
| dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build | No changes since last migration |
| dotnet ef database update --project OpsPilot.Api --no-build | Applied 20261027135553_AddGovernance to existing OpsPilotDb |
| sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -d OpsPilotDb -Q 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId' | Confirmed all five applied migrations |
| ./scripts/Test-LocalAuthentication.ps1 | Passed prior module regressions plus governance live workflow and restart persistence; cleanup completed |
| dotnet list OpsPilot.Api package --vulnerable --include-transitive | No known vulnerable API packages reported by current sources |
| npm audit | Zero vulnerabilities |
| PowerShell Parser::ParseFile on scripts/*.ps1 | All helpers parsed successfully |
| Scoped source scan for password/signing-key/private-key/localStorage patterns in new governance files | No matches; no new secrets/token storage found |
| sqlcmd disposable smoke database query | Zero remaining OpsPilot_AuthSmoke_ databases |
| Git status | Unavailable: extraction has no Git repository; no commit was made |
| Full browser walkthrough | Not executed |

EF commands explicitly used the existing integrated LocalDB connection when needed: `-- --ConnectionStrings:OpsPilot 'Server=(localdb)\MSSQLLocalDB;Database=OpsPilotDb;Integrated Security=true;TrustServerCertificate=true'`. SDK/npm checks ran with access to existing local runtimes/caches. Some initial invocations used the wrong parent directory and failed before running verification; they were rerun from OpsPilot or supportpilot-client, and only completed results are counted above. Test logs are under ignored .test-artifacts. No account/database reset or production deployment was performed.

Backend GovernanceTests adds 34 cases for lifecycle, date/length/reference validation, owner/participants, maker spoof protection, permissions, same/cross-project links and reads/writes/history, archived/terminal records, cancellation/closure guards, UTC filters/overdue, blocked membership removal, transactional actor/before/after history, stale/actual simultaneous parent and child updates, anonymous/missing CSRF, missing IDs and actual SQL project cascade. MigrationTests applies the latest schema and preserves legacy project/task values, with initially empty governance/history. Existing 97 tests remain.

Frontend GovernancePage.test.jsx adds 18 cases for controlled review/participant/owner/date creation and edit, server rowversions, decision and action links, completion, owner controls, combined filters/counts/overdue, review/action draft retention on 409, required/invalid inputs, server rejection, terminal read-only detail, hidden detail, loading/error/empty/retry, reference failure/retry and history retry. Existing 76 tests remain. Mocked components establish UI behavior; SQL/live tests establish backend security and persistence.

Test-GovernanceApi creates its own project/members and uses four live role sessions. It verifies review scheduling/start, immutable authenticated decision attribution with all three link types, Open overdue action creation/filtering, blocked premature completion, owner metadata denial, wrong-owner denial, owner completion/details, terminal review/history, stale write, invalid owner, anonymous/CSRF and hidden-project denial. The wrapper then restarts the API using the same key/database. A Tester session retrieves the Completed review, two participants, one decision, Completed action with owner/task/issue/risk links/details and seven persisted history entries. Existing project/task/issue/risk/session/membership restart checks also pass. Hidden child process and disposable SQL database are cleaned in finally.

### Changed files

- API entities/DTOs: `OpsPilot.Api/Models/Governance.cs`, `GovernanceRequests.cs`.
- API policies/endpoints: `OpsPilot.Api/Services/GovernanceRules.cs`, `Controllers/GovernanceController.cs`, `Controllers/MembersController.cs`.
- SQL: `OpsPilot.Api/Data/OpsPilotDbContext.cs`, `Migrations/20261027135553_AddGovernance.cs`, corresponding `.Designer.cs`, `OpsPilotDbContextModelSnapshot.cs`.
- Client: `supportpilot-client/src/governance/GovernancePage.jsx`, `useGovernance.js`, `src/services/governanceService.js`, `src/Root.jsx`, `src/App.jsx`, `src/App.css`.
- Tests: `OpsPilot.Api.Tests/GovernanceTests.cs`, `MigrationTests.cs`, `supportpilot-client/src/governance/GovernancePage.test.jsx`.
- Live helpers: `scripts/Test-GovernanceApi.ps1`, `Test-LocalAuthentication.ps1`.
- Docs: `README.md`, `docs/GOVERNANCE_POLICY.md`, `PROGRESS.md`, `API.md`, `DATABASE.md`, `TESTING.md`, `SECURITY.md`, `PROJECT_PLAN.md`.

### Remaining work / stopping point

Governance Management is complete within the documented policy. A full browser/accessibility/device walkthrough has not been performed; component tests do not establish visual quality. Production deployment/hardening and earlier authentication limitations remain. Pagination, notifications, attachments, terminal record reopening, cross-project governance and an external immutable audit sink are not included. History is application/project scoped and inherits existing administrative project cascade deletion. Governance commitments reference existing work rather than duplicating execution workflows. Existing projects require Admin membership grants for non-Admins. Release management and dashboard implementation were not started. Stop after this increment.

## Increment 6 — scope before implementation

Inspected actual README/progress, original SPECIFICATION Module 5 and pasted handoff, models/five migrations, SQL/Identity/JWT/CSRF policies, membership/role scopes, governance/history/rowversion conventions, React services/routes/screens and real SQL/frontend tests. No Git repository or AGENTS.md found. Release requirements are reconciled in RELEASE_POLICY.md before implementation: notes/HTTPS evidence, scoped releases/linked work, measured SQL readiness plus explicit human attestations, two separated named approval slots/rounds, immutable decisions and transactional history, release recording/persistence rather than deployment automation. Preserve all five increments; stop before dashboard.


## Increment 6 — implemented and verified (27 October 2026)

### Requirements reconciliation and model

Inspected actual .NET 10/Identity/EF/JWT/CSRF architecture, five migrations, ProjectAccess and governance/history/rowversion conventions, React screens/routes/services/tests, README/progress and original SPECIFICATION.md Module 5/pasted handoff. No Git repository or AGENTS.md found. RELEASE_POLICY.md was written before implementation. Original release records/notes/evidence/approvals/deployment-status/history requirements are implemented as stored notes and HTTPS evidence references, linked existing work, human approval and manual release recording. No unsupported external test/deployment check is invented; supporting URLs are not fetched, and no upload/CI/deployment subsystem was introduced.

ReleaseRecord stores immutable project, name/version/description/eligible owner/planned date, notes/testing evidence/HTTPS references, state, creator/time, approval round/requestor/time/fingerprint, actual server release timestamp and deployment reference/notes, timestamps and rowversion. Releases link existing tasks/issues/risks via FK joins, at most 100 distinct positive IDs of each type. ReleaseApproval has release/round/required role slot/named approver, requestor/time, Pending/Approved/Rejected/Withdrawn, immutable decision actor/time/comment and rowversion. Unique indexes enforce one slot and one person per round. ReleaseHistory is release-owned transactional actor/email/time/action/affected ID/comment/before/after JSON, including requested evidence fingerprint and loaded work status/rowversions/testing notes. Review-owned GovernanceHistory was not repurposed or coupled to fake reviews. Existing work modules are neither copied nor automatically mutated.

### Lifecycle, readiness and permissions

Draft → Pending Approval → Approved → Released. Rejection sets Rejected and withdraws other pending requests. Manager revision from Pending Approval/Approved/Rejected returns Draft; content can only be edited in Draft and new approval requires a fresh round. Old decisions remain immutable/visible. Managers can Cancel nonterminal records with a reason. Released/Cancelled are terminal retained history; no hard-delete/reopen. Project/version is unique under SQL collation, including cancelled versions. Ordinary content DTOs cannot set state, actual date, fingerprint or actors.

Readiness is evaluated from SQL in serializable transactions at request, affirmative approval and final release:

- Non-Archived project, current eligible owner, release notes/testing evidence and supporting HTTPS references.
- At least one included task; all included tasks unarchived Done with nonblank TestingNotes. This proves recorded state/evidence, not actual test execution.
- Included issues Closed; all project-wide High/Critical severity issues Closed, including omitted/Resolved issues.
- Included and project-wide Critical risks Accepted/Closed. Threshold uses existing RiskRules metadata (currently score >=17); lower risks can retain their current disposition.
- Valid same-project references; fingerprint of editable release fields and included SQL rowversions unchanged since requesting approvals. Included-work changes require revision/new round. New project blockers are independently rechecked at release.

| Action | Backend permission |
|---|---|
| View release/readiness/approvals/history | Admin all projects; other recognized roles current project membership |
| Create/edit Draft, request/revise/cancel | Admin or managing PM (global role + CanManage membership) |
| Tester decision | Named current eligible Tester member |
| PM decision | Named current eligible PM with management membership |
| Record Released | Admin/managing PM distinct from both approvers, with all readiness/approval conditions passing |

Required approvers are two distinct people, separate from creator, owner and round requestor. Viewing, owning or Admin access alone never authorizes approving. Both current-round decisions must be Approved; exact role/membership/PM management/lockout eligibility is rechecked. The releaser cannot be an approver. Comments are required on decision/revise/cancel/release; release additionally requires a valid HTTPS deployment reference. Named eligible approvers can reject deteriorated readiness, but cannot affirmatively approve it. Failed commands add no decision/history. Creator/requestor/decision/release actor/time are server controlled. Current readiness shown after release does not retroactively undo its historical recorded state.

Every mutation carries current release rowVersion; decisions additionally require approvalRowVersion and touch parent version. Serializable queries protect races involving included work, blockers, approvers and membership. Duplicate/conflicting/stale votes and commands return 409; wrong actor/role 403; invalid inputs/references 400; missing/hidden IDs 404; anonymous 401. Current nonterminal owner/active approval commitments block membership removal. Role/management/lockout changes can invalidate eligibility and require revision/replacement. Existing Admin project deletion still cascades release/history data; this is application history, not an external immutable ledger.

### API and UI

API `/api/releases`: GET filtered list, POST Draft (201+Location), GET/PUT `/{id}`, manager-only GET `/{id}/approver-options`, POST `/{id}/request-approvals`, POST `/{id}/approvals/{approvalId}/decision`, POST `/{id}/revise`, `/cancel`, `/release`, GET `/{id}/history`. Filters: projectId/status/ownerId, plannedFrom/plannedTo and releasedFrom/releasedTo (inclusive ISO dates, actual ranges UTC). All lifecycle/decision commands return refreshed detail/versions. API.md documents request bodies, bounds and codes.

Protected `/releases` and active sidebar navigation provide controlled creation/edit/inclusion/owner/date/evidence forms, filters, status indicators, server readiness reasons and recorded task notes, eligible named approver choices, all rounds/comments/timestamps, reasoned state changes and history snapshots. Loading/error/empty/success, references/approvers/history retry and explicit Reload release preserve drafts/comments after conflicts. Buttons reflect server permissions but every rule is independently enforced by the API. Existing cookie/CSRF/session/no-store behavior is reused; no localStorage, credential/token mechanism or runtime dependency was added. Dashboard placeholders remain unchanged.

### Executed commands and actual results

| Command / check | Actual result |
|---|---|
| Baseline dotnet test OpsPilot.Api.Tests --logger 'console;verbosity=minimal' | 131 passed, zero failed/skipped |
| Baseline npm test | 94 passed in 7 files |
| dotnet build OpsPilot.sln | Final passed with zero warnings/errors |
| dotnet ef migrations add AddReleasesAndApprovals --project OpsPilot.Api --no-build | Generated migration/designer/snapshot |
| dotnet test OpsPilot.Api.Tests --logger 'console;verbosity=minimal' | Final 179 passed, zero failed/skipped, real SQL LocalDB; final evidence-snapshot changes included |
| npm test (supportpilot-client) | Final 118 passed in 8 files; isolated maxWorkers=1 retained |
| npm run build (supportpilot-client) | Final passed, Vite 7.3.7, 64 modules |
| dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build | No changes since last migration |
| dotnet ef database update --project OpsPilot.Api --no-build | Applied 20261027141947_AddReleasesAndApprovals to existing OpsPilotDb |
| sqlcmd migration-history query against OpsPilotDb | All six migrations confirmed |
| ./scripts/Test-LocalAuthentication.ps1 | Passed all previous module regressions plus release/approval workflow and restart persistence; final history changes included |
| dotnet list OpsPilot.Api package --vulnerable --include-transitive | No known vulnerable API packages reported by configured sources |
| npm audit | Zero vulnerabilities |
| PowerShell Parser::ParseFile on scripts/*.ps1 | All helpers parsed successfully |
| Scoped source scan for localStorage/signing-key/bootstrap-password/private-key patterns in release files | No matches; no new secret/token storage introduced |
| sqlcmd smoke-database cleanup query | Zero remaining OpsPilot_AuthSmoke_ databases |
| Git status at outer/project roots | Unavailable: no Git repository; no commit made |
| Full browser walkthrough | Not executed |

EF commands used the existing connection when needed: `-- --ConnectionStrings:OpsPilot 'Server=(localdb)\MSSQLLocalDB;Database=OpsPilotDb;Integrated Security=true;TrustServerCertificate=true'`. Migration history query: `sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -d OpsPilotDb -Q 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId'`. SDK/npm commands used existing local runtime/cache access. Test outputs are ignored `.test-artifacts` logs; no production deployment, reset or permanent account provisioning occurred.

Intermediate results are reported separately: first expanded backend run passed 173 and failed one existing login/provisioning test at login with HTTP500 after nearly two minutes. No root cause was reproduced; the next detailed full run passed 174 in ~37s, and expanded final full runs passed 179 in ~27s. No authentication behavior was changed to hide the failure. The first frontend release run passed 117 with one ambiguous option selector; that selector was scoped correctly. A final evidence-display edit briefly introduced a JSX quote syntax error (only the previous 94 tests collected/passed); it was corrected, then final full frontend verification passed 118 and production build passed. One overlapping log-redirection attempt was refused by Windows and rerun after the earlier process finished. The initial controller Request-name hiding warning was removed by renaming RequestApprovals; final build has no warnings.

ReleaseTests adds 48 real SQL cases: full lifecycle/filters/date/history/evidence persistence, role/manage/owner boundaries, named distinct exact-role approvers and creator/owner/requestor/releaser separation, rejection/withdrawal/revision/retained rounds, SQL readiness/missing evidence/task status/testing notes/archiving, final late issues/risks/included fingerprints/current roles/management/lockout, all three same/cross-project linked types, invalid fields/URLs/duplicates, stale and actual simultaneous edit/conflicting votes, immutable decisions, anonymous/CSRF/comments, membership commitments, terminal/archived behavior and project cascade. MigrationTests preserves legacy project/task content while adding initially empty release/approval tables. Previous 131 cases remain.

ReleasesPage.test.jsx adds 24 cases: HTTPS reference validation, controlled create/edit/inclusion/owner/date, named approval slots/readiness reasons, role/owner/view boundaries, Tester votes/rejection under deteriorated readiness, revision/cancellation/reasons, separated release recording/actual date, filters, conflict draft retention/reload, server errors/invalid input, hidden detail and loading/error/empty/reference/history/approver retry. Previous 94 component/service tests remain. Component mocks do not replace backend authorization tests.

Live Test-ReleasesApi uses its own project/roles and includes a Done task with notes, Closed issue and Accepted Critical risk. It edits the Draft, checks duplicate versions and forbidden creation, rejects round 1 (remaining request Withdrawn), revises and obtains round-2 approvals, changes task evidence and verifies release is blocked, revises/reapproves round 3, creates a late High-severity project issue and verifies release is blocked again, closes that blocker and records Released with a distinct Admin. It checks wrong-actor/duplicate decisions, membership blocking, cancellation, filters, history, anonymous/CSRF and hidden-project denial. After API restart the same Tester session retrieves Released/actual date/deployment notes, included work, three rounds/six approval requests (five immutable decisions plus one withdrawal) and 13 history entries. Prior project/task/issue/risk/governance/session/membership restart checks pass. Hidden child process/disposable database cleanup completed; no actual deployment was executed.

### Changed files

- API entities/DTOs: `OpsPilot.Api/Models/Release.cs`, `ReleaseRequests.cs`.
- API lifecycle/readiness/auth: `OpsPilot.Api/Controllers/ReleasesController.cs`, `Controllers/MembersController.cs`, `Services/ReleaseRules.cs` (reuses ProjectAccess/RiskRules/Identity/exception handler).
- SQL: `OpsPilot.Api/Data/OpsPilotDbContext.cs`, `Migrations/20261027141947_AddReleasesAndApprovals.cs`, corresponding `.Designer.cs`, `OpsPilotDbContextModelSnapshot.cs`.
- Client: `supportpilot-client/src/releases/ReleasesPage.jsx`, `useReleases.js`, `src/services/releaseService.js`, `src/Root.jsx`, `src/App.jsx`, `src/App.css`.
- Tests: `OpsPilot.Api.Tests/ReleaseTests.cs`, `MigrationTests.cs`, `supportpilot-client/src/releases/ReleasesPage.test.jsx`.
- Live verification: `scripts/Test-ReleasesApi.ps1`, `Test-LocalAuthentication.ps1`.
- Docs: `README.md`, `docs/RELEASE_POLICY.md`, `PROGRESS.md`, `API.md`, `DATABASE.md`, `TESTING.md`, `SECURITY.md`, `PROJECT_PLAN.md`.

### Remaining work / stopping point

Release Management and Approvals is complete within the documented policy. Dashboard implementation was not started. No full browser/accessibility/device walkthrough or production deployment was performed. Test/CI results and external evidence contents are not automatically verified; release recording does not execute deployment. File uploads, notifications, pagination, approver delegation/variable approval policies, terminal reopening and an external immutable audit sink are future work. Application history inherits existing administrative project cascade deletion. Existing production/authentication limitations remain. Projects require explicit membership for non-Admins, and separated approvals may require an Admin to provision additional eligible PM/Tester members; there is no default approver or Admin bypass. The earlier isolated login500 was not reproduced and remains an honest verification caveat. Stop after increment 6.

## Increment 7 — scope before implementation

Inspected actual README/progress, original Module 6 metrics/search/charts requirements, .NET/Identity/EF/membership/authorization/no-store APIs, existing status/risk/readiness/history models, React routing/hooks/placeholder cards, dependency manifest and SQL/component tests. No Git repository or AGENTS.md found. DASHBOARD_METRICS.md defines scope, numerators/denominators, exact status/date boundaries, data gaps, health categories, query/list limits and shared readiness calculation before implementation. Add scoped dashboard projections and accessible responsive real-data UI without schema/chart dependencies; preserve six increments and stop before claiming React14/final E2E completion.


## Increment 7 — implemented and verified (27 October 2026)

### Inspection and metric contract

Inspected actual repository/extraction, README/progress, original SPECIFICATION.md Module6 requirements, .NET10/EF/Identity/JWT/CSRF/no-store/membership policies, project/work/status/risk/governance/release/readiness/history models and APIs, React routes/hooks/state/placeholder cards/dependencies and SQL/component tests. No Git repository at either root and no AGENTS.md; preserved working files in place. No existing chart library was present. DASHBOARD_METRICS.md was written before implementation with exact numerators/denominators/status mappings/date bounds/data gaps and query/payload limits.

GET `/api/dashboard` accepts optional positive projectId, project-name search≤80 and windowDays1–90/default30. It captures one UTC instant/date and upcoming end; dates today count upcoming but not overdue. Upcoming window is [today,today+windowDays), exclusive end. Project totals include all visible matched projects, including Archived; operational metrics exclude Archived parent projects and archived tasks. Hidden/missing projectId404; hidden-only search gives empty authorized results; invalid filters400; anonymous401. Every aggregate/readiness/highlight/history source is scoped before calculation or limiting.

| Metric | Implemented definition |
|---|---|
| Projects | Total/Active/Archived plus exact Planning/Active/Completed/Archived/Other status counts |
| Tasks | Unarchived status counts; completed=Done, open=not Done, overdue=open/non-null due date<UTC today |
| Progress |100*Done/all unarchived scoped tasks, one decimal midpoint-away-from-zero; null for empty denominator |
| Issues | All issue status counts; open=not Closed including Resolved; open severity distribution; unclosed Critical and High/Critical release blockers |
| Risks | Non-Closed including Accepted; existing SQL probability*impact score and RiskRules levels; unaccepted Critical separately |
| Governance | Outstanding Open/In Progress actions under nonterminal reviews; overdue due<today; Scheduled reviews in window and overdue scheduled meetings separately |
| Releases | Upcoming/overdue planned Draft/Pending Approval/Approved only; current Rejected separately |
| Approvals | Current-round Pending requests on Pending Approval records; actor-assigned subset; distinct retained release+rounds containing Rejected decisions |
| Readiness | Candidates=nonterminal operational releases; blocked candidates, total failed data checks and failure count per each of eight shared checks |
| Activity | Latest20 scoped GovernanceHistory/ReleaseHistory events only; no fabricated unaudited module activity |

Known status/severity buckets include zeros and Other for legacy values. Risk level bounds come from RiskRules (Low1–4, Moderate5–9, High10–16, Critical17–25); Accepted exposure is explicitly visible. Readiness data checks are distinct from current approval eligibility/completion/fingerprint gates. Pending-request appearance never grants authority to approve. There is no delivery forecast, CI verification or opaque governance score.

Project indicators cap20 name/ID-ordered rows with Done/total/progress and the actual overdue/blocker counts. Attention if any overdue task/action, unresolved High/Critical issue or unaccepted Critical risk; otherwise No flagged blockers when tasks exist, No task data when none; Archived overrides. Highlights cap10 each (overdue tasks/actions, highest-score risks, upcoming reviews/releases, pending requests). Aggregates are uncapped by list limits. Recent activity scopes and takes latest20 per existing source then merges/takes20 by UTC timestamp/source/ID; actor/action/parent metadata only, no comments/JSON snapshots. Its time window is latest retained events, not the upcoming-date window.

### Backend and frontend implementation

DashboardController uses SQL GROUP BY/COUNT/EXISTS and correlated projections, not module graph loads or per-project/release roundtrips. It materializes only bounded project/highlight/history rows and slim release-check projections needed for exact shared HTTPS validation. A serializable read transaction keeps scope/metrics/highlights consistent under concurrent membership/work changes, without changing database snapshot isolation configuration. Command-count tests bound roundtrips as scope grows; no production-volume performance claim is made.

ReleaseReadiness centralizes the eight existing release data checks in a query projection shared with ReleasesController: project/owner/evidence/included testing/included issues/project blockers/included risks/Critical project risks. Status/member/relationship conditions run in SQL; exact ReleaseRules HTTPS validation runs on projected reference strings. A BIN2 whitespace pattern matches .NET whitespace semantics for notes, tested with tabs/newlines/nonbreaking/em spaces. Release fingerprint/approver conditions and serializable write workflow remain enforced; previous179 tests and live approvals regressions pass. No release state or persisted business record is rewritten by dashboard reads. No new table/migration/index/runtime/chart dependency.

Protected `/dashboard` and Project sidebar/card links expose real cards, accessible count/percentage tables with CSS bars, progress/attention, work/risk/review/release/approval highlights and retained activity. Controlled project/search/window filters, loading/empty/error/refresh/retry, stale-response guards, project-choice retry and logout error handling are implemented. Errors clear prior dashboard data. All metrics explain scope/denominators/UTC bounds/data gaps. Existing task/issue/risk/governance/release screens hydrate supported URL filters so dashboard links work; list endpoints retain their own archive/status semantics and project-name search is dashboard-only. Inclusive release-list end dates use returned windowLastDateInclusive. Existing project CRUD/auth/default route remains intact; fake governance-score placeholder was replaced with a dashboard link.

### Executed commands / actual results

| Command/check | Actual result |
|---|---|
| Baseline dotnet test OpsPilot.Api.Tests --logger 'console;verbosity=minimal' |179 passed, zero failed/skipped |
| Baseline npm test |118 passed in8 files |
| dotnet build OpsPilot.sln |Passed, zero warnings/errors |
| dotnet test OpsPilot.Api.Tests --logger 'console;verbosity=minimal' |Final198 passed, zero failed/skipped; real SQL LocalDB |
| npm test (supportpilot-client) |Final134 passed in9 files; existing isolated maxWorkers=1 |
| npm run build (supportpilot-client) |Passed, Vite7.3.7,68 modules |
| dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build |No model changes since last migration |
| dotnet ef database update --project OpsPilot.Api --no-build |No migration applied; OpsPilotDb already up to date |
| sqlcmd query of __EFMigrationsHistory in OpsPilotDb |Same six migrations confirmed; latest20261027141947_AddReleasesAndApprovals |
| dotnet list OpsPilot.Api package --vulnerable --include-transitive |No known vulnerable API packages from configured sources |
| npm audit |Zero vulnerabilities |
| ./scripts/Test-LocalAuthentication.ps1 |All previous module regressions plus dashboard live metrics/privacy/date/empty/readiness checks passed; restart recomputation passed |
| PowerShell Parser::ParseFile on scripts/*.ps1 |All helpers parse |
| New-source secret/token-storage pattern review |No matches for signing keys/bootstrap passwords/private keys/localStorage; no new credential/token mechanism |
| SQL smoke-database cleanup check |Zero remaining OpsPilot_AuthSmoke_ databases |
| Git status at extraction/project roots |Unavailable: no Git repository; no commit made |
| Full browser/accessibility/device walkthrough |Not executed |

EF commands used the existing integrated connection when needed: `-- --ConnectionStrings:OpsPilot 'Server=(localdb)\MSSQLLocalDB;Database=OpsPilotDb;Integrated Security=true;TrustServerCertificate=true'`. History query: `sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -d OpsPilotDb -Q 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId'`. SDK/npm checks used existing runtime/cache access. Outputs remain under ignored .test-artifacts. No test/build/smoke failure was observed in increment7. Earlier isolated login500 did not recur; its historical cause remains unproven and is not claimed fixed. No actual browser run or production load/deployment was performed.

DashboardTests adds19 cases using fixed UTC clock and actual SQL: exact module counts/status/Other/denominators, progress rounding, strict overdue/today/exclusive-end windows, Archived/task/terminal exclusions, Critical/Accepted risk semantics, current/historical approval rounds, shared readiness parity/Unicode whitespace, empty/search scope, three non-Admin privacy boundaries/Admin access, hidden totals/highlights/activity, invalid/anonymous requests, capped lists without capped totals, stable merged activity ordering, and bounded SQL roundtrips for1 versus29 matched projects. Production TimeProvider is system UTC; ApiFactory exposes optional test clock/interceptor. All179 previous cases remain.

DashboardPage.test.jsx adds16 cases: real service cards/denominators/UTC definitions/highlights, semantic chart tables/readable counts, controlled filter apply, scoped links/inclusive date mapping, clear attention factors, empty/loading/N/A progress,403/404/500 error/retry, refresh replacement, stale-response rejection, project-option retry, valid window bounds, logout retry and supported typed URL filter hydration. All118 prior frontend tests pass, including edited list screens and auth/project CRUD. Mocked component tests do not replace backend security/persistence verification.

Live Test-DashboardApi creates independent Active/Archived/private projects; Done/open/overdue/due-today/archived tasks; Critical and Resolved-High issues; unaccepted/Accepted Critical risks; Scheduled review/overdue commitment; and current/historical release approval rounds. The dashboard returns3 unarchived tasks,1Done/2open/1overdue/33.3%,2open issues/1Critical/2release blockers,2Critical risks with1unaccepted,1overdue action/upcoming review,2upcoming releases/2pending requests/1historical rejected round,2blocked release candidates/6failed checks and9scoped activity events. Non-Admins see2matched projects (one Archived); Admin sees the additional private project/event. Hidden project filters404, hidden history is absent, empty progress is null, anonymous401/window91 gives400. After API restart persisted task/readiness/activity metrics recompute unchanged; earlier project/task/issue/risk/governance/release/session/membership checks also pass. Temporary DB/process cleanup completed.

### Changed files

- API: `OpsPilot.Api/Controllers/DashboardController.cs`, `Models/DashboardFilter.cs`, `Services/ReleaseReadiness.cs`, `Controllers/ReleasesController.cs`, `Program.cs`.
- Client dashboard: `supportpilot-client/src/dashboard/DashboardPage.jsx`, `useDashboard.js`, `src/services/dashboardService.js`.
- Client navigation/filter hydration/styles: `src/services/listFilters.js`, `src/Root.jsx`, `src/App.jsx`, `src/App.css`, `src/tasks/TasksPage.jsx`, `src/records/RecordWorkspace.jsx`, `src/governance/GovernancePage.jsx`, `src/releases/ReleasesPage.jsx` under supportpilot-client.
- Tests: `OpsPilot.Api.Tests/DashboardTests.cs`, `ApiFactory.cs`; `supportpilot-client/src/dashboard/DashboardPage.test.jsx`.
- Live: `scripts/Test-DashboardApi.ps1`, `Test-LocalAuthentication.ps1`.
- Docs: `README.md`, `docs/DASHBOARD_METRICS.md`, `PROGRESS.md`, `API.md`, `DATABASE.md`, `TESTING.md`, `SECURITY.md`, `PROJECT_PLAN.md`.
- No EF entity/schema/migration/dependency manifest or lockfile changes were needed; DashboardFilter is a request DTO.

### Remaining work / stopping point

Project Health Dashboard is implemented and verified within DASHBOARD_METRICS.md. Stop after increment7. The original specification is not fully complete: pending/partial React learning topics remain in REACT_LEARNING_GUIDE.md, and final browser/end-to-end/accessibility/device verification remains outstanding. Existing auth/production limitations and the historical nonreproduced login500 caveat remain documented. No all-module CRUD audit source exists; activity explicitly uses only governance/release history. No forecasting/maturity score, historical analytics, cross-project approval permission, CI/deployment verification, notification/pagination feature, production benchmark or new module was added. Counts are current authorized operational data, bounded lists disclose their caps, and schema remains at the same six migrations.


## Increment 8 — scope before implementation (28 October 2026)

Inspected README/progress/React guide, actual React19/Vite routing/auth/hooks/forms/fragments/refs/dependencies, tests and server secret boundaries. No Git repository or AGENTS.md. Initial exact-topic audit is in REACT_TOPIC_AUDIT.md:4 complete,4 partial,6 missing. Implement focused protected learning demonstrations, route-local RTK checklist/navigation (no server/auth duplication), safe three-storage preferences, class/function composition/memoization/ref examples, lazy feature routes and runtime/debugging exercises. Preserve seven modules and backend security; only mark final topic completion after verification. Full browser/DevTools/final E2E execution remains a separate increment.

## Increment 8 — implemented and verified (28 October 2026)

Inspected actual source/config, role/membership/backend policies, React routes/hooks/forms/services, original topic guide, package manifest, tests and SQL setup before editing. Four topics were complete, four partial and six missing; initial table/scope was written before implementation in REACT_TOPIC_AUDIT.md and this document. All14 are now implemented and verified as detailed in that audit and REACT_LEARNING_GUIDE.md. Existing business functionality remains intact; no backend production file/schema/migration changed.

### Implementation and decisions

- Added protected `/learning`, navigation and fourteen exact topic selections. Controlled/uncontrolled forms have validation, semantic keyed fragments, separate reusable-hook state and safe DOM focus/select/forwarding refs.
- Isolated class/function render-prop providers/consumers and HOC targets; PureComponent and memo illustrate immutable changed props, stable identities and fresh-object comparison costs. No obsolete composition pattern was added to business forms.
- Added route-local Redux Toolkit/React-Redux store for shared lesson selection/practice flags only. This is client UI state with a concrete sibling-sharing purpose, not duplicate API/auth state. Store resets at unmount; DevTools enabled only in development.
- Added whitelisted non-sensitive density preferences across JS cookie/local/session storage, scoped removal, blocked-storage feedback and lifetime/security explanations. Never puts JWT/password/CSRF/user input into browser storage or Redux. HttpOnly auth and backend CSRF remain intact.
- Feature routes use lazy imports/Suspense behind ProtectedRoute, generic render/import error recovery and full reload for cached import rejection. Login/Projects stay eager. Eight separate feature chunks verified. No new charting/server dependencies.
- Added deterministic local render failure/reset and async status simulations plus practical Sources/Network/React Components/Profiler/Redux DevTools instructions. Simulations make no API calls and change no real session.

### Changed files (paths relative to OpsPilot)

Modified: README.md; docs/PROGRESS.md; docs/REACT_LEARNING_GUIDE.md; docs/TESTING.md; docs/SECURITY.md; docs/PROJECT_PLAN.md; supportpilot-client/package.json; supportpilot-client/package-lock.json; supportpilot-client/src/Root.jsx; supportpilot-client/src/App.jsx.

Added: docs/REACT_TOPIC_AUDIT.md; scripts/Test-FrontendBuild.ps1; supportpilot-client/src/FeatureRoute.jsx; supportpilot-client/src/FeatureRoute.test.jsx; supportpilot-client/src/learning/LearningPage.jsx; learningStore.js; learning.css; FormsAndRefs.jsx; CompositionExamples.jsx; MemoExamples.jsx; PracticeReadout.jsx; StorageExamples.jsx; DebugExamples.jsx; FormsComposition.test.jsx; MemoExamples.test.jsx; StorageExamples.test.jsx; Learning.test.jsx; environment.test.js (all latter names under src/learning).

No Git repository exists in this extraction: status/diff/commit verification unavailable; files were inspected directly and no Git repository was initialized. Generated dist/test artifacts are local verification outputs, not source changes.

### Commands and actual results

|Working directory|Command/check|Result|
|---|---|---|
|OpsPilot|Initial repository/Git/source/docs/test inspection|No .git/AGENTS.md; inspected existing implementation rather than recreating it|
|OpsPilot|Baseline dotnet build/test|198 backend passed|
|supportpilot-client|Baseline npm test|134 frontend passed|
|supportpilot-client|npm install @reduxjs/toolkit react-redux|Added10 dependency packages; package/lock updated; audit zero|
|supportpilot-client|First full npm test after implementation|184 passed/3 failed; memo render-observer mock instrumentation called destructured props without argument; corrected test wrapper, production rendering unchanged|
|supportpilot-client|npm test -- src/learning/MemoExamples.test.jsx|3 passed after correction|
|supportpilot-client|Final npm test|15 files,187 tests passed,0 failed;53 new cases|
|supportpilot-client|npm run build|Passed,90 modules; separate feature chunks incl learning42.20kB uncompressed; main279.91kB; CSS split|
|OpsPilot|dotnet build OpsPilot.sln|Passed,0 warnings/0 errors|
|OpsPilot|dotnet test OpsPilot.sln --no-build|198 passed,0 failed/0 skipped|
|supportpilot-client|npm audit|0 vulnerabilities|
|OpsPilot|dotnet list OpsPilot.Api package --vulnerable --include-transitive|No known vulnerable API packages from configured sources|
|OpsPilot|dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build|Initial attempt without connection failed as designed; rerun with documented local ConnectionStrings__OpsPilot: no pending changes|
|OpsPilot|dotnet ef database update --project OpsPilot.Api --no-build|With documented LocalDB connection: no migrations applied, OpsPilotDb already current (same six migrations)|
|OpsPilot|./scripts/Test-LocalAuthentication.ps1|Passed disposable SQL bootstrap/migrations, anonymous/auth/roles/logout/CSRF, projects/tasks/membership/issues/risks/governance/releases/dashboard regression; API restart persistence passed; cleanup completed|
|OpsPilot|./scripts/Test-FrontendBuild.ps1|Passed9 SPA HTTP shells and8 separate JS feature chunks, preview stopped; static HTTP/build smoke only|

Frontend tests cover all topic selections, controlled/uncontrolled validation/reset and independent state, ref lifecycle/focus, fragment DOM, four composition variants, stable/fresh immutable memo props, Redux reducer/sibling/remount behavior, public env filtering, storage whitelist/error/clear/security attributes, deterministic debugging failures, and lazy loading/auth-before-mount/error recovery. Existing business frontend/backend tests retain regression coverage. Manual source/config review confirms only dedicated non-sensitive preferences use browser storage; no secrets or production credentials added. Since no Git repository exists, cannot claim a committed-secret scan.

### Stopping point

Increment8 only is complete. The final audit marks topics complete based on implemented source, passing automated behavior and authored reproducible exercises. Manual DevTools/Profiler exercises, full browser/accessibility/device walkthrough and final end-to-end acceptance are **not performed** and are the next separate increment. Existing production hardening/integration limitations remain documented. Do not declare the entire original application complete.

# Increment 9 — verification plan (28 October 2026)

Inspected README, PROGRESS, topic audit/guide, original handoff specification, scripts, routes, authentication, configuration and source. No Git repository exists; git status reports fatal, no AGENTS.md. Current implementation is React19/Vite7, .NET10/SQL LocalDB. In-app Chromium browser automation is available. Existing frontend on localhost5173; no API listener initially (login session-check connection message). Start isolated browser API on5080 against uniquely named OpsPilot_BrowserSmoke database; preserve OpsPilotDb and existing frontend process. Generated credentials are disposable and local-only. No broad architecture work.

Plan: real UI authentication/provisioning and business/module walkthrough, four-role checks, learning examples and keyboard/responsive/console review; existing direct API adversarial and all-module/restart scripts; fresh builds/full suites/audits/model/currentDB checks. Record exact browser/API evidence separately, all failures and unresolved original-spec/production gaps. DevTools extension/profiler capability must be verified before claiming those exercises complete. Completion cannot be inferred from test totals. Detailed final coverage/defects/readiness will be recorded in docs/RELEASE_READINESS.md.

## Increment 9 — browser and final verification results (28 October 2026)

Current decision: **HOLD — original-spec completion / unconditional release readiness not declared.** See RELEASE_READINESS.md for actual browser matrix, feature inventory, original-spec reconciliation, defect reproductions/severity/status, pending manual checks and startup instructions. Browser automation was available and used; no static HTTP test is presented as browser evidence.

### Confirmed minimal fixes

D9-01: App.css mobile rule hid Dashboard/Governance/Releases/Learning with no alternate menu. Removed inactive-link hiding and added wrapping44px mobile navigation. App.test.jsx now checks all eight module destinations; real default699px/390px/1440px checks verified reachability (CSS behavior was tested in the browser, not inferred from jsdom).

D9-02: DebugExamples used the next selected status to announce an older completed simulation. Store executed status with message; Learning.test.jsx now verifies500 remains an alert when200 is selected until rerun. Browser reproduced/rechecked. No backend production changes, schema/migration/dependency changes or auth/security bypasses.

Added opt-in `-LogoutCycles 0..10` to Test-LocalAuthentication.ps1 (default0, existing behavior retained). Repeated generated-account login/logout/replay-denial checks run only against the script's disposable database; credentials/tokens stay in memory. This is diagnostic coverage, not a retry masking failures.

### Commands / actual results

|Command or action|Result|
|---|---|
|Repository/docs/original handoff/source/scripts/config inspection; git status --short|No Git repository/AGENTS.md. Original dates/project-list pagination/search and other deferred requirements reconciled explicitly; no assumed full completion.|
|Environment/listener/tool discovery|Existing Vite5173; API5080 initially absent. In-app browser available; native apps disabled; no Sources/React DevTools extension capability advertised.|
|Initial dotnet build OpsPilot.sln; dotnet test OpsPilot.sln --no-build|Build0 warnings/errors;198 passed|
|Initial npm run build; npm test|Build passed;187 passed before fixes|
|npm test -- src/App.test.jsx src/learning/Learning.test.jsx|28 passed, including both regressions|
|Final npm run build; npm test|Build passed90 modules, split feature chunks;189 tests/15 files passed,0 failed|
|Final dotnet build OpsPilot.sln; dotnet test OpsPilot.sln --no-build|Build0 warnings/errors;198 passed,0 skipped/failed|
|npm audit|0 vulnerabilities|
|dotnet list OpsPilot.Api package --vulnerable --include-transitive|No known vulnerable API packages from configured sources|
|EF has-pending-model-changes and database update with documented LocalDB connection|No pending change; OpsPilotDb already current, no migration applied|
|Clean disposable browser DB EF update/provision/generated role accounts|All6 migrations applied; existing OpsPilotDb untouched; Tester created in real Admin UI|
|Existing task/issues-risks/governance/releases/dashboard scripts against browser DB|All passed four-role/CSRF/membership/scoring/workflow/history/readiness checks; realistic data seeded for scoped browser reads|
|Real browser walkthrough|UI login/invalid/logout/after-logout, Tester admin denial, scoped projects, project CRUD/archive, task assignment/edit/filter/archive/date, linked issue + Developer resolution, risk score/update, full governance, release rejection/revision/two independent approvals/final independent recorder, dashboard filters/hidden404/empty, all14 learning discovery/examples, keyboard and responsive views. Exact limits in RELEASE_READINESS.md|
|Real expired-session response|SQL expired only disposable Developer session records; dashboard retry401 cleared UI and redirected with session-ended notice (not a15-minute timer wait)|
|Owned browser API stop/restart|Intentional proxy500 removed stale dashboard metrics and offered Retry; same DB/key restart restored metrics/session and browser-created Released record/rounds/history persisted|
|First ./scripts/Test-LocalAuthentication.ps1|FAILED: workflows and restart assertions passed; logout expected204 received500; SQL revocation UPDATE timeout36,573ms, SqlException-2, AuthController.Logout:55, total40.3s. Cleanup still completed. Logs retained.|
|Ten controlled login/logout/replay cycles after other suites finished|Passed79–302ms per full cycle. Cookie HttpOnly/path/api, no-store and direct missing-CSRF write400 also verified. Does not close timeout root cause.|
|./scripts/Test-FrontendBuild.ps1|Passed9 route shells +8 feature chunks over HTTP; hidden preview stopped; static-only check|
|PowerShell parser + source/config targeted review|Updated smoke script parses; no private-key block/generated browser credential found in source/docs/scripts; no Git committed-secret scan possible|

Current environment: Windows/PowerShell7, .NET SDK10.0.303, Node22.14.0/npm10.9.2, React19.1.1/Vite7.3.7, SQL LocalDB. Generated browser credentials/database/owned API were cleaned, browser signed out and viewport reset. Original frontend process left running; start existing configured API as documented to use real accounts.

### Remaining gates

D9-03 authentication SQL logout timeout is OPEN and release-blocking for unconditional reliability sign-off. Ten successful repetitions do not explain it. Capture SQL waits/locks/host CPU/disk during controlled reproduction; no automatic auth retries/timeout inflation added. Earlier increment6 isolated login500 remains unestablished, not assumed to share this cause. Browser-tool timeouts recovered with current state checks and no blind approval replay; native date fill required keyboard change to produce React events and persisted afterward (tool interaction, not established app defect).

Full original-spec completion also requires resolving/accepting the documented project dates/list search/filter/sort/pagination gap, evidence upload/async Redux interpretation and other deployment limitations. Manual Sources/React/Redux DevTools profiling and browser chunk-error injection remain pending because the selected browser lacks those tools; guide contains precise steps. Remaining browser role variants, cross-browser/device/accessibility/production HTTPS/load checks are explicitly pending, not passed by inference from automated tests.

Changed source/tests: supportpilot-client/src/App.css; src/App.test.jsx; src/learning/DebugExamples.jsx; src/learning/Learning.test.jsx. Changed verification script: scripts/Test-LocalAuthentication.ps1. Documentation: README.md; docs/PROGRESS.md; docs/RELEASE_READINESS.md(new); docs/TESTING.md; docs/REACT_TOPIC_AUDIT.md; docs/REACT_LEARNING_GUIDE.md; docs/SECURITY.md; docs/PROJECT_PLAN.md. Other generated logs/screenshots/helpers are ignored local .test-artifacts evidence. No business API/schema/dependency changes.


### Sequential final API rerun and final decision

`./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10` executed after browser API shutdown and other suites finished: **PASSED**, all6 fresh migrations, projects/tasks/issues/risks/governance/releases/dashboard/auth/CSRF/four-role membership regressions, all restart-persistence checks, base logout/replay denial and10 extra login/logout/replay cycles (98–203ms). Disposable DB/API cleanup completed. Evidence: .test-artifacts/increment9-api-sequential.log. The earlier full run remains a failure in the record; D9-03 and legacy login500 are **not resolved** by this pass.

Final readiness **HOLD**. Executed tests/builds/audits/migrations/live rerun pass; confirmed UI defects fixed. Outstanding reliability investigation, original-spec gaps and unavailable manual DevTools/remaining acceptance checks prevent full application or production-release completion. RELEASE_READINESS.md contains the final coverage/limitation matrix and handoff steps.

## Release hold remediation — scope before changes (28 October 2026)

Inspected current release report/progress, original timeout logs, AuthController/AuthService/model/config, test factory and SQL smoke scripts. Git remains absent. Current logout revokes a primary-key session row before deleting its cookie; sign-in cleans expired sessions using an expiry index. No arbitrary timeout/retry is configured. Preserved log proves command timeout36,573ms/SQL-2 but has no wait/blocker/host telemetry; reads immediately before it took0–1ms. Cannot attribute it to locking/host load/indexing from these logs alone.

Plan: add read-only scoped SQL diagnostic capture, run quiet and realistic concurrent smoke/test workloads, inspect query/index/waits and retain evidence. Add a focused injected-command-failure integration regression to prove failure cannot claim successful revocation/delete cookie or silently retry. This is a security regression, not a purported root-cause fix. No production auth/schema refactor unless reproduction provides evidence. Complete remaining supported browser-role checks and rerun builds/full suites/audits/migrations/authorization/restart; explicitly retain unavailable tooling and original missing project date/list features as acceptance gaps. Final status stays HOLD if cause or required checks remain unresolved.

## Release hold remediation — findings and final verification (28 October 2026)

**Status HOLD. Historical logout SQL timeout root cause remains unknown; no production fix claimed.** Inspected both release documents, preserved logs, actual authentication/session/index/migration/test setup and LocalDB configuration before changes. New detailed investigation: AUTH_TIMEOUT_INVESTIGATION.md. Existing9 results remain historical evidence; latest totals199 backend/189 frontend.

### Evidence and investigation

Original failure: logout POST500, SqlException-2, revocation ExecuteUpdate36,573ms, command limit30s, request40,330.6ms. Immediately preceding auth reads0–1ms; preceding CSRF overall7,097.5ms despite short SQL. Historical logs contain no wait/blocker/resource trace. Current server-wide waits cannot establish the earlier cause. SqlClient command timeout is established; locking/IO/client/server scheduling cause is not.

SQL LocalDB2019 Express15.0.4382.1; OpsPilotDb snapshot-read flag enabled. Disposable AuthSessions has clustered Id primary key and expiry/user indexes. Estimated literal-equivalent SHOWPLAN compiled without executing UPDATE (Clustered Index Update); no historic actual parameterized plan available. No evidence justifying new indexes, timeout changes, exception swallowing or retry. Source revokes before deleting cookie and immediate role/session validation remains intact.

Reproduction: three quiet full smoke runs +three planned full smoke runs with ten extra logout cycles under concurrent backend/frontend regressions and isolated browser API startup. All6 passed;14 logged post-restart revocation updates per run,84 total, maxima2/3/3ms (quiet) and4/3/4ms (concurrent); no failed DB commands in retained logs. This narrows observations but does not resolve the intermittent incident or older login500.

Read-only metadata collector250ms sleep: corrected quiet169 samples/44.9s,max sampled request9ms,no positive blockers; concurrent552 samples/149.8s,170 request observations,74 positive-blocker observations in non-session work in separate AuthTests DBs,max4,780ms; one short AuthSessions-mentioned batch18ms. Max runnable SQL tasks7,pending disk IO1; collector max74/59ms. No association with logout failure. Sampling misses short operations; no failed event recurred. Aggregated CPU/working sets and wait/IO metadata retained; no SQL text/parameters/identities/JWT values exported.

Initial collector10s validation succeeded, but enlarged quiet payload exposed SQL FOR JSON chunking with ExecuteScalar; collector corrected to concatenate rows and quiet/concurrent captures rerun with payloads up to4,111 chars. That instrumentation failure is not an authentication root cause. Initial parameterized SHOWPLAN scalar attempt yielded no plan; subsequent literal-equivalent reader plan compiled only. One ad hoc log-summary range expression failed; corrected regex produced70 revocation observations. No failed diagnostic attempt counted as a passed app check.

### Changes

Added scripts/Watch-AuthenticationSql.ps1 and OpsPilot.Api.Tests/AuthenticationFailureTests.cs. The test injects a command TimeoutException and asserts500/no Set-Cookie deletion/no leaked message/no internal retry; failed logout cannot claim success, original session/replay remain active until an explicit successful retry revokes both. This guards security behavior; it is **not** the historic SqlException reproduction or its fix. No production auth/business/frontend/schema/dependency changes. Documentation updated: RELEASE_READINESS.md, PROGRESS.md, new AUTH_TIMEOUT_INVESTIGATION.md, README.md, TESTING.md and SECURITY.md.

### Commands / results actually executed

|Command/check|Result|
|---|---|
|Git/source/docs/config/log inspection|No Git repository; preserve extracted workspace. No AGENTS.md. Inspected actual SQL-backed ApiFactory (not SQLite), session schema/policies and logging|
|LocalDB read-only version/isolation/index/permission/wait queries|Metadata captured, owner has diagnostic permission. ExistingOpsPilotDb read only aside from documented EF current check|
|dotnet test OpsPilot.sln --filter FullyQualifiedName~AuthenticationFailureTests|1 passed|
|dotnet build OpsPilot.sln; dotnet test OpsPilot.sln --no-build|Build0 warnings/errors;199 passed0 failed/skipped,48s test run|
|npm run build; npm test|Build90 modules/split chunks passed;189 passed15 files,195.70s under concurrent load|
|npm audit|0 vulnerabilities|
|dotnet list OpsPilot.sln package --vulnerable --include-transitive|No known vulnerable API or test project dependencies|
|EF pending-model check; database update, --project OpsPilot.Api --no-build, documented LocalDB connection|No pending change; OpsPilotDb already current, no migrations applied|
|Test-LocalAuthentication.ps1 -LogoutCycles10 x6|All passed, each fresh6 migrations, four-role security/CSRF/member/API regressions, all modules/release readiness and approval/history, restart persistence, base logout/replay +10 extra cycles. No per-request automatic retry|
|Watch-AuthenticationSql.ps1 validation/corrected quiet/concurrent|Completed10/45/150s after chunking correction; artifacts and limits above|
|Test-FrontendBuild.ps1|Passed9 route shells/8 feature chunks over HTTP; hidden preview stopped|
|Browser targeted acceptance|Tester Ready for Test→Testing→Done/notes with content/assignment/priority disabled; issue Resolved→Closed with notes and Include closed filtering; PM create/edit/archive project and Admin-route denial. API restart same DB/key preserved archived project, Done task and Closed issue/notes/session. Console current capture no warnings/errors. No complete broad9 browser rerun claimed|
|Browser capabilities/source acceptance inventory|No Sources/React/Redux DevTools/request-blocking capability, native apps disabled: manual exercises PENDING. Original project dates/list features confirmed absent model/API/UI: FAIL/missing, not passed|

Evidence under ignored .test-artifacts/: remediation-backend.log, remediation-frontend.log; remediation-api-quiet/quiet-monitored/concurrent1..3 logs and server copies; sql-validation/quiet-corrected/concurrent JSONL; remediation-diagnostics-summary.json; remediation-logout-estimated-plan.xml; remediation-tester.jpg, remediation-pm.jpg, remediation-persistence.jpg. Historical increment9-failure-api.log/error logs preserved. All new disposable browser accounts/database/owned API and credential file cleaned; existing frontend process and OpsPilotDb/key/accounts preserved.

### Remaining gates / stopping point

HOLD until the historical SQL logout/login reliability cause is established and justified remediation verified. More successful runs alone do not close it. Existing original project date/list feature gaps require scoped implementation or explicit acceptance of revised requirements. Manual Sources/Components/Profiler/Redux tooling and browser chunk-failure injection remain pending with guide instructions; target-device/cross-browser/assistive/production HTTPS/proxy/backup/load/identity review remain unverified. The previously pending Tester/PM browser variants are now complete for tested flows. No application or release-completion claim.



Final capture addendum: a sixth full smoke passed (third quiet; three concurrent),14 additional revocations,max3ms,now84 total. Corrected90s quiet collector covered the logout phase:UTC06:57:11.522–06:58:41.376 vs smoke06:57:08.740–06:57:45.489.340 samples,13 request observations,max32ms,0 positive blockers,0 AuthSessions batches sampled,max collection97ms. First3s startup predated observer;250ms interval misses short session updates. Earlier45s quiet capture missed its logout tail and150s concurrent capture ended18s before third run completed; those are partial windows, not full traces. Dedicated completed capture addresses quiet logout coverage without claiming historical causation. Files/summary in AUTH_TIMEOUT_INVESTIGATION.md. Root cause remains unknown, final HOLD unchanged.

## SQL authentication configuration follow-up

User requested SQL Server authentication and will supply the connection string. Existing EF provider already supports SQL login authentication. Added docs/SQL_SERVER_AUTHENTICATION.md with local user-secrets path, SQL login template, environment precedence and restart/migration instructions. Changed Initialize-Development.ps1 to resolve an explicit parameter/environment or existing user-secrets connection, and fail before prompting/provisioning when absent; removed implicit LocalDB default to avoid migrating/provisioning the wrong target. README updated. No production API/schema/security policy changes, credentials added, or new server connection attempted. The previously launched process still uses its inherited LocalDB connection until restarted. Existing disposable tests retain explicit isolated LocalDB connections. Validation: PowerShell parser check; live SQL-auth check pending user configuration. Release HOLD unchanged.

## Appsettings connection configuration — user-requested simplification

User explicitly requested connection placement in appsettings.json and manual migrations, without setup scripts. Added ConnectionStrings:OpsPilot SQL-authentication placeholder to OpsPilot.Api/appsettings.json; Program.cs explicitly reads it into the SQL Server context configuration. DesignTimeDbContextFactory resolves the API appsettings file from either solution or API working directory for manual EF use. Updated SQL_SERVER_AUTHENTICATION.md/README to make direct appsettings editing the current approach. No real credentials supplied, database connection attempted, or migrations run. Normal environment/user-secrets configuration precedence remains; the previously running process retains its inherited LocalDB override until restarted. Existing JWT/security behavior and HOLD unchanged. Validation: compile only; SQL login verification pending supplied connection.

## Workspace and dashboard UI consistency — 2026-10-29

User screenshots showed a standalone dashboard header and unstyled native buttons/inputs alongside the styled Projects workspace. Extracted the existing Projects navigation into src/components/WorkspaceSidebar.jsx and reused it on DashboardPage.jsx, with active-page indicators and the existing Projects section jump preserved. Added shared control styling, keyboard focus outlines, compact metric explanations, dashboard card/table typography, responsive filters and sidebar scrolling in src/App.css. Dashboard retains its existing metrics, filters, error/loading states and logout handling; no API, database or authorization changes. Changed App.jsx, dashboard/DashboardPage.jsx, App.css and the shared sidebar component. Verification commands: npm.cmd test -- --reporter=dot; npm.cmd run build. Initial regression run: 188/189 passed, finding the changed Projects anchor; restored its previous behavior before rerun. Initial and final builds passed. Direct visual inspection in the user's Edge window was unavailable because computer-use access was denied; desktop/mobile browser appearance still requires confirmation. Release HOLD is unchanged.
Final UI regression rerun: all 189 frontend tests passed across 15 files (91.88s); final Vite production build passed (91 modules). Visual browser verification remains pending because Edge access was denied.

## Persistent workspace navigation fix — 2026-10-29

User reported full-page reloads on menu clicks and missing sidebar outside Projects/Dashboard. Root cause: plain anchor navigation and sidebar instances owned by only two pages. Added components/WorkspaceLayout.jsx as the persistent protected parent route in Root.jsx, containing one WorkspaceSidebar and an Outlet for every workspace module, membership and admin provisioning. Removed page-owned sidebar wrappers from App.jsx and dashboard/DashboardPage.jsx. Converted internal anchors to React Router Links in the sidebar, Projects, Dashboard drill-downs, Tasks, ProjectMembers, RecordWorkspace, Governance, Releases and Learning. Sidebar active/aria-current state follows the router location; membership routes highlight Projects. App.css now sizes all pages within the shared responsive content area. FeatureRoute resets page state on pathname/search changes so same-page filtered dashboard links hydrate their new scope. AuthProvider and backend security behavior remain unchanged; login remains outside the protected layout and Admin-only routes retain their restrictions.

Updated standalone component tests with MemoryRouter. Moved menu coverage from the Projects-only test to components/WorkspaceLayout.test.jsx, verifying all eight menu destinations, intercepted client navigation, exactly one active link and the same retained navigation DOM element, plus membership/admin layout coverage. FeatureRoute.test.jsx verifies query-only navigation resets initial filters. Executed npm.cmd test -- --reporter=dot: 191/191 passed, 16 files, 95.37s. Additional final targeted FeatureRoute/WorkspaceLayout run: 9/9 passed. npm.cmd run build: passed, 92 modules, final 2.79s. No backend/schema changes; backend tests not rerun for this frontend-only fix. Live visual walkthrough not performed; prior Edge computer-use access was denied. Release HOLD unchanged.

## Navigation presentation and cross-module alignment — 2026-10-29

Reviewed all React workspace screens after the user's screenshot showed redundant back arrows/page menus and uneven sidebar labels. Replaced sidebar text glyphs/missing icons with one consistently sized, decorative inline SVG per destination (Dashboard, Projects, Tasks, Issues, Risks, Governance, Releases, React learning); labels now share the same text column. Removed the old back-to-Projects arrows from Tasks, Issues/Risks, Governance, Releases, Learning, membership and user provisioning, and removed redundant per-page module menus. Removed the decorative arrow from project submission. Retained contextual record links and client-side routing. Standardized module header eyebrows, subtitle sizes, action alignment, filter grid/input heights, checkbox layout, panel spacing, link affordances and responsive two-column/single-column layouts in App.css. Existing permissions, API calls, forms and security behavior are preserved. Expanded WorkspaceLayout regression assertions to require an accessible-hidden SVG in each menu destination.

Files: components/WorkspaceSidebar.jsx, App.css, App.jsx, tasks/TasksPage.jsx, tasks/ProjectMembers.jsx, records/RecordWorkspace.jsx, governance/GovernancePage.jsx, releases/ReleasesPage.jsx, learning/LearningPage.jsx, auth/UserProvisioning.jsx, components/WorkspaceLayout.test.jsx. Source scan found no remaining old back-to-Projects arrows, duplicate Project operations nav blocks or plain anchor elements in React source. npm.cmd run build passed (92 modules, 2.00s). Complete frontend test run results recorded below. Live authenticated desktop/mobile visual verification remains pending: prior Edge computer-use access was denied. This review addresses frontend consistency; it does not claim all application/release acceptance checks or backend defects are resolved. Release HOLD remains unchanged.
Final verification: npm.cmd test -- --reporter=dot passed all 191 tests across 16 files (84.28s). No backend tests or live authenticated browser walkthrough were executed for this frontend-only presentation change.

## Navigation and usability review — 2026-11-19

Reviewed routing/layout, navigation source, authentication redirects, API error handling, project/task hooks and stale-request guards, learning-topic source, current README and release blockers. This extracted workspace has no Git repository or AGENTS.md. Found a concrete sign-in return bug: only Projects/Admin destinations were accepted, and the signed-in Login render also forced Projects. Added auth/returnPath.js to allow only known in-app destinations; Login.jsx now restores each supported page and its query/fragment, while ProtectedRoute.jsx retains the complete requested route. External/malformed destinations fall back to Projects. This changes no backend permission checks.

Added components/RouteContent.jsx within the lazy Suspense boundary: after the actual page commits it updates the browser title, focuses its h1 without scrolling first, and resets page scroll. WorkspaceLayout.jsx supplies a keyboard skip-to-content link and focusable content target. App.css preserves the shared responsive layout through the new wrapper and provides a short fade with prefers-reduced-motion support. Sidebar and AuthProvider remain mounted on client navigation. The source review found no internal plain-anchor page navigation: the only anchor is the same-document skip link; the only explicit reload is the deliberate failed-chunk recovery button, never a sidebar operation. Existing WorkspaceLayout tests verify default browser navigation is prevented for every sidebar destination and that the same navigation DOM element persists.

Regression tests: auth/Auth.test.jsx covers sign-in return to /learning with query and fragment; auth/returnPath.test.js covers all supported paths and rejection of external/unknown paths; FeatureRoute.test.jsx covers loaded-page focus/title/scroll plus existing lazy-loading, query navigation and auth checks. Changed production files: auth/Login.jsx, auth/ProtectedRoute.jsx, auth/returnPath.js, components/RouteContent.jsx, components/WorkspaceLayout.jsx, FeatureRoute.jsx, App.css. No dependencies, database schema, production credentials or backend code changed.

Executed results:
- npm.cmd test -- --reporter=dot: 195 passed, 17 files, 115.63s.
- npm.cmd run build: passed, 94 modules, 4.45s.
- npm.cmd audit --audit-level=low: 0 vulnerabilities.
- dotnet test OpsPilot.sln --no-restore: API/test projects built; 199 passed, 0 failed/skipped, test duration 29s. Tests use isolated GUID-named LocalDB databases, not the configured application database; migration tests are included.
- dotnet list OpsPilot.Api package --vulnerable --include-transitive: no vulnerable packages reported.
- Started npm.cmd run dev and dotnet run --no-build --project OpsPilot.Api. Initial sandbox HTTP probes could not reach localhost; permitted unsandboxed probes verified frontend HTTP200 and anonymous projects/dashboard HTTP401. No authenticated business data was created or changed.

Limitations: this is source/automated review and live HTTP verification, not a fresh authenticated visual browser walkthrough, production migration or restart-persistence run. No claim that every app bug has been found. Historical intermittent logout SQL timeout root cause remains unknown; original project date/list features and required manual DevTools/profiling/acceptance gates remain open in RELEASE_READINESS.md. Release HOLD remains unchanged.

## Button and link alignment — 2026-11-19

Reviewed action placement in Projects, Tasks, membership, governance and release detail/forms plus shared filter/account controls. Added explicit wrapping action groups for project save/cancel, task save/archive, membership edit/remove, governance action save/cancel and release approval/state operations. Destructive delete/remove/archive/reject/cancel operations now have a separate danger style; project membership navigation uses an actual router Link styled as a secondary action. Shared CSS standardizes control height, gaps, form-action alignment, row wrapping and responsive widths without changing button semantics, handlers, labels, disabled permissions or backend security. Primary buttons no longer carry their old top margin inside an action group. Existing standalone form actions align to the start on desktop and stretch on narrow screens. Changes: App.css, App.jsx, tasks/TasksPage.jsx, tasks/ProjectMembers.jsx, governance/GovernancePage.jsx, releases/ReleasesPage.jsx. No API, schema or dependency changes.

Executed npm.cmd run build: passed (94 modules, 3.74s). Full frontend suite result follows. No new live authenticated browser/visual walkthrough was performed, so pixel-level desktop/mobile appearance remains unverified. Existing release HOLD and prior acceptance gaps remain unchanged.
Verification addendum: initial full suite failed 32 tests in the governance/release screens (163 passed) because a Windows-default text decode during the edit garbled Unicode separators and ellipses. Restored those edited files with explicit UTF-8, and corrected the same pre-existing label encoding issue in FeatureRoute.jsx, auth/Login.jsx and auth/ProtectedRoute.jsx. A scan of all JS/JSX/CSS source now finds no such mojibake patterns. A mistaken npm invocation from the extraction root failed with missing package.json and was rerun from supportpilot-client. Final production build passed (94 modules, 3.60s); the corrected full suite result follows.
Corrected full-suite result: 194/195 passed; one Learning topic8 test hit its existing5000ms test timeout in a233.90s run. No timeout settings changed. Isolated Learning.test.jsx rerun passed all24 tests in6.14s, including topic8. Final full-suite rerun result follows; this distinguishes the executed failure from successful checks.
Final full frontend regression rerun: all195 tests passed across17 files in110.48s. Final production build passed. No backend code/schema changed or backend tests rerun for this presentation-only follow-up. Visual desktop/mobile browser confirmation remains pending.

## Stationary workspace headers and content scrolling — 2026-11-26

User requested that the document/header/sidebar remain stationary while only page content scrolls. Reviewed each workspace screen and split its page-level header from a named, keyboard-focusable page-scroll region: Projects, Dashboard, Tasks, Issues/Risks, Governance, Releases, Learning, membership and user administration. App.css now uses a viewport-height grid shell, a non-scrolling main/header flex layout and one overflow-auto content region with min-height:0, stable scrollbar gutter and contained overscroll. Login remains a separate normally scrollable screen. Error/access-denied cards retain bounded scrolling rather than clipping on small screens. Sidebar brand/footer remain stationary; long navigation can scroll independently for accessibility. Mobile uses a compact horizontal navigation strip; short landscape screens omit the brand so content remains reachable. No database/API/security changes.

RouteContent.jsx resets the actual page content scroller, retaining heading focus/title behavior; falls back to document scroll only for pages without that region. Skip-to-content now points directly to the content region. FeatureRoute.test.jsx adds regression coverage proving the content scroller resets without calling window.scrollTo. Existing CRUD/auth/role/loading/error tests are rerun. Changed App.css, App.jsx, dashboard/DashboardPage.jsx, tasks/TasksPage.jsx, tasks/ProjectMembers.jsx, records/RecordWorkspace.jsx, governance/GovernancePage.jsx, releases/ReleasesPage.jsx, learning/LearningPage.jsx, auth/UserProvisioning.jsx, components/WorkspaceLayout.jsx, components/RouteContent.jsx and FeatureRoute.test.jsx. Explicit UTF-8 was preserved.

Targeted route tests: 9/9 passed (8.86s), covering lazy route/focus/query changes and content scroll reset. Builds passed; final result and full-suite result follow. One CSS append initially targeted the wrong working-directory-relative path and was reapplied correctly before final build. A fresh authenticated visual browser walkthrough at desktop/mobile/zoom sizes was not performed, so actual pixel geometry, touch/keyboard scroll and browser sizing are not claimed verified by jsdom. No claim of complete production readiness; release HOLD and prior documented blockers remain unchanged.
Final checks: full frontend suite passed196/196 tests across17 files (137.71s); final Vite production build passed94 modules (3.79s). Backend tests were not rerun for this layout-only change; browser/device geometry acceptance remains pending.
