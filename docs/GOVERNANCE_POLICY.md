# Governance policy — increment 5 (before implementation)

GovernanceReview belongs to one project: title (160), description (2000), scheduled date, actual review date, eligible member owner, up to 50 distinct eligible member participants, status, server creator/timestamps and SQL rowversion. Participants are an attendance/coordination list, not a permission grant. Ownership does not grant project management. Existing project membership remains the read boundary.

GovernanceDecision belongs to a review (and its project through that review): decision text (2000), rationale (2000), authenticated decision-maker and server UTC decision date. Decisions are append-only; corrections are a subsequent decision explaining the correction. They may reference an existing task, issue and/or risk from the same project. No invented audit/decision model already exists in this repository.

GovernanceAction is a review follow-up commitment: description (1000), eligible member owner, due date, status, completion details (2000), timestamps and rowversion; optional same-project task/issue/risk links. It records governance accountability, not a second task implementation workflow. Link an existing task when execution needs the task module; no task/issue/risk is copied or automatically changed.

GovernanceHistory is append-only through the API: review/project scope, authenticated actor ID and email snapshot, UTC timestamp, action, affected record type/ID and JSON before/after snapshots. Every successful review create/edit/transition, decision addition and action create/edit/transition writes history in the same transaction. Failed writes add no history. There is no API to rewrite/delete history or decisions. Existing administrative project DELETE retains its cascade semantics, including governance/history; this is application history, not an externally immutable regulatory ledger.

## Permissions

| Operation | Admin | Managing PM | Other PM / Developer / Tester member |
|---|---|---|---|
| View review/decisions/actions/history | All projects | Member projects | Member projects |
| Create/edit/schedule/start/complete/cancel review, owner/participants | Yes | Yes | No |
| Record a decision during In Progress review | Yes (maker=self) | Yes (maker=self) | No |
| Create/assign/edit/cancel action | Yes | Yes | No |
| Update action progress/completion details | Yes | Yes | Current action owner only |

Managing PM means current Project Manager role plus CanManage membership. Admin needs no membership for administrative access but assigned owners/participants must be eligible same-project members. No role gains access by guessing IDs. Missing/hidden IDs and project filters return 404; forbidden fields/transitions 403. All APIs use existing cookie authentication, CSRF and no-store behavior. Parent/project are immutable. Archived projects and terminal reviews are read-only.

## Lifecycle and integrity

Review starts Draft. Draft -> Scheduled or Cancelled; Scheduled -> In Progress or Cancelled; In Progress -> Completed or Cancelled. Same status may be retained for edits. Scheduled/In Progress/Completed require scheduled date. In Progress/Completed require review date (not future, >= scheduled date). Completion needs at least one recorded decision and no outstanding actions. Cancellation requires all actions Completed/Cancelled first. Completed/Cancelled are terminal retained history; no hard-delete/reopen endpoint.

Actions may be created while Draft/Scheduled/In Progress and start Open. Open -> In Progress/Completed; In Progress -> Open/Completed. Manager may also cancel Open/In Progress. Completed/Cancelled are terminal. Completion requires nonblank completion details and sets completion UTC timestamp; cancellation requires nonblank details as well. Only managers change description/owner/due date/links; owners preserve those fields and may update details/progress. Decision creation requires In Progress. Scheduled/review/due dates are ISO calendar dates; due date is required and may be past (overdue). Outstanding means Open/In Progress; overdue means outstanding with due date before today's UTC date. API returns outstanding/overdue flags and UTC as-of date; UI displays those flags.

Positive references, required non-whitespace fields, maximum lengths and date ordering are validated. All owners/participants must be unlocked supported-role project members; new task links must be active, new issue/risk links non-Closed. Existing historical links may remain. Links are checked after scope authorization, within serializable transactions. Nonterminal review owners/participants and outstanding action owners block membership removal until reassigned/removed/finished. Terminal review/action history survives membership removal.

All mutations require current parent review rowVersion; action updates also require the action rowVersion. Child writes touch the parent timestamp/version so completion/decisions/actions serialize against review edits. Stale or database races return 409; clients keep drafts and explicitly reload. No blind retry. Project deletion cascades reviews, children, participants and history; linked business records and Identity FKs restrict independent deletion. No new dependencies. Releases and dashboard remain outside scope.
