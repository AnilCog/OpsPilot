# Project plan

## Implemented architecture

React App holds controlled form state and edit selection. `src/hooks/useProjects.js` owns project requests, loading/error state and list updates. `src/services/projectService.js` handles fetch and ASP.NET validation errors. Requests reach `ProjectsController`, which validates input and uses asynchronous EF Core operations against SQL Server. Controllers are intentionally small at this stage.

EF migrations manage the schema. Project-to-task/membership deletion cascades; archiving changes a project status and keeps its tasks. HTTP exceptions use ProblemDetails. Identity and AuthSessions now share the SQL context; JWT cookie authentication and role policies protect business controllers. Health reports process availability, not database readiness.

## Delivery phases

| Phase | Current status |
|---|---|
| 0 Inspection | Complete; see ASSESSMENT.md |
| 1 Foundation | CRUD, migrations, builds, SQL persistence and initial tests verified; browser CRUD verification passed |
| 2 Fundamentals | Controlled forms/custom hook/ref focus exist; other lessons pending |
| 3 Authentication | Identity/JWT cookie/CSRF, role policies, protected routes and tests implemented; membership/task policies and SQL tests added in increment 3 |
| 4 Advanced patterns / Redux / storage | Pending |
| 5 Performance / lazy loading | Pending |
| 6 Business modules | Projects, membership, tasks, issues, risks, governance, releases/approvals and scoped dashboard implemented; full specification/learning verification remains pending |
| 7 Final verification | Incremental SQL/component/build/audit/live-restart checks pass; full browser E2E and remaining React topics pending |

## Planned modules

Authentication/users, projects/membership, tasks, issues/governance, releases/approvals, and project health dashboard follow the original specification. Business module increments are implemented; remaining React topics/final verification are still pending; the role matrix in API.md is now implemented. Project owner is currently a display name; it is not an authenticated identity or an access-control rule.

Authentication and role tests are now implemented. Project membership policies are implemented in increment 3; use MEMBERSHIP_POLICY.md for current boundaries. Avoid treating the frontend as an authorization boundary.




## Increment 3 architecture

ProjectAccess centralizes visible-project SQL predicates and membership checks. Project/task controllers apply scoped queries before materializing data. TaskRules describes allowed development/testing transitions; DTOs bind only mutable fields and explicit row versions. DataConflictHandler maps optimistic/concurrent/reference races to 409. Membership mutations are Admin-only; task/project writes use explicit transactions where authorization/assignment checks must stay consistent.

React TasksPage composes useProjects/useTasks/useMembers with the existing AuthProvider and shared credentialed/CSRF HTTP client. Detail actions GET current data before editing. ProjectMembers provides Admin grant/revoke/update flows. No new runtime package was required for this increment.

## Increment 4 architecture / current stopping point

Issues and Risks are implemented with membership-scoped controllers, explicit request DTOs and rowversions. IssueRules/RiskRules define transitions; RiskRules supplies canonical assessment metadata, SQL persists the score, and React uses metadata for classification previews. RecordWorkspace shares form/request lifecycle while issue/risk fields and permissions stay explicit. ProjectAccess validates task links and eligible ownership; membership removal checks now include open issue/risk assignments. The current verified totals are 97 backend and 76 frontend tests. Governance, releases and dashboard remain planned. No browser walkthrough has yet been performed.


## Increment 5 architecture / current stopping point

GovernanceReview owns participants, append-only GovernanceDecision records, follow-up GovernanceAction commitments and append-only GovernanceHistory. Decisions/actions link existing tasks/issues/risks without copying or driving those workflows. GovernanceController uses ProjectAccess scoping/eligibility, explicit DTOs, serializable mutations and parent/action rowversions. Child changes touch the parent, protecting completion/cancellation; history snapshots are committed atomically after generated IDs exist. GovernanceRules centralizes lifecycle transitions. Membership removal checks now include active governance ownership/participation.

GovernancePage/useGovernance composes existing AuthProvider, project/member hooks and shared credentialed/CSRF services with protected routes. It handles review/action forms, decisions, references, history, filters, UTC overdue/outstanding flags and explicit conflict reload. Current totals are 131 backend and 94 frontend tests plus builds/migrations/audits/live-restart verification. No full browser walkthrough. Releases and dashboard were not started.


## Increment 6 architecture / stopping point

ReleasesController composes ProjectAccess, current Identity/member eligibility, ReleaseRules and existing RiskRules bounds. Explicit DTOs separate Draft content from lifecycle/decision commands. ReleaseRecord links existing work through FK joins; approval rounds and release-owned history preserve decisions/evidence without fabricating governance reviews. Serializable readiness/fingerprint checks and parent/approval rowversions protect final release. State/history commit together; old rounds are retained. Release recording is an application attestation, not external deployment automation. Original Module 5 notes/evidence are represented by stored notes and HTTPS references rather than a new upload service.

Protected ReleasesPage/useReleases uses existing project/member/service/CSRF conventions with list/detail/edit/readiness/approval/history controls and explicit conflict reload. Final verification is 179 backend/118 frontend tests, builds, migration/audits/live-restart. No full browser walkthrough. Dashboard, external integrations and remaining React lessons are not marked complete.


## Increment 7 architecture / stopping point

DashboardController projects scoped aggregates, grouped status/risk counts, per-project SQL indicators, bounded highlights and merged existing governance/release activity. It captures one UTC instant/date and uses a serializable read transaction. ReleaseReadiness shares the existing eight data checks with release commands through a slim SQL projection plus exact reference validation, avoiding per-release graph loads and definition drift. TimeProvider/command interceptor support deterministic date/query-count tests. No new database table, migration, runtime library or charting package.

Protected DashboardPage/useDashboard uses current authentication/project hooks, controlled filters, service requests with stale-response guards, semantic count tables and CSS bars, explicit health/denominator explanations and useful scoped links. Existing list screens hydrate only supported URL filters; Projects retains CRUD/auth flows and links to Dashboard in place of the old fake governance-score placeholder. Verification198 backend/134 frontend plus both builds, migration checks/audits/live restart. This completes only increment7; full14 React learning topics and final browser/end-to-end verification remain incomplete and must not be inferred from module delivery.

## Increment 8 architecture / stopping point

All14 React topics have implemented source, tests/practical exercises and final audit in REACT_TOPIC_AUDIT.md; exact mappings/trade-offs/debugging instructions are in REACT_LEARNING_GUIDE.md. The learning route isolates class/HOC/render-prop/PureComponent/forwardRef compatibility examples. Route-local Redux holds meaningful shared learning UI only, preserving business hooks/AuthContext. Existing feature routes now lazy-load behind authorization with Suspense and error recovery. No backend production/schema change.

Final verification:198 backend/187 frontend, both builds, audits, migration checks, live all-module/restart regression and static route/chunk HTTP smoke passed. Manual DevTools/full browser/accessibility/device walkthrough and final E2E remain pending as the next increment. Completion of learning material does not declare the original application complete.

## Increment 9 verification / readiness decision

Core real-browser workflows were exercised with isolated LocalDB and generated accounts: projects/tasks/issues/risks/governance, separated release rejection/revision/approvals/final recording, scoped dashboard and all14 learning selections/examples. Two minimal frontend fixes (mobile module navigation and stable completed debugging announcements) have regression tests. Final totals198 backend/189 frontend, both builds/audits/migration/staticHTTP checks passed; first full live API run failed at logout after workflow/restart checks passed, with SQL timeout. Sequential result is recorded in PROGRESS.md; underlying cause and older login500 remain open.

Readiness HOLD. No broad architecture/schema/dependency change. Original project start/target dates and project-list search/filter/sort/pagination remain missing; evidence file uploads and Redux async wording were adapted/deferred. Full original-spec completion cannot be claimed. Manual DevTools/profiler/chunk-error and remaining browser-role/device/production checks remain pending. RELEASE_READINESS.md is the current acceptance inventory/coverage/failure register, superseding historical stopping-point statements.
