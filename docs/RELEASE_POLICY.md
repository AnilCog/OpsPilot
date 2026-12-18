# Release policy — increment 6 (before implementation)

## Reconciliation with original specification

SPECIFICATION.md Module 5 requires release records, attached release notes/supporting evidence, approval requests/decisions, deployment status and history. Implement notes and HTTPS evidence references stored with the release (no file-upload subsystem), manual release recording with deployment evidence, and transactional history. OpsPilot has no CI/deployment/test-run integration: it cannot certify external tests, inspect evidence URLs or execute deployment. Tester approval is a human attestation over recorded evidence. Dashboard and unrelated React lessons remain outside this increment.

## Model and lifecycle

ReleaseRecord: immutable project, name160, version80 (letters/numbers/dot/underscore/plus/hyphen; unique per project, including cancelled versions), description2000, eligible member owner, required planned calendar date, releaseNotes4000, testingEvidence2000, evidenceLinks2000 (up to five absolute HTTPS URLs without credentials), creator/time, status, approval round/requestor/time/readiness fingerprint, actual server release timestamp, deployment reference500/comment2000 and SQL rowversion. Actual release date derives from server UTC release timestamp. Included tasks/issues/risks are FK join rows to existing records (up to 100 distinct positive IDs per type); no copies or automatic work changes.

ReleaseApproval: release, round, slot (Tester or Project Manager), named eligible approver, Pending/Approved/Rejected/Withdrawn, requestor/time, decision actor/time/comment. Unique release+round+slot and release+round+approver prevent duplicate slots/persons. Once Approved/Rejected, a decision cannot change. Pending requests may be withdrawn on rejection/revision/cancellation; all rounds remain visible.

ReleaseHistory: release-owned append-only API history with authenticated actor/email snapshot, UTC time, action, affected record ID/type and before/after JSON snapshots, committed in the same transaction. Requested/decided/released snapshots retain fingerprint and loaded included work status/versions/testing notes for historical evidence review. GovernanceHistory is review-owned, so it is not repurposed or linked to fake governance reviews. Both use the existing explicit snapshot pattern. Project deletion retains the existing cascade semantics, including release history; this is application history, not an external immutable audit ledger.

States: Draft -> Pending Approval (request); Pending Approval -> Approved when both slots approve, or Rejected on either rejection. Pending Approval/Approved/Rejected -> Draft only through explicit revision (withdraw pending requests; old decisions retained and become ineffective). Managers may cancel any nonterminal state, with reason. Approved -> Released only through release command. Released/Cancelled are terminal. Editable content/links only in Draft. Clients cannot set state, actual date, approver/decision actor, history or readiness fingerprint through ordinary edits.

## Readiness and change invalidation

Readiness is checked from SQL at request, every affirmative approval and final release within serializable transactions:
- Active (non-Archived) project, eligible current owner, planned date, nonblank release notes/testing evidence and at least one valid supporting HTTPS reference.
- At least one included task; each must belong to the project, be unarchived, Done and have nonblank TestingNotes. This checks recorded workflow/evidence, not actual CI results.
- Every included issue is Closed. Project-wide High/Critical severity issues must be Closed (Resolved still requires verification/closure), even when omitted from the release.
- Included and project-wide Critical risks (score >=17) must be Accepted or Closed. Lesser risks may be included with their current documented disposition.
- All included records must remain in the same project; new archived task links are rejected, historical links may remain for viewing but block readiness.

A SHA-256 fingerprint of editable release fields and included record IDs/SQL rowversions is stored per approval request. Changes to included work invalidate the round, even when resulting statuses still look ready. New project blockers are independently rechecked. Content changes require revision and a fresh round. Final release also requires two current-round Approved decisions, unchanged fingerprint, currently eligible approvers and actor separation. No bypass for Admin. Failed checks return 409 with readiness details; no state/history change and no blind retry.

## Authorization matrix

| Operation | Admin | Managing PM | Other member PM / Developer / Tester |
|---|---|---|---|
| View release/readiness/approvals/history | All projects | Member projects | Member projects |
| Create/edit Draft, request/revise/cancel | Yes | Yes | No |
| Tester decision | Only if independently has Tester role and is named eligible approver | Same role rule | Named Tester only |
| PM decision | Only if independently has PM role, management membership and is named | Named managing PM only | No |
| Record Released | Yes, if not a current-round approver | Yes, if not a current-round approver | No |

Managing PM requires global PM role plus CanManage membership. Viewing, release ownership or Admin role alone never permits approving. Two approvers are distinct, unlocked same-project members in the exact slots; PM slot requires management membership. Neither approver can be release creator, owner or round requestor. Releaser cannot be either current-round approver. Comments are required for approval/rejection, revision/cancellation and release; release also requires an HTTPS deployment reference. Approval requester/date and decision actor/date are server controlled. A named eligible approver may reject even if readiness has deteriorated; affirmative approval remains blocked. Rejection immediately sets Rejected and withdraws other pending requests; remediation/revision and a new round are mandatory.

All reads/writes scope through existing ProjectAccess before returning related details. Missing/hidden IDs and project filters return 404; forbidden role/actor/field operations 403; input/reference errors 400; stale/lifecycle/readiness/duplicate decisions 409. JWT HttpOnly cookies, CSRF, no-store/session expiry and role policies remain unchanged. Every mutation requires current release rowversion; approval decision also requires approval rowversion. Child decisions touch the release, coordinating simultaneous votes/revisions/release. Membership removal is blocked by nonterminal release ownership and current Pending/Approved approver commitments while the release is Pending Approval/Approved. Role/management/lockout changes are rechecked and can invalidate eligibility; revise to nominate replacements.

Filters: project, status, owner, planned release date from/to; retained actual UTC release date from/to. Frontend displays server readiness reasons, both required slots, current/previous rounds and history. No hard-delete or reopen terminal record endpoint, deployment automation, file upload or dashboard work.


