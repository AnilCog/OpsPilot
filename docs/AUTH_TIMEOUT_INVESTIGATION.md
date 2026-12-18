# Authentication timeout investigation — release hold remediation

Date:28 October2026, Asia/Calcutta. **Root cause remains unknown; D9-03 remains OPEN and release status HOLD.** No production authentication fix is justified by the collected evidence. Successful repetitions are not a resolution.

## What the historical evidence proves

`.test-artifacts/increment9-failure-api.log` records POST `/api/auth/logout`500, SqlException error-2, command execution36,573ms against30s CommandTimeout, action37,438ms and HTTP request40,330.6ms. Failure is at AuthController.Logout's `ExecuteUpdateAsync` of AuthSessions.RevokedAtUtc by session Id, before cookie deletion. Authentication/session/current-role reads immediately before the update took0–1ms. A preceding CSRF request took7,097.5ms overall despite short logged SQL commands, demonstrating latency outside individual command timings too, but not explaining it.

The log has no historical wait type, blocker, transaction chain, query plan, server/client resource trace or correlated Extended Events. It cannot distinguish lock/I/O/scheduling/client-server causes. Do not infer cause from elapsed time, successful reruns, current instance-wide wait totals or the fact other tests were running. The older isolated login500 is a separate unresolved historical event; identical cause is not established.

Inspected actual AuthController, AuthService, AuthSession, OpsPilotDbContext, migrations/config, ApiFactory and smoke scripts before changes. Logout revokes before clearing cookie. Sign-in deletes expired sessions; expiry index exists. No hidden command retry or increased app timeout was found/added. All automated backend integration fixtures use distinct SQL LocalDB databases, not SQLite. Thus concurrent tests create real shared-instance load even though database contents are isolated.

Read-only inspection: SQL2019 Express LocalDB15.0.4382.1; OpsPilotDb READ_COMMITTED_SNAPSHOT enabled. Disposable session table has clustered PK_AuthSessions(Id), nonclustered IX_AuthSessions_ExpiresAtUtc and IX_AuthSessions_UserId. Literal-equivalent non-executing estimated SHOWPLAN reports Clustered Index Update; this is not the historical actual parameterized plan. No missing-index diagnosis or index change is justified. Existing configuration/secrets/OpsPilotDb retained.

## Changes made

- `scripts/Watch-AuthenticationSql.ps1`: bounded read-only LocalDB collector,250ms sleep between samples. Saves UTC JSONL with request elapsed/CPU/wait/blocker/transaction metadata, scheduler runnable/disk queue counts, instance wait counters, test-database I/O and process aggregate CPU/working sets. Filters request/I/O metadata to disposable OpsPilot AuthSmoke/AuthTests/BrowserSmoke names. SQL text/parameters/user identities/JWT/session-token values are never exported; sqlSessionId means numeric SQL SPID, not JWT jti. `queryArea` is coarse classification of a batch mentioning AuthSessions, not a statement-level trace. Requires local VIEW SERVER STATE and normal process read access. Does not change SQL isolation, clear caches/waits, kill sessions or touch application data. Its own5s diagnostic command limit does not alter the application's30s limit.
- `OpsPilot.Api.Tests/AuthenticationFailureTests.cs`: injected revocation-command TimeoutException must return500, must not delete cookie/claim success, must not expose injected details or internally retry. Existing client and captured cookie remain authenticated because revocation did not occur. After an explicit second caller request with the fault disabled, logout204 revokes both client/replay access. The test uses one unique disposable SQL database and cleans up. **Injection verifies the security failure contract; it does not reproduce or identify the historic SqlException cause.**
- No production API, session, cookie, CSRF, role/membership, database schema, frontend business code or dependency change.

## Reproduction attempts and observations

|Attempt|Actual result|Evidence / limit|
|---|---|---|
|Focused failure-contract regression|1 passed|Synthetic error intentionally injected; not historical reproduction|
|Quiet full API/restart smoke with10 extra cycles|Passed;14 logged revocation updates, maximum2ms|remediation-api-quiet.log / -server.log|
|Quiet monitored rerun with10 extra cycles|Passed;14 updates, maximum3ms|remediation-api-quiet-monitored.log / -server.log|
|Final quiet rerun with corrected capture covering the logout phase|Passed;14 updates, maximum3ms|remediation-api-quiet-complete.log / -server.log;90s collector|
|Three planned full smoke runs during full backend/frontend suites plus isolated browser API startup|All3 passed;14 updates each, maxima4/3/4ms|remediation-api-concurrent-1/2/3.log and -server.log; no failed commands in retained post-restart logs|
|Full backend suite under this workload|199 passed,0 failed/skipped|remediation-backend.log; includes the new regression|
|Full frontend suite/build under workload|189 passed/15 files; build passed|remediation-frontend.log; source unchanged|

Six complete smoke runs include84 logged successful revocations (base4 +10 extra per run), each followed by the script's security/persistence assertions. No unforced logout500 or login500 occurred in these attempts. Each planned run retained its outcome; no per-request automatic retry concealed a failure.

Collector results (bounded windows, not continuous tracing of every full run):

- Validation10s:completed. First larger quiet capture failed because SQL FOR JSON output was returned in multiple chunks while ExecuteScalar read only the first. Fixed collector to concatenate every result row; no authentication change. The subsequent quiet run/corrected collector and concurrent runs were executed after correction. Captured JSON lines up to4,111 characters confirm multi-chunk handling. Initial truncated capture is not treated as complete evidence.
- Corrected quiet capture:169 samples over44.9s,7 request observations,max9ms,no positive blocker observation; no AuthSessions batch caught (short commands can fall between samples). Maximum collection74ms.
- Concurrent capture:552 samples over149.8s,170 request observations.74 positive-blocker observations on non-AuthSessions batches in separate AuthTests databases; maximum4,780ms. One AuthSessions-mentioned batch observation18ms. AuthSmoke request observations max27ms. Peak runnable tasks7,pending disk I/O1,collection59ms. These values describe sampled current workload, not historical causation.
- Window check: corrected45s quiet capture overlapped setup but missed its logout tail; concurrent150s capture covered runs1/2 and most of run3 but ended18s before run3 finished. These omissions are explicit limits. A final90s quiet capture was therefore run alongside another full smoke, covering its entire logout phase (observer connected3s after script startup). See final capture addendum below.
- Cumulative wait counters are instance-wide and were not reset; no attribution of historical timeout is made. Sampling can miss short events and cannot reconstruct an event that did not recur. No Extended Events/ETW historical record was available.

Evidence: `.test-artifacts/sql-validation-20261028-120744.jsonl`, `sql-quiet-corrected-20261028-120911.jsonl`, `sql-concurrent-20261028-121131.jsonl`, `remediation-diagnostics-summary.json`, `remediation-logout-estimated-plan.xml`, command logs above. Initial collector failure and a parameterized SHOWPLAN attempt returning no scalar plan were corrected/replaced with validated collection/literal-equivalent estimated plan; neither is counted as app failure or root-cause evidence.

## Reproduce / collect without weakening authentication

From OpsPilot, terminal1:

```powershell
./scripts/Watch-AuthenticationSql.ps1 -DurationSeconds 150 -Label repro
```

Terminal2 (new disposable database, generated credentials only):

```powershell
./scripts/Test-LocalAuthentication.ps1 -LogoutCycles 10
```

For the realistic concurrent mix also run `dotnet test OpsPilot.sln --no-build` from OpsPilot and `npm test` from supportpilot-client. Save each run's console output and copy `.test-artifacts/api.log`/api-error.log immediately afterward; these generic server logs are reused by the smoke script and truncated on its internal API restart. Do not run against production or replace the generated test connection/credentials with production values. The collector is specifically local and name-scoped; it does not inspect arbitrary application records.

If failure recurs, correlate UTC endpoint/request duration and SQL connection/SPID with wait/blocker/transaction state, resource deltas and a separately approved scoped Attention/completion event trace. Use metadata-only events where possible; sanitize parameters/tokens before sharing any diagnostic artifact. Snapshot/log timestamps alone do not prove a blocker. Do not increase timeouts, swallow errors, clear cookies after failed revocation, or add automatic retries to turn a failure into a pass.

Microsoft reference guidance: [query timeout diagnosis](https://learn.microsoft.com/troubleshoot/sql/database-engine/performance/troubleshoot-query-timeouts) distinguishes command cancellation/timeout from connection failures and describes correlated Attention/completion evidence. [Blocking diagnosis](https://learn.microsoft.com/en-us/troubleshoot/sql/database-engine/performance/understand-resolve-blocking) describes contemporaneous DMV/head-blocker capture. These support the diagnostic method, not a finding that this historical event was caused by blocking.

## Outstanding acceptance / disposition

Supported remaining browser paths executed: Tester Ready for Test→Testing→Done with notes while title/assignment/priority stayed disabled; Tester Resolved→Closed issue and Include closed filter; managing PM create/edit/archive project and Admin provisioning denial. Same DB/key API restart preserved archived project, Done task, Closed issue/notes and authenticated session. No warning/error entries returned in current browser console capture. Screenshots remediation-tester.jpg, remediation-pm.jpg, remediation-persistence.jpg. This is targeted follow-up coverage; the broader increment9 browser run remains separately recorded.

Sources/React DevTools Components/Profiler/Redux extension panels and browser request-blocking APIs are not exposed by the current in-app browser; native app surfaces are disabled. Existing guide contains manual exercises. Project dates and project-list search/filter/sort/pagination are confirmed absent in source/API/UI and cannot pass acceptance as implemented. No unrelated feature expansion was made. Production HTTPS/device/accessibility/load/backup/identity-lifecycle acceptance remains unverified. Resolve requirements or explicitly approve changed scope; do not infer sign-off.

**Final disposition: HOLD. Root cause not established, no justified production fix, original-spec and manual acceptance gates remain open.**



## Final capture window addendum

A sixth full smoke run passed with corrected90s capture explicitly covering its logout phase. Observer UTC06:57:11.522–06:58:41.376; smoke output file UTC06:57:08.740–06:57:45.489 (first3s startup predated observer connection).340 samples,13 request observations,max32ms,no positive blockers/no AuthSessions batch sampled,max collection97ms. Its retained server log has14 successful revocation updates,max3ms. The zero sampled session batches reflect250ms interval vs short commands, not proof of no waits historically. Evidence: sql-quiet-complete-20261028-122711.jsonl and remediation-diagnostics-quiet-complete-summary.json; remediation-api-quiet-complete.log/-server.log.

Final count:6 complete API/restart runs,84 retained successful revocation updates; no unforced timeout reproduced. The earlier bounded quiet/concurrent windows are documented as partial. HOLD and unknown root cause remain unchanged.
