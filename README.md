# OpsPilot

React 19 + Vite, ASP.NET Core 10, Identity/JWT cookies, EF Core and SQL Server.

Increment 9 executes real browser and final technical verification, fixes two UI defects, and records a HOLD release decision. All seven business modules and the 14-topic learning workspace remain implemented. See docs/RELEASE_READINESS.md for executed coverage, unresolved authentication SQL timeout, original-spec gaps and remaining sign-off checks.

## Setup / upgrade

Prerequisites: .NET10 SDK, Node22/npm and your SQL Server instance.

Edit `ConnectionStrings:OpsPilot` in `OpsPilot.Api/appsettings.json` with your SQL Server name, database, SQL login and password. `Program.cs` passes this configuration to `UseSqlServer`. See [SQL_SERVER_AUTHENTICATION.md](docs/SQL_SERVER_AUTHENTICATION.md) for the template.

Manage migrations manually with your preferred EF tooling. No setup script or automatic migration runs at application startup. Keep existing data/accounts when upgrading; changing the connection does not copy LocalDB data to another server. The separate JWT signing-key configuration remains required for authentication.

Restart the API after configuration changes. Environment/user-secrets overrides retain ASP.NET configuration precedence; the earlier background API inherited an explicit LocalDB connection and must be replaced by a fresh process to use your appsettings connection.

## Run

```powershell
# Terminal 1, from OpsPilot
dotnet run --project OpsPilot.Api
```

```powershell
# Terminal 2
cd supportpilot-client
npm ci
npm run dev
```

Open http://localhost:5173 and sign in. On Projects, Admins can use **Create user** and each project's **Members** link. Choose an existing user to add/update membership. Management membership is available only to a global Project Manager. Project Managers automatically receive management membership on projects they create.

Open **Tasks** to filter by project, assignee (including self/unassigned), status, priority and archived state. **New task** is available for manageable active projects. **View details** loads the current record and its server-calculated edit permissions. Create/edit forms validate required title, lengths, enum choices and dates; assignments come from eligible project members. **Archive task** soft-archives it. On 409, the UI keeps the draft; **Reload task** explicitly discards the draft and loads the latest version before retrying.

## Authorization matrix

| Actor | Read projects/tasks | Project/task management | Specialized task changes | Membership |
|---|---|---|---|---|
| Admin | All | All, subject to archive/concurrency rules | All | Grant/revoke, directory access |
| Project Manager with CanManage membership | That project | Create/edit/archive tasks; edit/archive/delete project | All task fields | Read roster |
| Project Manager with ordinary membership | That project | May create a separate new project; no management of this one | None | Read roster |
| Developer member | That project | None | Own assigned task content and development transitions | Read roster |
| Tester member | That project | None | Testing notes and testing transitions | Read roster |
| Nonmember, non-Admin | No | No | No | No |

Developers: To Do -> In Progress; In Progress -> To Do / Ready for Test; Ready for Test -> In Progress. Testers: Ready for Test -> Testing; Testing -> Done / In Progress. Keeping current status is allowed. Developers cannot change assignment, due date, priority or testing notes; Testers cannot change content, assignment, date or priority. Admin/managing PM may choose any valid status.

All assignments require an unlocked, recognized-role member of the same project. A task cannot move to another project. Archived tasks and tasks under archived projects are read-only. Reassign or archive a user's unarchived tasks before removing their membership. Existing project deletion still cascades to tasks/membership; there is no separate task hard-delete endpoint. See [the full policy](docs/MEMBERSHIP_POLICY.md).

Backend queries and actions enforce every rule. Lists are scoped; inaccessible or missing resource IDs return 404. Global role gates and forbidden field/status changes return 403. Task edit/archive requires the current SQL rowversion and returns 409 on conflicts; authorization still takes precedence when access has been removed.

## Authentication / configuration

JWTs expire after 15 minutes and live in an HttpOnly, SameSite Strict cookie. No token is returned to JavaScript or stored in localStorage/sessionStorage. Production cookies require Secure/HTTPS; localhost HTTP is a Development exception. All unsafe controller requests, including login/logout, require antiforgery cookie/header validation. Logout revokes the SQL session. There are no refresh tokens: sign in again after expiry.

Vite uses `VITE_API_BASE_URL=/api` and proxies to localhost:5080. Production needs an `/api` reverse proxy and SPA fallback to index.html. Preserve a stable random base64 `Jwt__SigningKey` (32+ random bytes) in a deployment secret store with `ConnectionStrings__OpsPilot`. Production defaults to same-origin browser access; any same-site cross-origin deployment needs explicit credentialed CORS origins. Cross-site cookie deployment, trusted proxy forwarding and shared Data Protection keys need deployment-specific configuration. See [SECURITY.md](docs/SECURITY.md).

## Verify

```powershell
# From OpsPilot
dotnet build OpsPilot.sln
dotnet test OpsPilot.Api.Tests
dotnet ef migrations has-pending-model-changes --project OpsPilot.Api
./scripts/Test-Api.ps1                  # running API; Admin/PM credentials prompted
./scripts/Test-LocalAuthentication.ps1  # self-contained all-module/auth/restart smoke on 5088
dotnet list OpsPilot.Api package --vulnerable --include-transitive
cd supportpilot-client
npm test
npm run build
npm audit
```

Backend tests use actual SQL LocalDB, uniquely named disposable databases and random credentials. They include an upgrade from the previous schema and simultaneous stale edits. The live script provisions temporary role accounts, checks project/task/issue/risk/governance/auth/membership behavior and restart persistence, then cleans its child process and database. It does not modify accounts in OpsPilotDb. Test-Api creates/removes only temporary projects in the running API's development database.

## Troubleshooting

- No projects/tasks: check membership as Admin; legacy OwnerName never implies access.
- 401: sign in again; verify the signing key and database connection are stable.
- 403: verify both global role and project management membership, task assignment, field restrictions and allowed transition.
- 404: the record is absent or outside your authorized projects.
- 409: reload a stale task, unarchive its project, or reassign/archive active tasks and reassign/close active issues or risks before removing membership, and reassign/finish governance ownership or remove active review participation, depending on the returned message.
- 400: review input/reference validation or refresh for a new CSRF token. Custom clients must retain cookies and send the `/api/auth/csrf` request token in X-CSRF-TOKEN on unsafe requests.
- Login locks after five password failures for 15 minutes; rate limit is 30 login requests/minute/IP/API instance (429).
- SQL failures: start LocalDB under its owning account and apply migrations with the same connection as the API.

## Documentation

[Progress/results](docs/PROGRESS.md) · [Dashboard metrics](docs/DASHBOARD_METRICS.md) · [Release policy](docs/RELEASE_POLICY.md) · [Governance policy](docs/GOVERNANCE_POLICY.md) · [Membership policy](docs/MEMBERSHIP_POLICY.md) · [API](docs/API.md) · [Database](docs/DATABASE.md) · [Testing](docs/TESTING.md) · [Security](docs/SECURITY.md) · [React guide](docs/REACT_LEARNING_GUIDE.md) · [Plan](docs/PROJECT_PLAN.md)


## Issues and risks (increment 4)

Open **Issues** or **Risks** from the sidebar or project-operations links. Each screen provides authorized lists, filters, detail, controlled create/edit forms, dates, task links, eligible member selection, loading/empty/error/success states and explicit conflict reload. Closed records remain available through Include closed or the Closed status filter. Closure is terminal and replaces archiving for these modules; no hard-delete endpoint is exposed.

The full [authorization matrix and transition policy](docs/ISSUES_RISKS_POLICY.md) was recorded before implementation. Admins have explicit access to all projects; other users require membership. Admins and managing Project Managers triage/assign issues and administer risks. Any recognized member can report an Open unassigned issue and supply its initial category/severity/priority; only managers can change those fields afterward. Assigned Developers work/resolve issues; Testers verify Resolved issues by closing or reopening them. A risk owner can maintain plans/review date and move Open ↔ Mitigating; assessment, reassignment, acceptance and closure require a manager. Closed records and archived projects are read-only. Every rule is rechecked by the API; invisible IDs return 404.

Risk probability and impact are integers 1–5. Probability labels: Rare, Unlikely, Possible, Likely, Almost certain. Impact labels: Negligible, Minor, Moderate, Major, Severe. **Score = probability × impact**. Low 1–4, Moderate 5–9, High 10–16, Critical 17–25. SQL computes/persists the product; API metadata supplies the UI's labels and level bounds. These are application assessment categories. Saved values come from the API.

Schema: Issues contain project, optional same-project task, title/description, category/severity/priority/status, optional assignee, reporter, target-resolution date, resolution notes and creation/update/resolution/closure timestamps. Risks contain project/optional task, title/description, probability/impact/computed score, required owner, creator, mitigation/contingency/closure notes, status, review date and timestamps. Both have SQL rowversion. User FKs restrict deletion; project deletion cascades business records. New task links must be active. Open assignments/ownership block membership removal until reassigned/closed; closed history survives removal.

Endpoints (all under `/api`, authenticated and membership scoped):

| Method | Issues | Risks |
|---|---|---|
| GET list | `/issues?projectId=&status=&severity=&priority=&assigneeId=&includeClosed=true` | `/risks?projectId=&status=&ownerId=&riskLevel=&includeClosed=true` |
| GET detail | `/issues/{id}` | `/risks/{id}` |
| POST create | `/issues` | `/risks` |
| PUT full update | `/issues/{id}` | `/risks/{id}` |
| GET scoring metadata | — | `/risks/scale` |

Use nullable ISO dates, positive project/task IDs, title ≤160, description ≤1000, plans/notes ≤2000, and the last base64 8-byte rowVersion for updates. Reporter/creator/timestamps/score are server controlled. Unsupported transitions/fields return 403, invalid input/references 400, hidden records 404, stale/concurrent/terminal writes 409. POST returns 201 and Location. Existing HttpOnly JWT cookies, same-origin credentials, CSRF headers and session-expiry handling are reused; tokens are not stored in localStorage. See [API details](docs/API.md).

### Verification of increment 4

Executed on 27 October 2026: backend 97/97 tests; frontend 76/76 tests; .NET solution and Vite production builds; no pending EF model changes; migration `20261027124855_AddIssuesAndRisks` applied to OpsPilotDb and confirmed in migration history; NuGet audit reported no known vulnerable API dependencies and npm audit reported zero vulnerabilities. The real SQL upgrade test preserves legacy content. SQL and frontend tests cover all 25 probability/impact combinations.

Commands: `dotnet build OpsPilot.sln`; `dotnet test OpsPilot.Api.Tests`; `dotnet ef migrations add AddIssuesAndRisks --project OpsPilot.Api`; `dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build`; `dotnet ef database update --project OpsPilot.Api --no-build`; `dotnet list OpsPilot.Api package --vulnerable --include-transitive`; from supportpilot-client, `npm test`, `npm run build`, `npm audit`; from OpsPilot, `./scripts/Test-LocalAuthentication.ps1`. Migration commands used the existing integrated LocalDB connection when needed. All PowerShell helpers passed parser checks.

The live wrapper creates a disposable SQL database and random credentials in memory, runs project/auth/task regressions plus Test-IssuesRisksApi, restarts the hidden API, then verifies persisted issue closure/history/task link and risk score/owner/plans alongside sessions/project/task/membership. Cleanup completed. No full browser walkthrough was performed. Initial frontend workers timed out; isolated single-worker runs passed and maxWorkers=1 is now configured. A new simultaneous-write test initially exposed a wrapped SQL deadlock returning 500; the handler was fixed and the complete backend suite then passed.

Changed files and detailed results are in [PROGRESS](docs/PROGRESS.md). No Git repository exists in this extraction, so no status/diff/commit claim is possible. Source/configuration review found no added credentials or signing keys. Remaining work includes a browser/accessibility/device walkthrough, production deployment hardening and previously documented authentication limitations; governance, releases and dashboard implementation remain pending.



## Governance (increment 5)

Open **Governance** from Projects. Filter reviews by project, status and owner; filter outstanding commitments by action owner, outstanding or overdue. Lists show outstanding/overdue counts. Detail includes the review form, participants, decisions, follow-up commitments and history. Review/action edits preserve drafts after 409; **Reload review** explicitly reloads current data before retrying. Project references and history have retry controls. Read-only records retain their detail/history.

The [governance model and permission matrix](docs/GOVERNANCE_POLICY.md) was documented before implementation. A review belongs to one project and owns participants, append-only decisions, actions and history. An action is governance accountability: link an existing task for execution rather than copying task/issue/risk content. Decisions/actions may link the existing task, issue and risk entities in the same project.

| Operation | Admin / managing Project Manager | Other member PM / Developer / Tester |
|---|---|---|
| View reviews, decisions, actions, history | Admin all; PM member projects | Member projects |
| Create/edit reviews; set owner/participants; transition review | Yes | No |
| Record decision | Yes, during In Progress; maker is authenticated actor | No |
| Create/assign/edit/cancel follow-up action | Yes | No |
| Update action progress and completion details | Yes | Current action owner only |

Managing PM requires both the global role and CanManage membership. Review ownership and participant inclusion confer no extra permission. Assigned owners/participants must be eligible same-project members, including assigned Admins. Hidden IDs return 404. Backend checks scope, field restrictions, references and transitions on every mutation. Existing HttpOnly cookie, CSRF, protected routes and session-expiry handling are reused; no token-storage changes.

Review lifecycle: Draft → Scheduled → In Progress → Completed; a nonterminal review can instead be Cancelled. Scheduling requires scheduled date; starting/completing requires actual review date not in the future or before scheduled date. Completion requires a recorded decision and no outstanding actions. Cancellation also requires all actions Completed/Cancelled. Decisions cannot be edited: append an explicit corrective decision. Actions start Open, progress Open ↔ In Progress, then Completed; managers may Cancel. Completion/cancellation requires details. Completed/Cancelled reviews/actions and archived projects are read-only. No governance hard-delete endpoint is exposed.

Outstanding means Open/In Progress. Overdue means outstanding with due date before today's UTC date. API-supplied flags/counts/asOfDate drive the UI. Past due dates are permitted. Reviews allow up to 50 distinct participants. Required nonblank title ≤160; review description ≤2000; decision text/rationale ≤2000; action description ≤1000; completion details ≤2000. Optional dates use ISO calendar dates; action due date is required. New business links must be active same-project records; existing historical links may remain.

Schema: GovernanceReviews (project/title/description/owner/creator/status/dates/UTC timestamps/rowversion), GovernanceParticipant (review/user composite key), GovernanceDecisions (review/text/rationale/maker/server UTC date/business links), GovernanceActions (review/description/owner/due date/status/details/business links/timestamps/rowversion), GovernanceHistory (review/actor and email snapshot/UTC timestamp/action/record type and ID/before and after JSON). History is written atomically with each successful mutation; failed writes add no entry. API history and decisions are append-only. Existing Admin project deletion cascades the review and history, so this is application history rather than an external immutable compliance ledger.

Endpoints under `/api/governance/reviews`:

| Method | Path | Purpose |
|---|---|---|
| GET | `/` | Scoped list: projectId, status, ownerId, actionOwnerId, outstandingOnly, overdueOnly |
| POST | `/` | Create Draft review, 201 + Location |
| GET / PUT | `/{id}` | Full detail / manager edit and lifecycle |
| POST | `/{id}/decisions` | Record decision with actor/date attribution |
| POST | `/{id}/actions` | Create Open governance commitment |
| PUT | `/{id}/actions/{actionId}` | Manager edit or owner progress/completion |
| GET | `/{id}/history` | Scoped change history |

All updates submit the last review rowVersion; child creates use reviewRowVersion, and action updates submit both reviewRowVersion and action rowVersion. Every child write advances the parent's version, protecting review completion from concurrent changes. Responses from child mutations include the refreshed full review. Invalid input/references are 400, forbidden fields/transitions 403, missing/hidden records 404 and stale/terminal/outstanding-action conflicts 409. Active review ownership/participation and outstanding action ownership block membership removal until reassigned/removed/finished. See [API](docs/API.md) for bodies.

Upgrade existing setups with `dotnet ef database update --project OpsPilot.Api` using the existing connection and signing key; do not recreate accounts or reset the database. Migration `20261027135553_AddGovernance` is already applied to this workstation's OpsPilotDb. All five migrations are confirmed in its history.

Increment 5 verification: **131 backend tests and 94 frontend tests passed**, both builds passed, no pending EF model changes, NuGet reported no known vulnerable API packages and npm reported zero vulnerabilities. All PowerShell helpers parse. Live API smoke tests passed earlier module regressions plus governance lifecycle, owner/role restrictions, filters/overdue, linked references, decisions/history, CSRF, anonymous/cross-project denial and stale writes. After restarting the API, the review, participants, decision, completed action/owner/task/issue/risk links/details and all seven history entries remained. The disposable database/process were cleaned up.

Executed commands and changed files are recorded in [PROGRESS](docs/PROGRESS.md). No full browser walkthrough was performed. No Git repository is present, so no Git diff/status/commit verification is claimed. Release management and dashboard work were not started. Production hardening, a full browser/accessibility/device walkthrough and prior authentication limitations remain; governance notifications, pagination, attachments, reopening terminal records and an external immutable audit sink are future work.


## Releases and approvals (increment 6)

Open **Releases** from Projects. Create a Draft with project, name/version, eligible owner, planned date, release notes, testing evidence, up to five supporting HTTPS references and included tasks/issues/risks. Filters combine project, status, owner, planned date range and actual UTC release date range. Detail displays current SQL readiness, recorded task evidence, approval rounds/comments/timestamps and release history. Input/reference/history/approver errors have useful messages/retries. A 409 retains drafts/comments; **Reload release** explicitly loads current versions, readiness and decisions.

The original Module 5 requirements are reconciled in [RELEASE_POLICY](docs/RELEASE_POLICY.md), recorded before implementation. Notes and evidence references are stored; there is no file-upload, CI-test or deployment integration. Marking Released records a managerial release attestation with deployment evidence and a server UTC actual release date; it does not execute deployment or verify external evidence URLs.

Lifecycle: **Draft → Pending Approval → Approved → Released**. Either rejection sets **Rejected** and withdraws the other pending request. Managers explicitly **Revise to Draft** from Pending Approval/Approved/Rejected to edit or replace approvers, then request a new round. Approved/Rejected decisions remain immutable and all previous rounds stay visible. Managers may Cancel any nonterminal release with a reason. Released/Cancelled are terminal; no hard-delete/reopen endpoint. Versions are unique per project, including cancelled records.

| Operation | Permission |
|---|---|
| View release/readiness/approvals/history | Admin all projects; other recognized roles require current membership |
| Create/edit Draft; request/revise/cancel | Admin or managing Project Manager |
| Tester approval/rejection | Named current eligible Tester project member |
| PM approval/rejection | Named current eligible Project Manager with CanManage membership |
| Record Released | Admin or managing PM who was neither current-round approver |

Approval requires **two distinct named people**, one in each slot. Neither may be creator, owner or round requestor. Admin/view/owner access alone never permits approval. Both current-round decisions must be Approved, current role/membership/lockout eligibility must still hold and evidence must be unchanged. Comments are required for decisions, revision/cancellation and release. A named eligible approver can reject even when readiness deteriorates. The API enforces every condition; frontend permissions only guide the UI.

Readiness is checked from SQL at request, affirmative approval and final release:

- Project is not Archived; owner remains eligible; release notes, testing evidence and supporting HTTPS references are present.
- At least one included unarchived task is Done and every included task has nonblank TestingNotes. This checks recorded workflow/evidence, not actual CI results.
- All included issues are Closed. Every High/Critical severity issue in the project must also be Closed, including omitted issues and Resolved issues awaiting closure.
- Included and project-wide Critical risks must be Accepted or Closed. Critical uses the existing risk scale (score ≥17); lower risks may retain their disposition.
- Included references belong to the same project. A stored fingerprint covers release content and included SQL rowversions. Any included-work change requires a fresh round. New project blockers are independently checked at the point of release.

These checks use serializable transactions. Every mutation requires the release rowVersion; decisions additionally require approvalRowVersion and advance the parent version. Unique indexes prevent duplicate slots or approvers in a round. History and state commit atomically; failed writes add neither a decision nor history. Request/decision/release history captures the evidence fingerprint, included work status/versions/testing notes and actor snapshots. Existing Admin project deletion cascades release history, so this is application history, not an external immutable compliance ledger. Nonterminal owners and active approver commitments block membership removal; role/management changes invalidate eligibility on subsequent checks.

Schema: Releases, ReleaseApprovals, ReleaseHistory plus ReleaseTask/ReleaseIssue/ReleaseRisk FK joins. Linked work stays in its existing module. Owner/creator/requestor/approvers/actors reference Identity; release and approval rows have SQL rowversion. Project association is immutable. Actual release timestamps, states, fingerprint, actor and history cannot be supplied through ordinary edits.

API base `/api/releases`:

| Method | Path | Purpose |
|---|---|---|
| GET / POST | `/` | Scoped filtered list / Draft creation |
| GET / PUT | `/{id}` | Full detail / Draft edit |
| GET | `/{id}/approver-options` | Manager-only eligible named approver choices |
| POST | `/{id}/request-approvals` | Start a fresh two-slot round |
| POST | `/{id}/approvals/{approvalId}/decision` | Named Approved/Rejected decision |
| POST | `/{id}/revise`, `/{id}/cancel`, `/{id}/release` | Explicit lifecycle commands |
| GET | `/{id}/history` | Scoped immutable-through-API change history |

Use the existing cookie/CSRF client; 401 unauthenticated, 403 wrong actor/role, 404 missing/hidden resource, 400 invalid input/reference and 409 stale/state/readiness/duplicate-decision conflict. See [API](docs/API.md) for request shapes and limits. Tokens remain in HttpOnly cookies; no localStorage or new credentials were added.

Existing setup: preserve accounts, connection and signing key; run `dotnet ef database update --project OpsPilot.Api`. Migration `20261027141947_AddReleasesAndApprovals` is already applied to this workstation's OpsPilotDb and all six migration-history rows are confirmed. Do not reset the database or rerun initial Admin provisioning.

Verification: **179 backend tests and 118 frontend tests passed**, both builds passed, no pending EF model changes, NuGet reported no known vulnerable API dependencies and npm audit reported zero vulnerabilities. Live API smoke tests passed earlier module regressions plus rejection/revision/resubmission, separated approvals, changed-evidence invalidation, late blockers, cancellation, filters, history and restart persistence. After restart, a Released record with three rounds/six approval requests (five decisions and one withdrawal), linked work, actual date, deployment evidence and 13 history entries persisted. The hidden API/disposable database were cleaned up.

Initial runs found one existing login test returning 500 after prolonged latency (not reproduced on subsequent full runs), an ambiguous frontend test selector, and a JSX edit syntax error; final completed runs above passed after correcting the selector/syntax. No full browser walkthrough was performed. Changed files, commands and remaining work are in [PROGRESS](docs/PROGRESS.md). Dashboard implementation was not started. External CI/deployment integration, file uploads, notification/pagination features, production hardening and prior authentication limitations remain future work.


## Project health dashboard (increment 7)

Open **Dashboard** from Projects or `/dashboard`. Select an authorized project, search project names and choose an upcoming window (1–90 days, default30), then Apply filters. Refresh/Retry reloads current persisted data; loading and errors clear stale metrics. Empty task denominators display **Not available**. Summary cards, accessible text-table/bar charts, project attention/progress, overdue work, risk highlights, upcoming reviews/releases, pending requests and recent governance/release activity use the authenticated `/api/dashboard` response. No charting dependency or database table was added.

The complete [metric specification](docs/DASHBOARD_METRICS.md) was recorded before implementation. Project totals include all matched authorized projects; operational data excludes Archived projects and archived tasks. One UTC date defines overdue (<today) and upcoming dates ([today,today+windowDays), exclusive end). Percentages identify their denominators; task progress is Done/all unarchived tasks, rounded to one decimal, null for no tasks. Unknown legacy statuses/severities appear as Other rather than being silently remapped.

| Metric | Definition |
|---|---|
| Projects | Total matched visible projects; Active/Archived exact statuses; Planning/Completed retained in status breakdown |
| Tasks | Counts by status, completed=Done, open=not Done; overdue=open with due date before today UTC |
| Issues | Open=not Closed, including Resolved; severity chart among open; Critical blockers=unclosed Critical; release blockers=unclosed High/Critical |
| Risks | Non-Closed risks, including Accepted; canonical probability×impact levels Low1–4/Moderate5–9/High10–16/Critical17–25; unaccepted Critical separately counted |
| Governance | Outstanding Open/In Progress actions under nonterminal reviews; overdue before today; upcoming Scheduled reviews in window; overdue scheduled meetings separately counted |
| Releases | Upcoming/overdue planned Draft/Pending Approval/Approved only; current Rejected count separately |
| Approvals | Current-round Pending requests on Pending Approval releases; My pending subset; distinct historical release+rounds containing a Rejected decision |
| Unmet readiness | Failing counts of the same eight data checks used by the release workflow, across nonterminal operational releases; count blocked releases and unmet checks separately |
| Activity | Latest20 scoped GovernanceHistory/ReleaseHistory events only; no fabricated project/task/issue/risk/login audit stream |

Readiness now uses one shared SQL projection/evaluator for both dashboard and release commands, preserving release gates. Exact HTTPS validation runs against only projected reference strings; no per-release graph/API calls or N+1 queries. Approval completion/current eligibility/fingerprint freshness remain separate release gates, not part of the eight readiness data checks. Recorded testing evidence does not certify external CI/deployment. Activity omits comments/snapshots and is not a complete all-module audit feed.

Project attention is transparent: **Attention** if overdue tasks/actions, unclosed High/Critical issues or unaccepted Critical risks exist; otherwise **No flagged blockers** when tasks exist, **No task data** when none, or **Archived**. It is not a governance score, delivery prediction or release approval. Project rows cap20; each highlight list caps10; recent activity caps20. Aggregate totals cover the full matched scope. Search narrows project rows. Related links preserve the selected project and supported list filters; project-name search applies only to dashboard, and destination lists retain their own archive/status rules.

`GET /api/dashboard?projectId=1&search=Portal&windowDays=30` returns scope/UTC window/limits, projects/tasks/issues/risks/governance/releases summaries, projectHealth, highlights and activity. Admin sees all projects. Other roles require current membership; hidden/missing project filters return404 and searches matching only hidden projects return empty authorized data. Scope is applied before every aggregate, readiness query, highlight and history projection. Invalid filters return400, anonymous401; there are no dashboard writes. Existing HttpOnly cookies, CSRF/session/no-store behavior remains.

Verification: **198 backend tests, 134 frontend tests**, both builds, dependency audits and all prior module live smoke tests passed. Dashboard smoke verified real counts, dates, archived exclusion, empty progress, current/historical approvals, readiness and hidden-project denial, then recomputed aggregates/history from persisted data after restart. SQL tests bound command counts as scope expands, cap lists without truncating totals, cover UTC end boundaries/status mappings/whitespace evidence and compare shared readiness with release detail. NuGet reported no known vulnerable API packages; npm audit reported zero vulnerabilities.

No schema change or new migration was needed. EF reports no pending model changes; `dotnet ef database update --project OpsPilot.Api` reports OpsPilotDb already current with the same six migrations. Existing setup and accounts/key remain unchanged. Full commands, files and results: [PROGRESS](docs/PROGRESS.md). No full browser/accessibility/device walkthrough or production load test was performed. Original React learning topics and final E2E verification remain tracked as incomplete; this finishes only the dashboard increment.


## React learning audit and completion (increment 8)

From Projects choose **React learning**, or sign in and open `/learning`. All four workspace roles can practice. The [completed 14-topic audit](docs/REACT_TOPIC_AUDIT.md) preserves initial findings and maps every exact topic to source/tests. The rewritten [learning guide](docs/REACT_LEARNING_GUIDE.md) provides purpose, exercises, trade-offs, configuration/storage security and practical DevTools/React Developer Tools instructions.

New isolated examples cover uncontrolled FormData/reset, keyed fragments, independent hooks, class/function render props and HOCs, safe ref focus/forwardRef compatibility, PureComponent/memo shallow comparison, storage and debugging. React19 supports ref props directly; forwardRef and class composition remain explicitly labeled learning examples. Controlled business forms, AuthContext and API hooks retain their existing ownership.

Redux Toolkit2.13.0 and React-Redux9.3.1 are justified by a route-local shared practice checklist and selected topic across sibling panels. It is memory-only, resets on leaving the route, and contains no authentication or server records. Cookie/localStorage/sessionStorage demonstrations accept only Comfortable/Compact preferences under dedicated learning keys; they never store tokens, passwords or free text. VITE configuration remains public and server secrets remain server-only.

Feature routes now use lazy imports behind existing authorization with Suspense loading and generic render/chunk failure recovery. Login/Projects remain eager; failed imports offer full reload because React caches the lazy promise. Backend authorization, CSRF, cookie/revocation and project membership enforcement remain unchanged. No backend production or database model change, migration, secret or credential was added. No Git repository exists in this extraction, so no commit or Git diff check was possible.

Setup: existing API/SQL setup is unchanged. In supportpilot-client run `npm ci`, `npm run dev`; production uses `npm run build` and the existing same-origin `/api` reverse proxy. Configure no server secret in client env. Tests: `npm test`, `npm audit`; from OpsPilot run `dotnet build OpsPilot.sln`, `dotnet test OpsPilot.sln --no-build`, the existing EF/audit commands, `./scripts/Test-LocalAuthentication.ps1`, and after build `./scripts/Test-FrontendBuild.ps1`.

Final verification: **198 backend tests, 187 frontend tests (53 added)** passed; both builds, zero npm vulnerabilities/no known vulnerable API NuGet packages, no pending EF model changes, OpsPilotDb already current, all-module live authentication/CSRF/membership/regression tests and restart persistence passed. Static HTTP smoke served nine route shells and eight separate feature chunks. Initial memo test instrumentation and missing migration connection were corrected before successful final checks; [PROGRESS](docs/PROGRESS.md) records commands/results and changed files.

All14 learning topics have source, automated coverage and practical instructions. Manual DevTools exercises and full browser/accessibility/device walkthrough were **not executed**. Final end-to-end verification is the next separate increment; the entire application is not declared complete.

## Increment 9 — browser and final verification (28 October 2026)

**Release readiness: HOLD.** A real in-app Chromium browser walkthrough was executed, including a UI-created project/task/issue/risk/governance/release, independent Tester/PM approval and Admin release recording. Mobile navigation and debugging announcement defects were fixed with regression tests and browser rechecks. Full results, exact browser/API coverage, failures, original-spec reconciliation and remaining manual steps are in [RELEASE_READINESS.md](docs/RELEASE_READINESS.md).

Final builds passed; **198 backend /189 frontend tests passed**. npm audit reported0 vulnerabilities; API NuGet audit reported no known vulnerable packages. EF reports no pending model changes and OpsPilotDb current. Fresh disposable databases applied all six migrations. Static HTTP smoke served9 SPA route shells/8 feature chunks. Browser retry recovered after an intentional API outage, and its Released record/rounds/history persisted across restart. Cookie/CSRF/no-store and ten repeated logout/replay checks passed.

One independent full API run passed module/restart assertions but failed at logout with SQL command timeout/HTTP500. Logs are preserved; the root cause remains unresolved. An older isolated login500 also remains unexplained. Successful later checks do not close these reliability findings. Sequential full smoke with additional logout cycles is recorded separately in PROGRESS.md.

Original project dates and project-list search/filter/sort/pagination remain absent; evidence uploads/external deployment integrations and original Redux async wording were adapted/deferred in earlier increments. Manual React/Redux DevTools and Sources/chunk-failure exercises, remaining browser-role variants and production HTTPS/accessibility/load acceptance remain pending. **Do not declare the original specification or production release fully complete.**

Startup remains: from OpsPilot `dotnet run --project OpsPilot.Api`, from supportpilot-client `npm ci` then `npm run dev`; sign in at http://localhost:5173 and choose React learning or `/learning`. Use existing credentials/configuration; the disposable browser test accounts were removed with their database. Optional repeatability check: `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10` (disposable DB,10 extra login/logout/replay-denial cycles, no production credentials).


## Release hold remediation follow-up

Current status **HOLD**. The historical logout timeout was not reproduced; no root cause or production authentication fix is claimed. Added a read-only LocalDB diagnostic collector and an injected-command-failure regression that protects logout revocation semantics. Final automated suite results:199 backend/189 frontend passed, both builds passed, dependency audits clean, EF model unchanged/OpsPilotDb current. All repeated API authorization/CSRF/workflow/restart smoke checks passed; exact attempts, timing windows and limits are in [AUTH_TIMEOUT_INVESTIGATION.md](docs/AUTH_TIMEOUT_INVESTIGATION.md) and [RELEASE_READINESS.md](docs/RELEASE_READINESS.md).

Pending Tester task transitions/issue closure and PM project management were executed in the real browser and persisted after API restart. Missing project date/list functionality and manual Sources/React/Redux DevTools/profiling/chunk-failure exercises remain acceptance gaps. Generated browser data/accounts were cleaned; existing data/key preserved. To collect evidence in one terminal run `./scripts/Watch-AuthenticationSql.ps1 -DurationSeconds 150 -Label repro`; in another run `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10`. These are local, disposable-data checks; do not substitute production credentials/connections.

## SQL Server authentication configuration

Use your SQL login connection in `ConnectionStrings:OpsPilot` local user-secrets; follow [SQL_SERVER_AUTHENTICATION.md](docs/SQL_SERVER_AUTHENTICATION.md) for the exact file, template, override precedence and restart/migration steps. The first-Admin setup helper now honors environment/user-secrets configuration instead of silently choosing LocalDB. Existing LocalDB run/test results are historical and do not verify your new SQL Server. No new server credentials have been supplied or tested.


## Connection configuration — appsettings (current user preference)

Edit ConnectionStrings:OpsPilot in OpsPilot.Api/appsettings.json with your SQL Server login connection. Program.cs reads that value via GetConnectionString and supplies it to UseSqlServer. Manual EF tooling reads the API appsettings file from the solution/API folder. Apply your migrations manually, then restart the API; no setup script is required for connection configuration. Only placeholders were added; no migrations/new-server connection were executed. See docs/SQL_SERVER_AUTHENTICATION.md. This supersedes earlier user-secrets-only connection setup instructions.


## Workspace navigation and accessibility

All sidebar destinations use client-side React Router navigation within one persistent workspace layout. Page changes retain the sidebar/session, update the browser title, focus the page heading and reset scroll after lazy content loads. A keyboard skip link and reduced-motion support are provided. Signing in restores the requested supported page and its filters. Reload is required only when explicitly recovering from a failed lazy chunk or applying development updates, not for ordinary menu navigation. Latest review and executed results are recorded in docs/PROGRESS.md; release status remains HOLD as documented in docs/RELEASE_READINESS.md.

Workspace scrolling: authenticated pages use a viewport-height shell with stationary page headers and navigation. Each page has a named, keyboard-focusable content scroll region; route changes reset that region. On narrow screens navigation becomes a horizontal strip. Login and bounded error cards remain scrollable when necessary. Desktop/mobile visual acceptance remains separately documented in docs/PROGRESS.md.
