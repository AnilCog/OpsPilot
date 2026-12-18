# API — increment 3

Browser base `/api`; development API http://localhost:5080/api. JSON is camelCase. Business endpoints require the JWT cookie; unsafe requests also require antiforgery cookie plus X-CSRF-TOKEN. JWT header transport is not supported. Authentication endpoints are unchanged.

## Session / users

| Method | Path | Access |
|---|---|---|
| GET | /auth/csrf | Public; returns request token and sets antiforgery cookie |
| POST | /auth/login | CSRF + rate limit; email/password; sets HttpOnly JWT cookie, returns user/expiry |
| GET | /auth/me | Recognized role; user/roles/UTC expiry |
| POST | /auth/logout | CSRF; revokes session/deletes cookie, 204; supports expired session |
| GET | /users | Admin; minimal id/email/roles directory, no Identity secrets |
| POST | /users | Admin + CSRF; email, strong password, recognized role; 201 |

## Projects / membership

Project CRUD paths and bodies are preserved. GET /projects returns only visible projects and each response includes canManage; GET /projects/{id} returns 404 for invisible projects. Admin can access all projects; PM requires management membership for PUT/DELETE. POST /projects remains Admin/PM only and atomically grants creator membership (management for PM). Project fields: name/owner required <=120, description <=1000, status Planning/Active/Completed/Archived. Returned creation timestamps are UTC. Task/member collections are not embedded; use their endpoints.

| Method | Path | Access/result |
|---|---|---|
| GET | /projects/{projectId}/members | Visible project; userId/email/canManage/assignable roster |
| PUT | /projects/{projectId}/members/{userId} | Admin; `{ "canManage": false }`; upsert, 204 |
| DELETE | /projects/{projectId}/members/{userId} | Admin; 204 or 409 if unarchived tasks still assigned |

CanManage=true requires global Project Manager role. Invalid member user returns 400; absent project/member returns 404. Admin bypass is explicit, not a membership inferred from a name.

## Tasks

| Method | Path | Access/result |
|---|---|---|
| GET | /tasks | Visible project scope; active tasks by default |
| GET | /tasks/{id} | Visible project scope; includes archived; 200/404 |
| POST | /tasks | Admin/managing PM; validated project/member assignment; 201 + Location |
| PUT | /tasks/{id} | Per field/assignment/membership policy; full editable body + rowVersion; 200 |
| POST | /tasks/{id}/archive | Admin/managing PM; `{ "rowVersion": "<base64>" }`; 200 archived task |

Filters can combine `projectId`, `assigneeId`, `status`, `priority`, `includeArchived=true`. AssigneeId=unassigned selects null assignees; otherwise use a user ID. A guessed/invisible project filter returns 404; unscoped lists always filter membership. Unsupported filter statuses/priorities return 400.

Create body:

```json
{"projectItemId":1,"title":"Build login screen","description":"Implementation","assigneeId":"identity-user-id","status":"To Do","priority":"High","dueDate":"2026-12-01","testingNotes":""}
```

Title is required non-whitespace, <=160. Description <=1000, testingNotes <=2000. Statuses: To Do, In Progress, Ready for Test, Testing, Done. Priorities: Low, Medium, High, Critical. DueDate is a nullable ISO calendar date; past dates are allowed to represent overdue work. AssigneeId may be null; a non-null value must reference an unlocked recognized-role member in this project. Project must exist and be authorized; it cannot change on update. Creator/timestamps/archive flags are server controlled.

Responses include id/projectItemId/projectName, editable fields, assignee/creator IDs and emails, UTC creation/update/archive timestamps, isArchived, base64 rowVersion and permissions:

```json
{"canManage":false,"canEditContent":true,"canTest":false,"allowedStatuses":["To Do","In Progress"]}
```

Permissions describe the current actor and record; they are enforced again on writes. PUT submits all editable fields plus the last returned rowVersion (8 bytes encoded as base64). Nonmanagers must preserve fields they cannot edit; forbidden changes return 403, not silent ignoring. Refer to MEMBERSHIP_POLICY.md for exact transitions. Missing/invalid rowversion returns 400, stale version 409. Do not automatically retry with a new version without reviewing current data.

There is no task move, restore or hard-delete endpoint. Archived tasks and tasks under archived projects are read-only. Existing project DELETE still cascades to its tasks and membership.

## Status codes and security

401 missing/expired/invalid/revoked authentication; 403 wrong global role, insufficient project management or forbidden task field/transition; 404 missing/invisible resource; 400 input/reference/CSRF error; 409 stale edit, archive restriction, active-assignment removal block or database race; 429 login rate limit. Protected requests run authorization before controller validation; do not depend on distinguishing existence from access denial.

Responses are no-store. `/health` is public outside /api and reports process availability. Development Swagger requires authentication. SQL persistence and concurrency use EF migrations and serializable mutation transactions; membership changes take effect on subsequent requests. No names or client permissions are accepted as access grants.

## Issues and risks

See ISSUES_RISKS_POLICY.md for the exact role/field/transition matrix. GET/POST `/issues`, GET/PUT `/issues/{id}`, GET/POST `/risks`, GET/PUT `/risks/{id}`, and GET `/risks/scale` are authenticated. All record queries scope project membership before returning records. Detail responses include current actor permissions and rowVersion. Closed records default out of lists; `includeClosed=true` or explicit `status=Closed` includes them.

Issue body example (PUT also requires returned rowVersion):
```json
{"projectItemId":1,"workTaskId":null,"title":"Timeout","description":"Investigate","category":"Incident","severity":"High","priority":"Critical","status":"Open","assigneeId":null,"targetResolutionDate":"2026-12-01","resolutionNotes":""}
```
Filters: projectId, status, severity, priority, assigneeId (user ID or unassigned), includeClosed. All members may submit initial classification on an Open unassigned report; triage changes/assignment afterward require management.

Risk body example:
```json
{"projectItemId":1,"workTaskId":null,"title":"Capacity shortfall","description":"Assessment","probability":3,"impact":4,"ownerId":"member-user-id","status":"Open","mitigationPlan":"Scale out","contingencyPlan":"Fail over","closureNotes":"","reviewDate":"2026-12-01"}
```
Filters: projectId, status, ownerId, riskLevel (Low/Moderate/High/Critical), includeClosed. Scale metadata returns min/max, formula, probabilityLabels, impactLabels and levels with name/min/max. Creation is Open only. Identity/timestamps/score are not client-editable. Plans/notes ≤2000, description ≤1000, required title ≤160; ISO dates nullable. Invalid references 400; forbidden field/transition 403; invisible/missing resource 404; stale/terminal/archived/concurrent write 409. Closure requires notes. No DELETE/archive endpoint; Closed is terminal retained history.

## Governance reviews, decisions, actions and history

The exact ownership and transition matrix is in GOVERNANCE_POLICY.md. Every endpoint is authenticated and project scoped; a guessed hidden review/project returns 404. Full detail includes participants, decisions, actions, permissions, rowVersion and asOfDate. Action responses include outstanding/overdue flags and their own rowVersion/permissions. List returns summary counts. GET `/api/governance/reviews` accepts projectId/status/ownerId/actionOwnerId/outstandingOnly/overdueOnly. actionOwnerId selects reviews with that user's outstanding actions. Filters combine; terminal reviews remain visible.

Create POST `/api/governance/reviews` (201 + Location):
```json
{"projectItemId":1,"title":"Delivery review","description":"Evidence and controls","ownerId":"member-id","participantIds":["another-member-id"],"scheduledDate":"2026-10-26","reviewDate":null,"status":"Draft"}
```
PUT `/{id}` uses the same fields plus returned `rowVersion`. Project is immutable. Draft → Scheduled → In Progress → Completed; cancellation is available from any nonterminal state. Scheduled date is required from Scheduled onward, actual review date from In Progress onward (not future and >= scheduled date). Complete requires a decision; all actions must be finished before complete/cancel. Participants are distinct eligible members, max 50. Ownership/participants grant no extra management permission.

POST `/{id}/decisions` during In Progress:
```json
{"decisionText":"Proceed with controls","rationale":"Evidence reviewed","workTaskId":1,"issueItemId":null,"riskItemId":null,"reviewRowVersion":"<base64>"}
```
Decision maker/date are server controlled; decisions are immutable through the API. Add corrective decisions instead of rewriting. POST `/{id}/actions`:
```json
{"description":"Obtain evidence","ownerId":"member-id","dueDate":"2026-11-01","status":"Open","completionDetails":"","workTaskId":1,"issueItemId":null,"riskItemId":null,"reviewRowVersion":"<base64>"}
```
PUT `/{id}/actions/{actionId}` uses the same body plus action `rowVersion`. Owners preserve description/assignment/due date/links and can update details/status Open ↔ In Progress → Completed. Only managers cancel/reassign/edit metadata. Completion/cancellation details are required. Decisions/actions can link all three existing business types; new links must be active same-project records, existing historical links may remain. Linked records are not mutated. Child POSTs return 201 and updated full review; action PUT returns 200 full review. Every child mutation changes review rowVersion, so replace the parent version after each response.

GET `/{id}/history` returns id, actorId/actorEmail, occurredAtUtc, action, recordType/recordId and beforeJson/afterJson. There is no history/decision rewrite or governance deletion endpoint. Snapshots capture editable content, links and identities without serializing Identity entities. History and mutation commit together under a serializable transaction. Existing Admin project deletion still cascades governance/history. This is application history, not a separately retained compliance ledger.

Validation: nonblank title <=160, review description/decision text/rationale/details <=2000, action description <=1000, eligible same-project users, valid ISO dates. Action due date required; overdue calculated against UTC asOfDate. 400 invalid input/reference/date; 403 role/field/transition; 404 missing/hidden; 409 stale rowversion, terminal/archived write, blocked review closure or membership removal. Anonymous requests return 401; unsafe requests require the existing CSRF header/cookies.

## Releases and approval rounds

See RELEASE_POLICY.md for lifecycle, readiness and separation rules. GET `/api/releases` accepts projectId, status, ownerId, plannedFrom/plannedTo and releasedFrom/releasedTo (ISO dates, inclusive ranges; actual release dates evaluated in UTC). Hidden project filters return 404; unsupported status/reversed ranges 400. Scoped list includes status, owner, planned date, UTC releasedAtUtc and approvalRound.

POST `/api/releases` creates Draft (201 + Location); PUT `/{id}` edits Draft only and requires returned rowVersion:
```json
{"projectItemId":1,"name":"Delivery","version":"1.0.0","description":"Scope","ownerId":"member-id","plannedDate":"2026-12-01","releaseNotes":"Changes","testingEvidence":"Recorded test report","evidenceLinks":"https://example.test/evidence","taskIds":[1],"issueIds":[],"riskIds":[]}
```
Name required ≤160; version required ≤80, letters/numbers/dot/underscore/plus/hyphen, starts alphanumeric, unique per project. Description/testingEvidence/evidenceLinks ≤2000; releaseNotes ≤4000. Planned date and eligible same-project owner required; past dates allowed. Up to 100 distinct positive IDs per linked type; new task links must be unarchived. Closed issues/risks may be linked for release evidence. Supporting references are up to five absolute HTTPS URLs without credentials, one per line; Draft may omit evidence but readiness then fails. Project is immutable; state/actor/timestamps/fingerprint/history are server controlled.

GET `/{id}` returns full detail: current readiness/check reasons, fingerprintMatches/approversValid/mandatoryApprovalsComplete, included work/testing notes, all approval rounds/comments/actors/timestamps/versions, actual UTC release date/deployment evidence and actor-specific permissions. Readiness is current, not a claim that future changes undo an already recorded Released state. GET `/{id}/approver-options` is manager-only and lists eligible same-project Tester/managing-PM slots excluding creator/owner/current requestor. Membership/view/Admin access alone grants no decision permission.

POST `/{id}/request-approvals`:
```json
{"rowVersion":"<base64>","testerId":"tester-member-id","managerId":"managing-pm-member-id"}
```
Requires Draft, SQL readiness and two distinct eligible people separate from creator/owner/requestor. Creates two Pending requests in a new round and stores the evidence fingerprint. POST `/{id}/approvals/{approvalId}/decision`:
```json
{"rowVersion":"<release-base64>","approvalRowVersion":"<approval-base64>","decision":"Approved","comment":"Evidence verified"}
```
Only named current eligible approver; decision is Approved or Rejected, nonblank comment ≤2000. Duplicate/conflicting/replayed decisions fail 409. Affirmative approval requires current readiness/unchanged fingerprint/current eligibility. Rejection remains available if readiness deteriorates; it sets Rejected and withdraws other pending requests. Actor/time are server supplied. Both approvals set Approved; neither approver can record Released.

POST `/{id}/revise` or `/{id}/cancel`: `{"rowVersion":"<base64>","comment":"Reason"}`. Revision from Pending Approval/Approved/Rejected returns Draft and invalidates the round; content edits and new approvers require a new round. Prior decisions remain immutable/visible. Cancellation allowed only nonterminal. POST `/{id}/release`:
```json
{"rowVersion":"<base64>","comment":"Deployment evidence reviewed","deploymentReference":"https://example.test/deployment/123"}
```
Requires a managing actor distinct from both approvers, Approved status, two current Approved decisions, current approver eligibility, current SQL readiness and unchanged fingerprint. Reference is required absolute HTTPS without credentials ≤500. Records server UTC actual release timestamp/date and notes; executes no external deployment. Released/Cancelled are terminal. All lifecycle/decision commands return updated full detail and current versions.

GET `/{id}/history` returns actor/email/time/action/record type+ID/comment/beforeJson/afterJson. Approval/request/release snapshots include evidence fingerprint and loaded included-work status/versions/testing notes. API history and decisions cannot be rewritten. All mutations and history are atomic; failed writes leave no history. Parent rowversion serializes decisions/revision/release; decision rowversion prevents duplicate votes. Membership removal blocks nonterminal owner and current Pending/Approved approver commitments. Project DELETE retains existing cascade semantics, including history.

Readiness: active project/current eligible owner; notes/testing evidence/supporting references; at least one included task and all unarchived Done with TestingNotes; all included issues Closed; project-wide High/Critical issues Closed; included and project-wide Critical risks Accepted/Closed. Critical score threshold comes from existing RiskRules. A fingerprint covers editable release fields and included record rowversions; new project blockers are checked separately. External tests/evidence contents are not automatically verified.

Codes: 400 validation/references/CSRF, 401 authentication, 403 wrong actor/role, 404 missing/hidden, 409 stale/invalid lifecycle/readiness/duplicate vote. Existing HttpOnly cookie/no-store/CSRF/session-expiry controls apply. No hard delete, terminal reopen, attachment upload or deployment automation endpoint.

## Dashboard (read only)

`GET /api/dashboard` is authenticated with the existing workspace role policy. Optional projectId is positive; search trims project-name text (max80); windowDays is1–90/default30. Admin scope is all projects; other recognized roles require current membership. Hidden/missing projectId returns404 before computing results; search only intersects the visible scope. Invalid parameters return400; anonymous401. Existing no-store/session authentication applies. No write or synthetic history is produced.

Response metadata: asOfUtc, today, windowEndExclusive, windowLastDateInclusive, windowDays, scope (projectId/search/operationalProjectsExcludeArchived), limits (projects20/highlights10/activity20). All date boundaries use one captured UTC date. Upcoming is inclusive today/exclusive end; destination release-list links use lastDateInclusive because that list accepts inclusive date filters.

Summaries: projects total/active/archived/byStatus; tasks total/open/completed/overdue/completionPercent/byStatus; issues total/open/criticalBlockers/releaseBlockers/byStatus/bySeverity; risks open/unacceptedCritical/byLevel/levelBounds from RiskRules; governance outstandingActions/overdueActions/upcomingReviews/overdueScheduledReviews; releases upcoming/overduePlanned/pendingApprovals/myPendingApprovals/rejectedRounds/currentRejected/readiness. Readiness has candidates/blockedReleases/unmetChecks/byCheck. Category buckets are name/count; known status/severity buckets include zeroes plus Other. Readiness has exactly eight named checks. Empty completionPercent is null, not zero. Counts are full scope despite list caps.

projectHealth returns at most20 name/ID-ordered rows with status, taskTotal/completedTasks/completionPercent, overdueTasks/blockingIssues/unacceptedCriticalRisks/overdueActions and health. Health uses the documented attention predicates, not an opaque score. Highlights contain at most10 overdueTasks/overdueActions/risks/upcomingReviews/upcomingReleases/pendingApprovals each; pending lists put the current actor first and include isMine, without granting approval permission. Activity merges at most20 latest rows per authorized governance/release source into the latest20 stable timestamp/source/ID order, returning actor email/action/parent/project/title/time without comments or JSON snapshots.

Exact numerators/denominators/status/date rules and data gaps are in DASHBOARD_METRICS.md. Operational metrics exclude Archived projects; task metrics also exclude archived tasks. Unresolved issues include Resolved; Accepted risks remain exposure but not unaccepted blockers. Pending counts only current round; rejected rounds count distinct retained release+round across history. Readiness shares ReleaseReadiness projection/evaluation with workflow, independently from approval/fingerprint gates.

Implementation uses SQL grouping, correlated count/EXISTS projections, bounded ORDER BY/TAKE queries, two bounded history projections and one slim per-candidate release-readiness projection. It does not materialize module graphs or execute per-project/release queries. Exact evidence-URL validation runs in memory only on projected strings. A serializable read transaction keeps scoped aggregates/highlights consistent with concurrent membership/work mutations; existing conflict handling can return409 on a database race, and UI provides retry. This is a current-data read, not a historical time-travel snapshot. No schema or chart dependency was added.
