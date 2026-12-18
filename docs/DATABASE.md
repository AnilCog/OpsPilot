# Database — increment 3

SQL Server / EF Core 10.0.14. Existing Identity/AuthSessions and project/task tables remain. Apply migrations using configured connection (environment or local user-secrets):

```powershell
dotnet tool restore
dotnet ef database update --project OpsPilot.Api
dotnet ef migrations has-pending-model-changes --project OpsPilot.Api
```

Do not use EnsureCreated or regenerate InitialCreate. Existing accounts and signing configuration remain valid.

## Schema

- Projects: existing Id, Name, Description, OwnerName, Status, CreatedAtUtc; name index. OwnerName is display text.
- ProjectMembers: composite primary key (ProjectItemId, UserId), CanManage, JoinedAtUtc. Project FK cascades on project deletion; Identity user FK restricts deletion. Membership never grants a global role. Non-Admin PM management requires both CanManage and current global PM role.
- Tasks: existing Id, ProjectItemId, Title, Description, Status, Priority, CreatedAtUtc; added nullable CreatedByUserId, AssigneeId and DueDate (SQL date), TestingNotes (2000), UpdatedAtUtc, IsArchived, ArchivedAtUtc, RowVersion (SQL rowversion). User FKs restrict deletion; project FK retains existing cascade behavior. Indexes on assignee/creator and (ProjectItemId, IsArchived, Status).
- Identity tables: password hashes, normalized identifiers, lockout/stamps, roles/user roles and Identity support tables. No plaintext passwords.
- AuthSessions: random session ID, UserId, expiry, revocation; no raw JWTs.

Tasks reference Identity users, not a membership row, so historical archived assignments/creators can be retained after membership removal. The API enforces current same-project eligible membership for assignment and blocks membership removal while unarchived assignments remain. Serializable transactions coordinate the check with task writes. Unsupported direct database writes bypass application rules and are not an authorized provisioning path.

## Migration / existing data

`20261027115725_AddTasksAndMembership` adds task fields and membership, replaces the old single-column task project index with a composite index, and backfills UpdatedAtUtc=CreatedAtUtc for existing tasks. Existing IDs, titles, descriptions and creation dates survive; unknown creators remain null. No membership or identity is invented from OwnerName. Legacy projects without members are Admin-only until explicitly assigned.

The upgrade test creates the previous schema, inserts a legacy project/task, migrates to current and asserts content/timestamps/rowversion/no fabricated memberships. Clean SQL test databases apply all three migrations. The migration was also applied to existing OpsPilotDb.

The rowversion value is database-generated, changes on each write and is serialized as base64. Client edits/archive submit their last version; EF conditional updates prevent lost writes and return 409 on races. A separate simultaneous-editor integration test confirms exactly one update wins.

## Verification data

Integration databases use random OpsPilot_AuthTests_, OpsPilot_UpgradeTests_ or OpsPilot_AuthSmoke_ names. Tests verify the expected generated name before deleting their own database. The smoke test uses random credentials/keys in memory, stops its hidden API process and removes the database. It does not seed a fixed account into OpsPilotDb.

Do not roll back the new migration on a populated database without a reviewed backup: Down removes the newly introduced task/member data.

Reference: [EF Core concurrency guidance](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) informed the SQL rowversion/conditional-update approach.

## Increment 4 schema / upgrade

`20261027124855_AddIssuesAndRisks` adds Issues and Risks; it preserves existing records and memberships. OpsPilotDb now has all four migrations. Issues store required ProjectItemId/ReporterId, optional WorkTaskId/AssigneeId, classification, status, dates/notes/timestamps and RowVersion. Risks store required ProjectItemId/OwnerId/CreatedByUserId, optional WorkTaskId, assessment, plans, dates/status/timestamps and RowVersion. Score is persisted computed `[Probability] * [Impact]`; SQL check constraints enforce both inputs 1–5. API and UI use canonical levels from RiskRules/GET risks/scale. Project/status/classification or score indexes support scoped filters; user/task FKs are indexed.

Project FKs cascade; task and Identity FKs restrict. Actual SQL tests verify project deletion with linked tasks/issues/risks. Same-project links/current eligible users are validated transactionally, and active issue/risk assignments block membership removal. Closed historical references can survive removal. The upgrade integration test applies latest schema and confirms existing legacy project/task content survives, with initially empty Issues/Risks. New records have database-generated 8-byte rowversion. Wrapped SQL deadlock victims return 409 without automatic retries. Apply with the existing `dotnet ef database update --project OpsPilot.Api`; do not reset the database. Down drops the new records: back up before any rollback.

## Increment 5 schema / upgrade

`20261027135553_AddGovernance` adds GovernanceReviews, GovernanceParticipant, GovernanceDecisions, GovernanceActions and GovernanceHistory. Existing project/task/issue/risk/Identity data is not rewritten. The migration is applied to OpsPilotDb; all five migration-history rows were confirmed with sqlcmd. New development/disposable databases apply all five migrations. Upgrade with the existing connection and `dotnet ef database update --project OpsPilot.Api`; keep accounts/signing key, do not reset the database.

Reviews have project FK, owner/creator Identity FKs, title160/description2000, nullable SQL date scheduled/review dates, status20, UTC creation/update timestamps and SQL rowversion. Participants have a composite (GovernanceReviewId,UserId) PK. Decisions store review FK, text/rationale2000, maker Identity FK/server UTC timestamp and nullable existing task/issue/risk FKs. Actions store review FK, description1000, owner Identity FK, required due SQL date/status20/details2000, timestamps/completed timestamp, rowversion and optional existing work FKs. History stores review FK, actor Identity FK/email snapshot, timestamp, action/type/affected ID and JSON before/after text. Indexes cover project/status/schedule, review/status/due date and review/history timestamp; user/business FKs are indexed.

Project → review → children/participants/history cascades; Identity and linked business FKs restrict. Real SQL tests confirm project deletion still cascades even with linked business records. Review/activity rows are retained by cancellation/completion; no per-review hard delete. Application history is append-only via API but inherits administrative project deletion, rather than claiming regulatory immutability. Down drops governance/history: back up before any rollback.

Serializable writes validate references/membership and coordinate parent completion with child writes. Every child mutation updates parent rowversion; action edits additionally condition on their rowversion. History is inserted in the same transaction after generated affected IDs exist; rollback removes both if anything fails. Membership removal is blocked for active review ownership/participation or outstanding action ownership. Terminal references/history remain after removal. The upgrade integration test applies latest schema to a legacy project/task database and confirms preserved content/timestamps/no invented membership, with initially empty governance/history.

## Increment 6 schema / upgrade

`20261027141947_AddReleasesAndApprovals` adds Releases (ReleaseRecord), ReleaseApprovals, ReleaseHistory, ReleaseTask, ReleaseIssue and ReleaseRisk. Existing business tables are not rewritten. It is applied to OpsPilotDb; sqlcmd confirms all six migrations. New/disposable databases apply all six. Keep accounts/key/connection and use `dotnet ef database update --project OpsPilot.Api`; no reset or initial provisioning is needed. Down drops release/approval/history data: back up before rollback.

Releases stores project/name160/version80/description2000/owner/planned SQL date/notes4000/testing evidence2000/HTTPS references2000/status20, creator/requestor Identity FKs, round/time/fingerprint64, actual release UTC time/deployment reference500/notes2000, timestamps and rowversion. Version is unique per project under database collation. ReleaseApprovals stores release/round/slot20/approver, status20, requestor/time, nullable decision actor/time/comment2000 and rowversion; unique (release,round,slot) and (release,round,approver). ReleaseHistory stores release/actor/email snapshot/time/action/type/affected ID/comment and before/after JSON. Join rows use composite release+work PKs and existing task/issue/risk FKs. Indexes cover project/status/planned date, history release/time and FK lookups.

Project → release → approvals/history/joins cascades; linked business/Identity FKs restrict. Real SQL tests verify project deletion with each linked type and release history. History is append-only via API but inherits project deletion, not external immutable retention. GovernanceHistory remains review-owned; release history does not fabricate governance reviews or refactor previous modules.

Serializable request/vote/release transactions read current project/member/role/work/blocker data. SHA-256 fingerprint covers editable release content and included SQL rowversions. History for requested/decided/released states retains fingerprint and loaded work evidence snapshots. Child decisions also update the parent rowversion; partial/duplicate decisions and stale commands cannot commit. Membership removal checks nonterminal owners/current active approval commitments; final release rechecks eligibility even after role/management/lockout changes. Upgrade tests preserve legacy project/task content while adding initially empty releases/approvals. Existing module regression tests run against the complete schema.

## Increment 7 — derived dashboard queries

No dashboard table, index, snapshot cache or migration was introduced. Existing project/work/member/status/history indexes support the scoped projections. EF pending-model check reports no change; database update confirms OpsPilotDb already current with all six migrations. Dashboard counts and readiness are derived on request; restarting the API recomputes from the same persisted records, as verified by live smoke.

ReleaseReadiness centralizes the eight existing data checks in an SQL projection shared with release commands. Status/member/work checks stay in SQL; projected HTTPS reference strings use the same exact ReleaseRules validation. A binary-collation LIKE character class matches .NET whitespace handling for notes/evidence; SQL tests include tabs/newlines/nonbreaking/em-space inputs. This avoids a different dashboard approximation of release readiness. Fingerprint/current approval checks remain in release commands. No existing module records are rewritten.

Dashboard SQL uses aggregates and correlated subqueries, bounded project/highlight/history projections and a slim readiness projection; no graph Includes or per-row database roundtrips. History candidates are scoped before limiting, then merged deterministically. A serializable read transaction provides consistent membership/aggregate/highlight reads without requiring a database snapshot-isolation configuration change. Command-count tests stay within a fixed bound as project scope grows; this is not a production-volume load benchmark.

## SQL login configuration

For the user-selected SQL Server authentication setup, see SQL_SERVER_AUTHENTICATION.md. Supply User Id/Password in local user-secrets/environment, omit Integrated Security, apply existing migrations to that selected development database and restart the API. Setup no longer defaults to LocalDB. Historical LocalDB verification and isolated SQL test configurations do not certify the new server connection. No schema or data transfer is performed by changing the connection.
