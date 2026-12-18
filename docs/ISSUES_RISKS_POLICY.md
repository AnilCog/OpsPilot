# Issues and risks — increment 4 policy (recorded before implementation)

## Scope and authorization

All reads are scoped through ProjectAccess: Admin sees all projects; other recognized roles require project membership. Hidden/missing issue, risk or project IDs return 404. User/task references are checked only after resource authorization. Existing JWT, CSRF, no-store and rowversion patterns remain.

| Action | Admin / managing PM | Other member PM | Developer member | Tester member |
|---|---|---|---|---|
| View issues/risks | Authorized projects (Admin all) | Member projects | Member projects | Member projects |
| Report issue | Yes | Yes | Yes | Yes |
| Triage/assign issue, category/severity/priority/date/task link | Yes | No | No | No |
| Issue content/resolution notes | Yes | No | Only assigned issues | Notes only while verifying a Resolved issue |
| Resolve issue | Valid transitions | No | Assigned In Progress -> Resolved, with notes | No |
| Verify resolved issue | Yes | No | May return own Resolved issue to In Progress | Resolved -> Closed or Open, with notes |
| Create/assess/assign/accept/close risk | Yes | No | No | No |
| Maintain risk plans/review date | Yes | Only if owner | Only if owner | Only if owner |
| Risk mitigation progress | Valid transitions | Owner Open <-> Mitigating | Owner Open <-> Mitigating | Owner Open <-> Mitigating |

A managing PM needs current global Project Manager role plus CanManage membership. Admin access is explicit even without membership. Reporting permits initial category/severity/priority and date/task link selection, and creates an unassigned Open issue for nonmanagers; triage changes afterward require managers. supplied assignment/status outside that rule is rejected. Reporter/creator/timestamps/score are server controlled. Project association is immutable. Closed records and records under Archived projects are read-only. There is no record hard-delete or reopen-from-Closed operation in this increment.

Issue categories: Bug, Incident, Improvement, Other. Severity/priority: Low, Medium, High, Critical. All issues start Open. Manager transitions: Open -> In Progress/Closed; In Progress -> Open/Resolved/Closed; Resolved -> Open/Closed. Assigned Developer: Open -> In Progress; In Progress -> Resolved; Resolved -> In Progress. Tester: Resolved -> Open/Closed. Keeping current status is permitted for an authorized editor. Resolution notes are required for Resolved or Closed. ResolvedAtUtc reflects current resolution (cleared on reopening); ClosedAtUtc is terminal closure time.

Risks start Open. Manager transitions: Open -> Mitigating/Accepted/Closed; Mitigating -> Open/Accepted/Closed; Accepted -> Open/Closed. Owners can move Open <-> Mitigating, maintain mitigation/contingency plans and review date, but cannot change assessment/content/links/ownership or accept/close. Closure notes are required for Closed.

Assignments/owners must be unlocked recognized-role members of the same project (including Admin if assigned). Optional task must belong to the same project; new links to archived tasks are rejected, existing historical links may be retained. Removal of a member with a non-Closed assigned issue or owned risk is blocked until reassignment/closure. This check uses the same serializable mutation transactions as assignments. Existing project deletion continues to cascade business records; task links use restrictive FKs to avoid multiple cascade paths.

## Risk scoring

Probability: 1 Rare, 2 Unlikely, 3 Possible, 4 Likely, 5 Almost certain.
Impact: 1 Negligible, 2 Minor, 3 Moderate, 4 Major, 5 Severe.
Score = Probability × Impact (integers, 1–25).
Levels: Low 1–4; Moderate 5–9; High 10–16; Critical 17–25. These are this application's assessment categories, not externally certified probabilities or financial estimates.

SQL persists the computed product. API classification/filtering use the same canonical levels. GET /api/risks/scale supplies labels/bounds; UI previews multiply validated values and use those supplied bounds, rather than duplicating thresholds. Saved values display the API result. All 25 combinations are tested against SQL and frontend preview calculations.

## Validation and concurrency

Title <=160 required non-whitespace; description <=1000. Notes/plans <=2000. Dates are nullable ISO calendar dates (past dates allowed). Required risk owner; issue assignee optional. Updates carry the last 8-byte SQL rowversion as base64. Stale/concurrent writes return 409 and keep the UI draft until an explicit reload. Serializable write transactions protect membership/reference checks. No automatic conflict retry or client-controlled identity fields.

Governance, approvals, releases and dashboard changes are outside increment 4.

