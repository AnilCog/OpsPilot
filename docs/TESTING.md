# Testing — current through increment 9

Current totals, real-browser coverage and open reliability gates are in the increment 9 section at the end and RELEASE_READINESS.md. Earlier increment sections below are retained as historical verification.

From OpsPilot:

```powershell
dotnet build OpsPilot.sln
dotnet test OpsPilot.Api.Tests
dotnet ef migrations has-pending-model-changes --project OpsPilot.Api
./scripts/Test-Api.ps1
./scripts/Test-LocalAuthentication.ps1
dotnet list OpsPilot.Api package --vulnerable --include-transitive
cd supportpilot-client
npm test
npm run build
npm audit
```

Use the configured development connection for migration commands. Integration/live tests fail when LocalDB is unavailable; they are not silently skipped.

## Backend — 40 tests

- `AuthenticationTests.cs`: all existing 21 login/credential/role/anonymous/CSRF/JWT/logout/production-cookie/lockout tests retained. Existing project CRUD now executes through scoped controllers; PM-created projects grant creator management membership automatically.
- `TaskMembershipTests.cs`: task create/detail/edit/archive/filter/SQL persistence, immutable project, valid reassignment, missing/invalid project/user/status/priority/title, locked assignee, same-project membership, admin/PM/developer/tester policies, testing transitions, guessed IDs/list isolation, membership delegation/revocation, active-assignment removal block, archived-project restrictions, anonymous/CSRF denials and missing/stale row versions, Admin nonmember access and rejection of spoofed creator/archive metadata. One test sends simultaneous updates and asserts exactly one success plus one conflict.
- `MigrationTests.cs`: creates previous schema, inserts a legacy project/task, upgrades, and checks preserved data/creation time, UpdatedAtUtc backfill, null legacy creator, generated rowversion and no fabricated membership.

`ApiFactory` uses the real ASP.NET host and SQL Server provider. Tests use random credentials/keys and disposable LocalDB databases with guarded cleanup. No in-memory database or authentication bypass substitutes for API authorization tests. A fresh SQL scope verifies stored changes outside the controller's tracking context.

## Frontend — 34 tests

Existing 19 auth/project/shared-HTTP tests remain. `src/tasks/Tasks.test.jsx` adds 15 tests covering controlled creation/assignment/date, detail/edit with current rowversion, archive/read-only state, all filters, 409 draft preservation/explicit reload, whitespace title validation, developer/tester controls, inaccessible detail without stale values, load-error recovery/empty state, Admin membership with blocked-removal errors, roster retry, server-rejected project/user references with retained drafts, and mutation completion after filter changes.

These tests use service mocks or HTTP mocks to verify React state/data flow. Backend/live tests separately verify actual authorization and SQL persistence. UI hiding is never accepted as the backend security test.

## Live API / restart verification

`Test-Api.ps1` still authenticates Admin/PM, obtains CSRF tokens and verifies project CRUD/validation/Location/archive/delete/404. It prompts for credentials unless supplied a WebRequestSession. It creates/removes temporary project records in the selected running development API.

`Test-LocalAuthentication.ps1` builds on the existing disposable verification workflow. It creates a random database, applies all three migrations, bootstraps random credentials, starts a hidden API on 5088, creates all four roles and runs project regressions. `Test-TasksApi.ps1` uses those sessions to verify memberships, assignments, creator identity, filters, developer/tester transitions, stale write denial, archive visibility, blocked member removal and cross-project denial. The main script restarts the API with the same database/key and reads the persisted task (Done, assignee and testing notes), project and session. Processes and temporary database are cleaned in finally.

Run Test-TasksApi only through the self-contained wrapper: it intentionally creates temporary role/project records and receives the wrapper's in-memory sessions.

## Executed checks / limits

Current result details and audits are in PROGRESS.md. All setup/verification PowerShell files also passed syntax parsing. No full browser walkthrough, mobile/device matrix or production reverse-proxy deployment was executed in increment 3. Browser-verification.jpg belongs to the original project-only increment; it is not evidence for the new task/member UI. The interactive permanent-account initialization prompt was not run on the user's behalf; the same migration/bootstrap path was exercised with disposable accounts.

The increment 3 record above is historical; increment 4 issue/risk verification is below.


## Increment 4 executed verification

Current totals: 97 backend tests, 76 frontend tests, zero failed/skipped on final runs. IssueRiskTests uses real disposable SQL databases for creation/detail/update/closure, filters, input/reference validation, all four roles, cross-project read/write denial, anonymous/CSRF denial, same-project/archived task links, immutable projects, assignment/member-removal rules, timestamps, creator identity/score tampering, stale and actual simultaneous writes, and all 25 assessments. MigrationTests includes the latest schema upgrade.

RecordWorkspace.test.jsx adds 42 tests for controlled create/link/assign flows, detail/edit/version/status handling, tester/risk-owner restrictions, closed read-only, filters, all 25 score previews, invalid scale, whitespace/closure validation, server-rejected references, loading/error/empty/retry, inaccessible detail and retained conflict draft. Existing 34 auth/project/task/member/HTTP tests remain. Frontend service mocks do not substitute for backend security tests.

Both builds, EF pending-model check, migration application/history, API NuGet vulnerability check, npm audit and PowerShell parser checks passed. Test-LocalAuthentication now invokes Test-IssuesRisksApi and verifies issue and risk persistence after restart in addition to prior regressions. All four migrations are applied to the disposable database. No full browser walkthrough was executed. Initial frontend parallel worker startup timed out; final isolated single-worker runs passed (configured maxWorkers=1). The new concurrency test first failed on nested SQL deadlock handling; the handler now traverses exception wrappers and the full suite passes. Governance/releases/dashboard remain outside scope. See PROGRESS.md for commands and file inventory.


## Increment 5 executed verification

Current final totals: **131 backend / 94 frontend tests**, zero failed/skipped. Baseline runs before changes passed 97 / 76. GovernanceTests adds 34 real SQL cases covering role matrix, complete lifecycle, decision attribution/spoof prevention, action owners/fields/transitions/completion, cancellation/closure conditions, date/length/member validation, all three business-link types (cross-project/missing/terminal/historical), filters/UTC overdue, membership removal, append-only history/actor/snapshots/failed-write behavior, stale and actual simultaneous parent/action writes, invalid parent/child IDs, anonymous and missing CSRF, archived projects and project-delete cascade. MigrationTests includes the current schema.

GovernancePage.test.jsx adds 18 component cases with existing services mocked: controlled review creation/participants/date/owner, rowversion edit, decisions and links, action creation/completion with both versions, owner permission controls, filters/counts/overdue flags, review/action conflict draft retention, date/title/completion validation, server errors, terminal read-only state, hidden detail, loading/error/empty/retry, reference failure/retry and independent history retry. Existing 76 tests remain. Backend/live tests establish real security/persistence; mocked UI tests establish component behavior.

`dotnet build OpsPilot.sln` passed with 0 warnings/errors; Vite production build passed (61 modules); EF pending-model check found no changes; AddGovernance applied to OpsPilotDb, five migrations confirmed by sqlcmd. NuGet API vulnerability scan found no known vulnerable packages from current sources; npm audit found zero vulnerabilities. PowerShell helpers all passed parsing. Scoped new-source/configuration review found no secret or localStorage token storage introduced. No Git metadata exists, so no commit/diff assertion is made.

Test-LocalAuthentication now invokes Test-GovernanceApi using isolated random SQL DB/in-memory random credentials and four role sessions. It exercises lifecycle/attribution, linked actions, owner/role restrictions, filters/overdue, history, stale/terminal writes, invalid member, anonymous/CSRF and hidden-project denial, then restarts the API. Persisted review/participants/decision, completed action/owner/links/details and all seven history entries were verified, alongside prior project/task/issue/risk/auth/membership checks. Process/database cleanup completed.

No full browser walkthrough, accessibility/device matrix or production deployment was performed in increment 5. Shell invocations made from the wrong parent directory failed before verification began and were rerun in the correct project directories; only completed runs above are counted. Release/dashboard implementation remains pending. Current command inventory and limitations are in PROGRESS.md.


## Increment 6 executed verification

Final completed totals: **179 backend tests, 118 frontend tests**, zero failed/skipped. Baseline was 131/94. ReleaseTests adds 48 real SQL cases for full lifecycle, requests/approvers/current roles/membership/lockout, actor separation, rejection/withdrawal/revision/round retention, duplicate/conflicting decisions, final readiness/fingerprint/late blockers, validation/references/evidence, all linked work types, filters/UTC dates, transactional history/evidence, stale and actual simultaneous edits/votes, anonymous/CSRF, membership removal, terminal/archived behavior and actual project cascade. MigrationTests includes initially empty release/approval tables after preserving legacy data.

ReleasesPage.test.jsx adds 24 cases for safe evidence URLs/counts, controlled create/edit/link/owner/date forms, named approval slots, readiness reasons, Tester decisions and rejection after deterioration, member/approver management boundaries, revision/cancellation/comments, separated release recording/actual date, filters, 409 draft retention/reload, validation, hidden detail and loading/error/empty/reference/history/approver retry. The previous 94 tests remain. API tests establish security/SQL behavior; mocked UI tests establish component data flow.

Builds passed (.NET zero warnings/errors, Vite 64 modules), EF pending-model check found no changes, migration applied to OpsPilotDb with six history rows confirmed, NuGet API audit reported no known vulnerable packages, npm audit zero vulnerabilities, PowerShell parsing passed. Test-LocalAuthentication runs Test-ReleasesApi along with all previous smoke helpers and verifies persistence after API restart. It retains Released/actual date/deployment notes/work links, three rounds/six requests (five immutable decisions plus one withdrawn request) and 13 release history rows; hidden API/temporary database cleanup completed.

Intermediate results are not counted as final: first expanded backend run had 173 pass/one existing login test return 500 after long latency; subsequent full detailed run passed 174, then final expanded runs passed 179. Cause of the initial login failure was not reproduced/diagnosed; no auth behavior was changed to conceal it. The first release UI run had 117 pass/one ambiguous selector; a later task-evidence JSX edit temporarily prevented collecting the 24 release tests. Selector/syntax were corrected and the final full UI suite passed 118. An overlapping log write was refused and rerun after the earlier process finished. Initial build's inherited Request-name warning was removed by renaming the action; final build is clean.

No full browser walkthrough, production deployment, external CI/evidence verification or dashboard implementation was executed. Live deployment references use example.test and record only disposable application data. Existing permanent accounts are unchanged. Commands/files/limitations are in PROGRESS.md; earlier verification sections remain historical.


## Increment 7 executed verification

Baseline179 backend/118 frontend passed before changes. Final **198 backend/134 frontend tests** passed with zero failed/skipped. No test failures were observed in this increment. The prior isolated login500 did not recur; its historical cause remains unproven rather than being claimed fixed.

DashboardTests adds19 real SQL cases: status/Other mappings, exact totals/denominators/rounding, critical/Accepted risks, overdue actions/terminal exclusions, upcoming date boundaries at today/end, current pending versus retained rejected rounds, eight readiness failures, empty/Archived scope, search intersection, all three non-Admin hidden-project totals/highlights/history denial, Admin access, invalid/anonymous requests, payload caps/stable activity ordering and fixed query-roundtrip bounds as projects increase. Fixed UTC TimeProvider and SQL command interceptor are test seams; production uses system UTC. Shared readiness is compared with release detail and tested against Unicode-whitespace notes. All179 previous tests remain and exercise refactored release gates.

DashboardPage.test.jsx adds16 component cases: exact cards/denominators/date explanations, accessible count tables/chart alternatives, filters/apply/refresh, scoped links/inclusive list date boundaries, explicit project health, no-data/zero denominator/loading, API403/404/500 retry, stale-response rejection, independent project-choice retry, window validation, logout error/retry and typed supported-list filter hydration. Previous118 cases remain, including all changed list screens. Mocked UI data does not substitute for backend security tests.

Both builds passed (.NET zero warnings/errors; Vite68 modules), NuGet API scan reported no known vulnerable packages from configured sources, npm audit zero vulnerabilities. EF pending-model check found no changes; database update applied none because OpsPilotDb is current (six migrations confirmed). PowerShell helpers parse; scoped new-source secret/token-storage scan had no matches. No charting/runtime dependency or schema change.

Test-LocalAuthentication invokes Test-DashboardApi after all earlier smoke helpers. A disposable project has known Done/open/due-today/archived tasks, Critical/Resolved issues, Critical/Accepted risks, overdue governance/upcoming review and current/historical approval rounds. It verifies totals,33.3% progress, UTC due boundary, six unmet checks across two releases, nine scoped activity events, empty denominator, archived exclusions, all four roles, hidden history and anonymous/filter errors. After API restart the same actor re-queries the dashboard and confirms recomputed task/readiness/activity values. Earlier project/task/issue/risk/governance/release/auth/membership restart checks still pass. Cleanup leaves no smoke databases/processes.

No full browser/accessibility/device walkthrough or production-scale performance test was executed. No original-specification/all14-React-topics completion claim is made. Detailed metric definitions are in DASHBOARD_METRICS.md; commands/files and remaining work in PROGRESS.md. Earlier results below/above are historical.


## Increment 8 verification

198 backend and187 frontend tests passed (53 new frontend cases); both builds passed. The added learning/FeatureRoute test files cover every topic selection and examples, including storage failure/whitelisting, shallow memo comparison, Redux sharing/reset and auth-before-lazy behavior. Environment tests load actual dev/prod files and prove server-only variables excluded from client prefix filtering. npm audit:0; API NuGet audit:no known vulnerable packages. EF:no pending model change; existing OpsPilotDb current. Full disposable live API smoke passed all modules, CSRF/roles/membership and restart persistence.

After `npm run build`, run `./scripts/Test-FrontendBuild.ps1` from OpsPilot: temporary hidden preview serves9 route shells and8 feature JS chunks, then stops. This checks HTTP availability/build separation, not browser behavior. Manual DevTools/React Profiler exercises, full browser/accessibility/device walkthrough and final E2E acceptance are pending. See REACT_TOPIC_AUDIT.md, REACT_LEARNING_GUIDE.md and PROGRESS.md for exact files, commands and initial corrected failures.


## Increment 9 — actual final verification and open gates

Final backend build/test:198 passed,0 failed/skipped,0 build warnings/errors. Final frontend build/test:189 passed/15 files (two new UI regressions),0 failed. Both dependency audits clean; EF model unchanged/OpsPilotDb current; clean disposable schemas migrated. Real browser walkthrough executed for documented coverage; static9-route/8-chunk HTTP smoke remains separately labeled. Mobile navigation visibility and executed simulation announcement fixes were browser-rechecked. Read RELEASE_READINESS.md for exact actions, limitations, reproduction details and screenshots.

First full live API run passed module/restart assertions but failed logout with SQL timeout/HTTP500; this is a failed script, not a pass. Logs retained. Ten separate quiet login/logout/replay cycles passed; sequential full rerun result is recorded in PROGRESS.md. Reproduce with `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10`; optional0..10 loops default0, no automatic retries, disposable DB/account only. D9-03 and legacy login500 remain unresolved regardless of later pass. Manual DevTools/Profiler/Redux tooling, browser chunk blocking, remaining role/browser/device variants, original-spec gaps and production sign-off remain pending. No unconditional release/security/accessibility certification.


Final sequential `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10`:PASSED all modules/clean migrations/restart/base logout +10 additional cycles (98–203ms). Prior timeout remains unresolved and retained as failed evidence; final readiness HOLD.

## Release hold remediation verification

`dotnet test OpsPilot.sln --filter FullyQualifiedName~AuthenticationFailureTests`:1 passed. Full build and `dotnet test OpsPilot.sln --no-build`:199 passed,0 failed/skipped; frontend build and `npm test`:189 passed15 files. Audits clean for npm and both solution projects, EF unchanged/current,9-shell/8-chunk HTTP smoke passed. Full generated-database API/security/restart runs and targeted Tester/PM browser paths passed; exact counts/timing windows are in AUTH_TIMEOUT_INVESTIGATION.md and latest PROGRESS.md.

The new injected-command-failure test verifies500/no cookie deletion/no false success/no silent retry, with explicit successful retry then replay denial. It is **not** reproduction of the historical SQL error or proof of a root-cause fix. Watch-AuthenticationSql.ps1 provides name-scoped metadata-only LocalDB sampling; no auth timeout was altered. Initial JSON chunk collector bug corrected and larger captures rerun. Runtime auth code/security unchanged; HOLD until unresolved reliability/original-feature/manual acceptance gates close. Previously pending Tester/PM browser workflows now complete; DevTools/profile/request-blocking still require manual tooling as described in the guide.
