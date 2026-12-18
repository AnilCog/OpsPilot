# OpsPilot — release readiness and hold remediation

Verification date: 28 October 2026 (Asia/Calcutta). **Decision: HOLD — do not declare the original specification or production release fully complete.** A real browser walkthrough was executed for the coverage below. Remaining manual tooling checks, original-spec gaps and an unresolved authentication SQL timeout prevent unconditional sign-off.

Latest follow-up:199 backend/189 frontend tests pass; six monitored/repeated API runs did not reproduce the timeout. Root cause remains unknown and no production fix was justified. See the latest remediation section below and [investigation](AUTH_TIMEOUT_INVESTIGATION.md). Tester/PM browser paths are now completed; missing feature/manual gates remain.

## Environment and evidence

Windows, PowerShell7, .NET SDK10.0.303/.NET10, Node22.14.0/npm10.9.2, React19.1.1, Vite7.3.7, EF/Identity10.0.14, SQL Server LocalDB (MSSQLLocalDB). CUA in-app Chromium browser, existing frontend http://localhost:5173, Vite proxy to API http://localhost:5080. Initial API was stopped and session restoration correctly reported a connection problem. Temporary generated accounts and a uniquely named OpsPilot_BrowserSmoke database were used; OpsPilotDb/accounts/signing key were preserved. Six migrations applied successfully to clean disposable databases. Browser API restarted with the same temporary database/key for persistence verification. Browser signed out, viewport override reset, owned API stopped and disposable database/credential file removed. Existing frontend process left untouched.

No Git repository or AGENTS.md exists in this extraction; `git status --short` failed accordingly. No commit/diff/history secret scan can be claimed. Source/config review and targeted search found no private key or generated test credential in source/docs/scripts. No production configuration was deployed.

Detailed command results are in PROGRESS.md. Local ignored evidence under `.test-artifacts/`: increment9-frontend.log, increment9-frontend-final.log, increment9-api.log, increment9-api-sequential.log, increment9-failure-api.log/error.log, increment9-logout-repetition.log, browser-seed.log, increment9-mobile.jpg, increment9-desktop.jpg, increment9-release.jpg and increment9-dashboard.jpg. These are local evidence, not committed artifacts. Failure logs must remain available for investigation; no tokens/passwords are intentionally logged. Raw ephemeral runtime credentials were deleted with the browser database.

## Final feature inventory / original specification reconciliation

|Area|Implemented and verified scope|Remaining limitation or original-spec gap|
|---|---|---|
|Authentication/users|Identity hashes/roles, HttpOnly JWT cookies, CSRF, immediate SQL session revocation, expiry, Admin provisioning, protected routes|Intermittent logout SQL timeout open; older isolated login500 root cause still unestablished. MFA/reset/confirmation/forced password change/user-disable and role-edit UI absent (documented earlier).|
|Projects/team|CRUD, archiving/status/description/display owner, member roster and managing PM access|Original project start/target dates, project-list search/status filtering/sorting/pagination are absent. Dashboard search does not satisfy project-list pagination.|
|Tasks|Create/detail/edit/archive, valid assignments, deadlines/testing notes, status/priority/assignee/project filters, concurrency|No broad pagination/notification workflow; task field policies intentionally role-specific.|
|Issues/risks|Project/task links, assignments, issue lifecycle, canonical probability×impact risk assessment, plans, filters, conflicts|No fabricated all-module audit feed; governance/release own their transactional history.|
|Governance|Reviews/participants, decisions/actor attribution, linked follow-up commitments, lifecycle, history|Attachments/notifications and organization-wide workflows not implemented.|
|Releases|Readiness checks, notes/HTTPS evidence references, separate PM/Tester approvals, rounds/rejection/revision, independent recorder, cancellation/history|File uploads not implemented; references/text were increment6 adaptation. No external CI verification or deployment integration. Application release recording is an attestation.|
|Dashboard|Persisted authorized metrics, definitions/date boundaries, filters/charts/text alternatives, bounded highlights/history|History sources limited to governance/releases; no load/performance acceptance test or production telemetry deployment.|
|React learning|All14 exact topics mapped to source/tests; isolated class/compatibility lessons, route-local Redux client UI, safe preferences, lazy routes, debugging|Sources breakpoints, React DevTools Profiler/Components and Redux DevTools manual execution pending. Original planned Redux async API workflow was intentionally replaced by route-local client UI in increment8, avoiding server/auth duplication; original wording is not fully implemented.|

Do not add broad missing modules during final verification. Resolve remaining original-spec work or explicitly agree a revised acceptance scope before declaring original-spec completion.

## Actual browser coverage

All actions below used the real application and SQL-backed API, not jsdom/static shells. Script-seeded records were read in the browser; those seeds are separately identified from UI-created records.

|Area|Executed browser actions and observed results|Coverage limits|
|---|---|---|
|Login/logout|Invalid password produced generic credential error; valid generated accounts signed in. Admin, PM, Developer and Tester all used. Logout returned sign-in notice; direct releases route after logout redirected to login.|No MFA/reset workflow exists. Earlier API-stopped banner was an environment condition.|
|Expiry/unauthorized|Expired only disposable Developer AuthSessions server-side; real dashboard retry returned401, redirected and displayed session-ended notice. Tester direct /admin/users showed Access denied.|Not a 15-minute wall-clock timer test; JWT expiry/timer behavior also covered by automated tests.|
|Provisioning|Admin created Tester through UI with role selection; success cleared password. Tester account then signed in and received Tester permissions.|Existing PM/Developer accounts were created by local API setup, not UI. No existing production account changed.|
|Membership|Tester showed5 visible projects vs Admin12; Developer6. No hidden projects in role-scoped choices. Developer guessed dashboard project11 returned Not Found and no summary; Hidden search returned zero totals/no activity.|Direct ID/filter/aggregate/chart/activity adversarial tests also executed via API scripts for four roles. UI visibility alone not counted as enforcement.|
|Projects|Initial empty state, creation, editing focus, description update and archiving observed with success messages and changed counts.|Project dates/search/pagination absent as above. No destructive project delete through browser.|
|Tasks|Created assigned task in authorized project, native date editing persisted, changed status/priority, applied project/status filters, archived with success.|API scripts additionally exercise Developer/Tester transitions, invalid references, stale rows, all filters.|
|Issues|Created issue linked to an existing task and Developer, Admin moved Open→In Progress; Developer could not reassign/change priority, resolved with notes.|Final closure and invalid transitions covered by live API/automated tests, not repeated through UI as Tester.|
|Risks|Created assigned risk; preview and persisted4×3=12 High matched; Open→Mitigating saved. Existing task-linked critical assessment visible.|Other scoring boundaries/closure tested via API and unit tests.|
|Governance|Created review with PM owner/Tester participant, scheduled and started with dates, recorded decision linked to task, created Developer-owned due action, completed with details, completed review; actor/time/history visible. Seeded completed review showed participants and links to task/issue/risk.|All field/reference/cross-project negatives and concurrent writes covered by API/tests.|
|Releases|Created release with Done tested task, notes/HTTPS reference, all8 checks passing. Admin requested Tester+PM; Tester rejected round1, PM request withdrawn. Admin revised evidence, requested round2; Tester and PM approved. PM approver could not record release; Admin independently recorded Released with UTC date/reference. After API restart the same released record, both rounds and history remained.|This does not deploy software or validate external reference content. Other rejection/late-blocker/concurrency scenarios tested via scripts.|
|Dashboard|Developer scoped release project:1 project/1 completed task,100% progress; Hidden search:0 projects and no retained activity. Guessed hidden ID:404-style UI error and no stale summary. Explicit UTC/denominator/readiness definitions/charts inspected.|Not a production load or full metric-by-metric manual arithmetic audit; deterministic backend tests validate formulas.|
|Failure/retry|Stopped owned API, Refresh produced proxy500 error, removed stale summary and exposed Retry dashboard. Restarted same DB/key; Retry restored metrics. Browser tool had a wait timeout despite visible returned summary; fresh inspection confirmed success.|Intentional proxy outage500 is distinct from unexpected SQL logout500.|
|Learning|All14 buttons selected and headings/content confirmed. Controlled whitespace validation, separate submissions, uncontrolled DOM value, forwarded focus+selection; four class/function composition counters; all3 stores saved only compact and cleared; Redux sibling count updated and reset on route remount; memo stable/fresh output changes; local render error/reset and500 simulation.|Visual interaction does not prove render-count optimization; automated render-observation tests do. DevTools exercises pending below.|
|UX/console|Semantic accessible labels/roles used throughout, keyboard Tab reached labeled practice checkbox, ref focus visible.390×844 mobile and1440×1000 desktop inspected; mobile navigation defect fixed and all links verified. No horizontal overflow observed for learning mobile page. Captured console review showed expected intentional learning exception; actual API errors reported as designed.|Basic checks only, not WCAG/screen-reader/cross-browser/device certification. Console capture is bounded to tool-retained entries; no claim of an exhaustive historical console trace.|

Observed Suspense fallbacks while entering tasks/issues/risks/governance/releases/dashboard and user provisioning. Production build and HTTP smoke verify separate feature chunks. Auth-before-lazy and import-error recovery are automated tests; browser-level request blocking/chunk-failure injection was not available/executed.

## Defect / failure register

|ID/severity|Reproduction / expected / actual|Resolution and evidence|
|---|---|---|
|D9-01 Medium|At <=720px open Projects; expect every implemented feature reachable. CSS hid inactive links except Tasks/Issues/Risks, leaving Dashboard/Governance/Releases/Learning inaccessible via main navigation.|Fixed App.css: retain links and wrap mobile navigation. App.test.jsx destination regression plus real390px/default699px/1440px checks. Mobile screenshot retained.|
|D9-02 Low|Topic14 simulate500, then select200 without rerunning. Previous500 result should remain an alert; role changed to status based on next selection.|Fixed result stores executed status/message. Learning.test.jsx regression, browser recheck confirms500 remains alert until a new run.|
|D9-03 High / release hold|Historical logout204 expected,500 actual; SQL revocation UPDATE36,573ms / error-2; total request40.3s.|OPEN. Follow-up did not reproduce it in six full smoke runs; added SQL metadata capture and failure-contract regression. Root cause remains unknown; see AUTH_TIMEOUT_INVESTIGATION.md and latest section. No timeout/retry/security workaround.|
|D6-legacy High / unresolved reliability|Earlier increment6 isolated login500 after latency, subsequent passes.|No root cause established. Not reproduced as a login500 in this browser pass. Do not assume identical cause to D9-03 or mark resolved from a passing rerun.|
|T9-01 Tool limitation|Browser locator/runtime timeouts during Tester switch and dashboard recovery.|Recovered by fresh page observation; avoided replaying an approval blindly. Current status/history verified. Not an identified application state bug.|
|T9-02 Tool interaction|Automation fill of native date field changed DOM value without a corresponding committed React change.|Native keyboard input generated change; actual resulting date persisted across save. Not treated as confirmed application defect; exact native interactions documented in coverage.|

No broad application rewrite, database schema change, auth retry or weakening of validation was made.

## Pending sign-off and reproducible manual checks

1. Investigate D9-03 and legacy login reliability. Run `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10` in a quiet environment, then reproduce with controlled concurrency while collecting SQL wait/blocking/CPU/disk telemetry. A later pass does not close the issue. Capture affected phase, response status/duration, SQL error and sanitized server logs; do not log cookie/token/password values.
2. In a browser with React/Redux Developer Tools installed, follow REACT_LEARNING_GUIDE.md: Sources breakpoint in FormsAndRefs submission and DebugExamples.runSimulation, inspect closure/ref/FormData, pause intentional caught exception/reset; Components state inspection; Profiler stable vs fresh props/immutable updates; distinguish render attempts and commits/StrictMode; Redux action/state/reset inspection. Current in-app browser advertises viewport/visibility/pageAssets/WebMCP, not Sources or extension panels. Native apps are disabled. No claim those manual exercises ran.
3. Use Network request blocking/throttling to reproduce a lazy chunk failure, verify generic page error, unblock/reload and verify navigation. Automated tests cover this, but that browser exercise remains pending.
4. Tester issue closure/task testing and PM project management were completed in the remediation follow-up below. Repeat remaining target-browser/device, screen-reader/keyboard/zoom and production HTTPS/reverse-proxy acceptance checks; these remain pending.
5. Resolve/accept original-spec gaps above (project dates/list search/filter/sort/pagination, attachment interpretation, Redux async wording, per-topic interview-answer detail). Production deployment review must include HTTPS/CORS/trusted proxies, secret/Data Protection management, backup/restore, load/monitoring, secure identity lifecycle and release evidence handling. No penetration test or production accessibility certification is claimed.

## Start and access

Preserve existing connection/key/accounts. From OpsPilot run the documented EF update, then `dotnet run --project OpsPilot.Api`; from supportpilot-client run `npm ci` then `npm run dev`. Open http://localhost:5173, sign in with your existing account and choose React learning or `/learning`. New installations use `./scripts/Initialize-Development.ps1` once; do not rebootstrap an existing installation. Temporary browser test accounts/database from this run no longer exist.

This report completes the verification work that could be executed here and records remaining acceptance work. It is **not** an unconditional declaration of application completion or production release approval.

## Final executed command results

- `dotnet build OpsPilot.sln`: passed,0 warnings/errors; final `dotnet test OpsPilot.sln --no-build`:198 passed,0 failed/skipped.
- `npm run build`: passed,90 modules/separate feature chunks; final `npm test`:189 passed,15 files,0 failed (initial baseline187; two new regressions). Focused regression run28 passed.
- `npm audit`:0 vulnerabilities; `dotnet list OpsPilot.Api package --vulnerable --include-transitive`:no known vulnerable API packages from configured sources.
- `dotnet ef migrations has-pending-model-changes --project OpsPilot.Api --no-build`:no changes. `dotnet ef database update --project OpsPilot.Api --no-build` with documented local connection:OpsPilotDb current; all6 migrations also applied on clean disposable DBs.
- First `./scripts/Test-LocalAuthentication.ps1`:FAILED logout500/SQL timeout after module/restart checks. Later sequential `./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10`:PASSED all modules/restart/base logout +10 extra cycles (98–203ms). Earlier failure remains OPEN; no automatic retries were added.
- Separate controlled10-cycle logout test passed79–302ms and verified HttpOnly/path/caching/no-CSRF metadata/denial. Browser UI expiry/outage/restart/released-history checks executed as detailed above.
- `./scripts/Test-FrontendBuild.ps1`:passed9 route shells/8 JS chunks over HTTP; preview stopped. PowerShell parser passed updated script.

Final browser/API test servers and disposable databases were cleaned. Original frontend remains; OpsPilotDb/key/accounts unchanged. No broad business/schema/dependency changes. Evidence and limitations are explicit; **release decision remains HOLD**.


## Release hold remediation — latest findings (28 October 2026)

**Final status: HOLD. Root cause remains unknown.** This follow-up supersedes the pending Tester/PM browser paths and previous test totals, not the preserved historical failures. Full diagnostic method, artifacts, limits and reproduction commands: [AUTH_TIMEOUT_INVESTIGATION.md](AUTH_TIMEOUT_INVESTIGATION.md).

### Root cause / production fix decision

Historical evidence confirms a command-execution timeout while revoking a session before cookie deletion, but contains no contemporaneous wait/blocker/resource trace. Current inspection found clustered session Id PK and existing expiry/user indexes. Six fresh full API/restart runs (three quiet, three under concurrent regression load), including84 logged revocations, did not reproduce it; logged revocation maxima2–4ms per run. No unforced login500 occurred either. Those successes cannot establish why the earlier request stalled or resolve either historical reliability finding.

Corrected read-only SQL capture yielded169 quiet samples and552 concurrent samples. Concurrent observations included non-session lock waits in separate test databases (max4,780ms), with no evidence that these caused a logout stall. Only one short AuthSessions-mentioned batch was sampled (18ms); short operations can fall between samples. Details/UTC windows/counters are retained in the investigation. No speculative index change, timeout increase, swallowed exception, authentication retry or security bypass was made.

### Changes and regression

Added `scripts/Watch-AuthenticationSql.ps1` for bounded, metadata-only LocalDB collection scoped to disposable test database names. Added `OpsPilot.Api.Tests/AuthenticationFailureTests.cs`: injected revocation failure returns500, does not delete cookie/claim success/leak details or internally retry; replay remains authenticated until a caller explicitly retries successfully, after which original cookie replay is401. **This is a failure-contract regression, not a reproduction or fix of the historical SQL timeout.** No production API, frontend, database schema or dependency changes.

### Executed checks

|Command/check|Actual result this follow-up|
|---|---|
|Focused `dotnet test OpsPilot.sln --filter FullyQualifiedName~AuthenticationFailureTests`|1 passed on disposable SQL|
|`dotnet build OpsPilot.sln` and `dotnet test OpsPilot.sln --no-build`|Build0 warnings/errors;199 passed,0 failed/skipped, including new regression|
|`npm run build`; `npm test`|Build passed90 modules/separate feature chunks;189 passed/15 files|
|`npm audit`; `dotnet list OpsPilot.sln package --vulnerable --include-transitive`|npm0 vulnerabilities; API and test project no known vulnerable packages|
|EF pending-model check/current DB update|No model changes; OpsPilotDb current; no migrations applied. All6 migrations applied in clean disposable smoke databases|
|`Test-LocalAuthentication.ps1 -LogoutCycles 10` x6|All passed: three quiet and three planned concurrent runs; each all modules, four-role authorization/membership/CSRF, logout/replay, clean migrations and API-restart persistence;84 logged successful revocations in retained post-restart logs|
|`Watch-AuthenticationSql.ps1`|10s validation, corrected45s/90s quiet and150s concurrent collection completed. First enlarged capture failed on JSON chunking; collector corrected and subsequent captures verified, including4,111-character JSON lines. Not an app defect|
|`Test-FrontendBuild.ps1`|9 SPA shells/8 feature JS chunks passed over HTTP; hidden preview stopped|
|Targeted real browser|Tester task testing/completion and resolved issue closure; PM create/edit/archive and Admin-route denial; same DB/key restart preserved project/task/issue/notes/session; current console capture returned no warning/error entries|
|Project dates/list acceptance inspection|FAIL / missing implementation: model/request/response/UI lack start/target dates; project GET has no search/filter/sort/page inputs. Dashboard search is separate. No pass claimed|
|DevTools / profiling / chunk request blocking|PENDING: browser capability inventory has no Sources/React/Redux extension panels or request interception; native surfaces disabled. Manual guide remains applicable|

Artifacts: `.test-artifacts/remediation-backend.log`, `remediation-frontend.log`, `remediation-api-quiet*.log`, `remediation-api-concurrent-1/2/3*.log`, `sql-quiet-corrected-20261028-120911.jsonl`, `sql-concurrent-20261028-121131.jsonl`, `remediation-diagnostics-summary.json`, estimated plan and browser screenshots. Generic api.log is reused on restart; individual post-run copies retained. Captured data contains SQL SPIDs/aggregate metrics, not JWT session tokens, query parameters or passwords. Browser generated database/accounts/owned API/credential file cleaned; original frontend and OpsPilotDb preserved. No Git repository, therefore no committed-diff/secret-history claim.

### Remaining release gates

- D9-03 timeout and older isolated login500 remain OPEN: collect contemporaneous evidence if recurrence occurs and establish cause before a justified fix/regression and sign-off. The injected test does not close them.
- Project dates and project-list search/status filtering/sorting/pagination remain missing; implement in authorized scope or obtain explicit acceptance of changed requirements.
- Complete manual Sources/React DevTools Components/Profiler/Redux DevTools and real chunk-failure/reload exercises using the guide; their tooling is unavailable here. The remaining Tester/PM paths previously pending are now executed successfully.
- Cross-browser/device/assistive-technology and deployment-specific HTTPS/proxy/secrets/backup/load/identity acceptance plus other original-scope adaptations remain unverified. No production security/accessibility certification or deployment performed.

**HOLD: a release-blocking reliability cause and required acceptance gates remain unresolved.**



Final collector addendum: sixth full API run passed, bringing retained revocations to84 across six runs. Corrected90s quiet collector covered that logout phase (340 samples; no positive blocker sampled, short session updates not caught). Earlier bounded windows were partial; see AUTH_TIMEOUT_INVESTIGATION.md for UTC windows and sampling limitations. These additions do not resolve the historical failure or change HOLD.


## Navigation usability follow-up — 2026-11-19

Sidebar routes use React Router Links inside one persistent protected layout. Source scan and regression tests confirm browser document navigation is prevented for all eight sidebar destinations. Sign-in now restores supported protected destinations, including their filters; page commits update the browser title, move keyboard focus to the h1 and reset scroll. A skip-to-content link and reduced-motion support are included. Explicit Reload page remains only a user-invoked failed-chunk recovery action.

Actual verification: 195 frontend tests, 199 backend tests (including isolated migration/auth/security regressions), frontend production build and backend compilation passed. Frontend and API package audits reported no vulnerabilities. Running frontend returned HTTP200; anonymous project/dashboard APIs returned HTTP401. No fresh authenticated browser, production migration or restart-persistence check was performed. No production database/schema or backend behavior was changed. This follow-up does not resolve the historical SQL timeout, project date/list requirements or pending manual acceptance checks; status remains **HOLD**.
