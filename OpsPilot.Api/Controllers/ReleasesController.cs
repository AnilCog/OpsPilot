using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
namespace OpsPilot.Api.Controllers;
[ApiController, Authorize(Policy = AppRoles.Read), Route("api/releases")]
public sealed class ReleasesController(OpsPilotDbContext db, ProjectAccess access, ReleaseReadiness readinessQuery) : ControllerBase
{
    string Actor => User.FindFirstValue("sub")!;
    static DateTime Utc(DateTime date) => DateTime.SpecifyKind(date,DateTimeKind.Utc);
    static DateTime? Utc(DateTime? date) => date.HasValue ? Utc(date.Value) : null;
    IQueryable<ReleaseRecord> Visible() => db.Releases.Where(r => access.Visible(User).Select(p => p.Id).Contains(r.ProjectItemId));
    static IQueryable<ReleaseRecord> Full(IQueryable<ReleaseRecord> q) => q.Include(r => r.Project).Include(r => r.Owner)
        .Include(r => r.Tasks).ThenInclude(l => l.Task).Include(r => r.Issues).ThenInclude(l => l.Issue).Include(r => r.Risks).ThenInclude(l => l.Risk)
        .Include(r => r.Approvals).ThenInclude(a => a.Approver).AsSplitQuery();
    static object Content(ReleaseRecord r) => new { r.Id, r.ProjectItemId, r.Name, r.Version, r.Description, r.OwnerId, r.PlannedDate, r.ReleaseNotes, r.TestingEvidence, r.EvidenceLinks,
        taskIds = r.Tasks.Select(l => l.WorkTaskId).Order().ToArray(), issueIds = r.Issues.Select(l => l.IssueItemId).Order().ToArray(), riskIds = r.Risks.Select(l => l.RiskItemId).Order().ToArray() };
    static object Snapshot(ReleaseRecord r) => new { content = Content(r), r.Status, r.ApprovalRound, r.RequestedByUserId, r.RequestedAtUtc, r.ReleasedAtUtc, r.DeploymentReference, r.DeploymentNotes, r.ReadinessFingerprint,
        taskEvidence = r.Tasks.OrderBy(l => l.WorkTaskId).Select(l => new { id = l.WorkTaskId, status = l.Task?.Status, testingNotes = l.Task?.TestingNotes, rowVersion = l.Task is null ? null : Convert.ToBase64String(l.Task.RowVersion) }).ToArray(),
        issueEvidence = r.Issues.OrderBy(l => l.IssueItemId).Select(l => new { id = l.IssueItemId, status = l.Issue?.Status, rowVersion = l.Issue is null ? null : Convert.ToBase64String(l.Issue.RowVersion) }).ToArray(),
        riskEvidence = r.Risks.OrderBy(l => l.RiskItemId).Select(l => new { id = l.RiskItemId, status = l.Risk?.Status, score = l.Risk?.Score, rowVersion = l.Risk is null ? null : Convert.ToBase64String(l.Risk.RowVersion) }).ToArray(),
        approvals = r.Approvals.OrderBy(a => a.Id).Select(a => new { a.Id, a.Round, a.Slot, a.ApproverId, a.Status, a.DecidedByUserId, a.DecidedAtUtc, a.Comment }).ToArray() };
    async Task Audit(ReleaseRecord r,string action,string? before,string comment,CancellationToken ct,int? approvalId=null)
    {
        db.ReleaseHistory.Add(new ReleaseHistory { Release = r, ActorId = Actor, ActorEmail = await db.Users.Where(u => u.Id == Actor).Select(u => u.Email).SingleAsync(ct) ?? "",
            Action = action, RecordType = approvalId.HasValue ? "Approval" : "Release", RecordId = approvalId ?? r.Id, Comment = comment,
            BeforeJson = before, AfterJson = JsonSerializer.Serialize(Snapshot(r)) }); await db.SaveChangesAsync(ct);
    }
    Task<bool> ApproverEligible(int project,string id,string slot,CancellationToken ct) => db.ProjectMembers.AnyAsync(m => m.ProjectItemId == project && m.UserId == id
        && (slot != AppRoles.Manager || m.CanManage) && (m.User.LockoutEnd == null || m.User.LockoutEnd <= DateTimeOffset.UtcNow)
        && db.UserRoles.Any(ur => ur.UserId == id && db.Roles.Any(role => role.Id == ur.RoleId && role.Name == slot)),ct);
    static List<ReleaseApproval> Current(ReleaseRecord r) => r.Approvals.Where(a => a.Round == r.ApprovalRound).ToList();
    async Task<bool> CurrentApproversValid(ReleaseRecord r,CancellationToken ct)
    {
        var current = Current(r);
        if (r.ApprovalRound == 0 || current.Count != 2 || current.Select(a => a.Slot).Distinct().Count() != 2
            || !current.Any(a => a.Slot == AppRoles.Tester) || !current.Any(a => a.Slot == AppRoles.Manager)
            || current.Select(a => a.ApproverId).Distinct().Count() != 2) return false;
        foreach(var a in current) if (a.ApproverId == r.OwnerId || a.ApproverId == r.CreatedByUserId || a.ApproverId == r.RequestedByUserId || !await ApproverEligible(r.ProjectItemId,a.ApproverId,a.Slot,ct)) return false;
        return true;
    }
    sealed record Assessment(bool Ready,ReleaseReadiness.Check[] Checks,string Fingerprint);
    async Task<Assessment> Assess(ReleaseRecord r,CancellationToken ct)
    {
        var row = await readinessQuery.Query(db.Releases.Where(item => item.Id == r.Id),DateTimeOffset.UtcNow).SingleAsync(ct);
        var checks = row.Checks();
        var json = JsonSerializer.Serialize(new { content = Content(r),
            tasks = r.Tasks.OrderBy(l => l.WorkTaskId).Select(l => new { id = l.WorkTaskId, version = Convert.ToBase64String(l.Task.RowVersion) }),
            issues = r.Issues.OrderBy(l => l.IssueItemId).Select(l => new { id = l.IssueItemId, version = Convert.ToBase64String(l.Issue.RowVersion) }),
            risks = r.Risks.OrderBy(l => l.RiskItemId).Select(l => new { id = l.RiskItemId, version = Convert.ToBase64String(l.Risk.RowVersion) }) });
        return new Assessment(checks.All(c => c.Passed),checks,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))));
    }
    async Task<object> Detail(int id,CancellationToken ct)
    {
        var r = await Full(Visible().AsNoTracking()).SingleAsync(r => r.Id == id,ct);var readiness = await Assess(r,ct);
        var manager = await access.CanManage(User,r.ProjectItemId,ct);var active = !ReleaseRules.Terminal(r.Status) && r.Project.Status != "Archived";
        var valid = await CurrentApproversValid(r,ct);var same = r.ReadinessFingerprint == readiness.Fingerprint;
        var approvals = Current(r);var mine = approvals.SingleOrDefault(a => a.ApproverId == Actor && a.Status == "Pending");
        return new { r.Id,r.ProjectItemId,projectName = r.Project.Name,r.Name,r.Version,r.Description,r.OwnerId,ownerEmail = r.Owner.Email,r.PlannedDate,r.ReleaseNotes,r.TestingEvidence,r.EvidenceLinks,r.Status,r.CreatedByUserId,
            createdAtUtc = Utc(r.CreatedAtUtc),updatedAtUtc = Utc(r.UpdatedAtUtc),r.ApprovalRound,r.RequestedByUserId,requestedAtUtc = Utc(r.RequestedAtUtc),releasedAtUtc = Utc(r.ReleasedAtUtc),
            actualReleaseDate = r.ReleasedAtUtc is DateTime released ? (DateOnly?)DateOnly.FromDateTime(released) : null,r.DeploymentReference,r.DeploymentNotes,r.RowVersion,
            tasks = r.Tasks.OrderBy(l => l.WorkTaskId).Select(l => new { id = l.WorkTaskId,l.Task.Title,l.Task.Status,l.Task.TestingNotes,l.Task.IsArchived }),
            issues = r.Issues.OrderBy(l => l.IssueItemId).Select(l => new { id = l.IssueItemId,l.Issue.Title,l.Issue.Status,l.Issue.Severity }),
            risks = r.Risks.OrderBy(l => l.RiskItemId).Select(l => new { id = l.RiskItemId,l.Risk.Title,l.Risk.Status,l.Risk.Score }),
            approvals = r.Approvals.OrderByDescending(a => a.Round).ThenBy(a => a.Id).Select(a => new { a.Id,a.Round,a.Slot,a.ApproverId,approverEmail = a.Approver.Email,a.Status,a.RequestedByUserId,
                requestedAtUtc = Utc(a.RequestedAtUtc),a.DecidedByUserId,decidedAtUtc = Utc(a.DecidedAtUtc),a.Comment,a.RowVersion }),
            readiness = new { readiness.Ready,readiness.Checks,fingerprintMatches = same,approversValid = valid,mandatoryApprovalsComplete = approvals.Count == 2 && approvals.All(a => a.Status == "Approved") },
            permissions = new { canManage = manager && active,canEdit = manager && active && r.Status == "Draft",canRequest = manager && active && r.Status == "Draft" && readiness.Ready,
                canRevise = manager && active && r.Status is "Pending Approval" or "Approved" or "Rejected",canCancel = manager && active,
                canApprove = active && r.Status == "Pending Approval" && mine is not null && valid && readiness.Ready && same,
                canReject = active && r.Status == "Pending Approval" && mine is not null && await ApproverEligible(r.ProjectItemId,Actor,mine.Slot,ct),
                canRelease = manager && active && r.Status == "Approved" && valid && readiness.Ready && same && !approvals.Any(a => a.ApproverId == Actor) && approvals.Count == 2 && approvals.All(a => a.Status == "Approved") } };
    }
    static bool ValidIds(int[] ids) => ids.All(i => i > 0) && ids.Distinct().Count() == ids.Length;
    async Task<bool> References(ReleaseWriteRequest input,CancellationToken ct,ReleaseRecord? previous=null)
    {
        if (!ValidIds(input.TaskIds) || !ValidIds(input.IssueIds) || !ValidIds(input.RiskIds)) return false;
        var old = previous?.Tasks.Select(l => l.WorkTaskId).ToArray() ?? [];
        return await access.EligibleAssignee(input.ProjectItemId,input.OwnerId,ct)
            && await db.Tasks.CountAsync(t => input.TaskIds.Contains(t.Id) && t.ProjectItemId == input.ProjectItemId && (!t.IsArchived || old.Contains(t.Id)),ct) == input.TaskIds.Length
            && await db.Issues.CountAsync(i => input.IssueIds.Contains(i.Id) && i.ProjectItemId == input.ProjectItemId,ct) == input.IssueIds.Length
            && await db.Risks.CountAsync(i => input.RiskIds.Contains(i.Id) && i.ProjectItemId == input.ProjectItemId,ct) == input.RiskIds.Length;
    }
    static void Apply(ReleaseRecord r,ReleaseWriteRequest input)
    {
        r.Name = input.Name.Trim();r.Version = input.Version.Trim();r.Description = input.Description?.Trim() ?? "";r.OwnerId = input.OwnerId;r.PlannedDate = input.PlannedDate!.Value;
        r.ReleaseNotes = input.ReleaseNotes?.Trim() ?? "";r.TestingEvidence = input.TestingEvidence?.Trim() ?? "";r.EvidenceLinks = string.Join("\n",ReleaseRules.Evidence(input.EvidenceLinks ?? ""));
        r.Tasks.RemoveAll(l => !input.TaskIds.Contains(l.WorkTaskId));foreach(var id in input.TaskIds.Where(id => !r.Tasks.Any(l => l.WorkTaskId == id)))r.Tasks.Add(new ReleaseTask { WorkTaskId = id });
        r.Issues.RemoveAll(l => !input.IssueIds.Contains(l.IssueItemId));foreach(var id in input.IssueIds.Where(id => !r.Issues.Any(l => l.IssueItemId == id)))r.Issues.Add(new ReleaseIssue { IssueItemId = id });
        r.Risks.RemoveAll(l => !input.RiskIds.Contains(l.RiskItemId));foreach(var id in input.RiskIds.Where(id => !r.Risks.Any(l => l.RiskItemId == id)))r.Risks.Add(new ReleaseRisk { RiskItemId = id });
    }
    static void Withdraw(ReleaseRecord r) { foreach(var a in Current(r).Where(a => a.Status == "Pending")) a.Status = "Withdrawn"; }
    IActionResult Changed() => Conflict(new { message = "Release changed, archived or is in an invalid state. Reload before continuing." });
    IActionResult NotReady(Assessment a,string message = "Readiness changed or requirements are incomplete. Revise and request fresh approvals.") => Conflict(new { message,checks = a.Checks });
    [HttpGet]
    public async Task<IActionResult> List(int? projectId,string? status,string? ownerId,DateOnly? plannedFrom,DateOnly? plannedTo,DateOnly? releasedFrom,DateOnly? releasedTo,CancellationToken ct)
    {
        if (status is not null && !ReleaseRules.Statuses.Contains(status) || plannedFrom > plannedTo || releasedFrom > releasedTo) return BadRequest(new { message = "Choose supported status and ordered date ranges." });
        if (projectId.HasValue && !await access.CanView(User,projectId.Value,ct)) return NotFound();
        var q = Visible().AsNoTracking();if(projectId.HasValue)q = q.Where(r => r.ProjectItemId == projectId);if(status is not null)q = q.Where(r => r.Status == status);if(!string.IsNullOrEmpty(ownerId))q = q.Where(r => r.OwnerId == ownerId);
        if(plannedFrom.HasValue)q = q.Where(r => r.PlannedDate >= plannedFrom);if(plannedTo.HasValue)q = q.Where(r => r.PlannedDate <= plannedTo);
        if(releasedFrom.HasValue){var from = releasedFrom.Value.ToDateTime(TimeOnly.MinValue);q = q.Where(r => r.ReleasedAtUtc >= from);}
        if(releasedTo.HasValue){var end = releasedTo.Value.ToDateTime(TimeOnly.MaxValue);q = q.Where(r => r.ReleasedAtUtc <= end);}
        var records = await q.OrderByDescending(r => r.UpdatedAtUtc).ThenByDescending(r => r.Id).Select(r => new {r.Id,r.ProjectItemId,projectName = r.Project.Name,r.Name,r.Version,r.OwnerId,ownerEmail = r.Owner.Email,r.Status,r.PlannedDate,r.ReleasedAtUtc,r.ApprovalRound}).ToListAsync(ct);
        return Ok(records.Select(r => new {r.Id,r.ProjectItemId,r.projectName,r.Name,r.Version,r.OwnerId,r.ownerEmail,r.Status,r.PlannedDate,releasedAtUtc = Utc(r.ReleasedAtUtc),r.ApprovalRound}));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id,CancellationToken ct) => !await Visible().AnyAsync(r => r.Id == id,ct) ? NotFound() : Ok(await Detail(id,ct));
    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id,CancellationToken ct)
    {
        if(!await Visible().AnyAsync(r => r.Id == id,ct))return NotFound();var history = await db.ReleaseHistory.AsNoTracking().Where(h => h.ReleaseRecordId == id).OrderByDescending(h => h.Id).ToListAsync(ct);
        return Ok(history.Select(h => new {h.Id,h.ActorId,h.ActorEmail,occurredAtUtc = Utc(h.OccurredAtUtc),h.Action,h.RecordType,h.RecordId,h.Comment,h.BeforeJson,h.AfterJson}));
    }
    [HttpGet("{id:int}/approver-options")]
    public async Task<IActionResult> ApproverOptions(int id,CancellationToken ct)
    {
        var r = await Visible().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id,ct);if(r is null)return NotFound();if(!await access.CanManage(User,r.ProjectItemId,ct))return Forbid();
        var members = await db.ProjectMembers.Where(m => m.ProjectItemId == r.ProjectItemId && m.UserId != Actor && m.UserId != r.OwnerId && m.UserId != r.CreatedByUserId).Select(m => new {m.UserId,email = m.User.Email}).ToListAsync(ct);
        var result = new List<object>();foreach(var member in members)foreach(var slot in new[]{AppRoles.Tester,AppRoles.Manager})if(await ApproverEligible(r.ProjectItemId,member.UserId,slot,ct))result.Add(new {member.UserId,member.email,slot});return Ok(result);
    }
    [HttpPost]
    public async Task<IActionResult> Create(ReleaseWriteRequest input,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var p = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == input.ProjectItemId,ct);
        if(p is null)return NotFound();if(!await access.CanManage(User,p.Id,ct))return Forbid();if(p.Status == "Archived")return Changed();
        if(!ReleaseRules.ValidEvidence(input.EvidenceLinks) || !await References(input,ct))return BadRequest(new {message = "Choose eligible owner, distinct positive same-project references and up to five HTTPS evidence links without credentials."});
        if(await db.Releases.AnyAsync(r => r.ProjectItemId == p.Id && r.Version == input.Version.Trim(),ct))return Conflict(new {message = "This project already has that release version."});
        var r = new ReleaseRecord {Project = p,CreatedByUserId = Actor};Apply(r,input);db.Releases.Add(r);await db.SaveChangesAsync(ct);
        await Audit(r,"Release created",null,"",ct);await tx.CommitAsync(ct);return CreatedAtAction(nameof(Get),new {id = r.Id},await Detail(r.Id,ct));
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id,ReleaseUpdateRequest input,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id,ct);
        if(r is null)return NotFound();if(!await access.CanManage(User,r.ProjectItemId,ct))return Forbid();if(r.Project.Status == "Archived" || r.Status != "Draft" || !r.RowVersion.SequenceEqual(input.RowVersion))return Changed();
        if(input.ProjectItemId != r.ProjectItemId)return BadRequest(new {message = "Releases cannot move projects."});
        if(!ReleaseRules.ValidEvidence(input.EvidenceLinks) || !await References(input,ct,r))return BadRequest(new {message = "Choose eligible owner, distinct same-project records and valid HTTPS evidence links."});
        if(await db.Releases.AnyAsync(other => other.Id != id && other.ProjectItemId == r.ProjectItemId && other.Version == input.Version.Trim(),ct))return Conflict(new {message = "This project already has that release version."});
        var before = JsonSerializer.Serialize(Snapshot(r));Apply(r,input);r.UpdatedAtUtc = DateTime.UtcNow;await db.SaveChangesAsync(ct);await Audit(r,"Release edited",before,"",ct);await tx.CommitAsync(ct);return Ok(await Detail(id,ct));
    }
    [HttpPost("{id:int}/request-approvals")]
    public async Task<IActionResult> RequestApprovals(int id,RequestReleaseApproval input,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id,ct);
        if(r is null)return NotFound();if(!await access.CanManage(User,r.ProjectItemId,ct))return Forbid();if(r.Project.Status == "Archived" || r.Status != "Draft" || !r.RowVersion.SequenceEqual(input.RowVersion))return Changed();
        var ids = new[]{input.TesterId,input.ManagerId};if(ids.Distinct().Count() != 2 || ids.Any(id => id == Actor || id == r.OwnerId || id == r.CreatedByUserId)
            || !await ApproverEligible(r.ProjectItemId,input.TesterId,AppRoles.Tester,ct) || !await ApproverEligible(r.ProjectItemId,input.ManagerId,AppRoles.Manager,ct))return BadRequest(new {message = "Choose distinct eligible Tester and managing PM approvers, separate from creator, owner and requestor."});
        var a = await Assess(r,ct);if(!a.Ready)return NotReady(a);var before = JsonSerializer.Serialize(Snapshot(r));r.ApprovalRound++;r.RequestedByUserId = Actor;r.RequestedAtUtc = DateTime.UtcNow;r.ReadinessFingerprint = a.Fingerprint;r.Status = "Pending Approval";r.UpdatedAtUtc = DateTime.UtcNow;
        r.Approvals.Add(new ReleaseApproval {Round = r.ApprovalRound,Slot = AppRoles.Tester,ApproverId = input.TesterId,RequestedByUserId = Actor});r.Approvals.Add(new ReleaseApproval {Round = r.ApprovalRound,Slot = AppRoles.Manager,ApproverId = input.ManagerId,RequestedByUserId = Actor});
        await db.SaveChangesAsync(ct);await Audit(r,"Approvals requested",before,"",ct);await tx.CommitAsync(ct);return Ok(await Detail(id,ct));
    }
    [HttpPost("{id:int}/approvals/{approvalId:int}/decision")]
    public async Task<IActionResult> Decide(int id,int approvalId,ReleaseDecisionRequest input,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id,ct);
        if(r is null)return NotFound();var vote = r.Approvals.SingleOrDefault(a => a.Id == approvalId);if(vote is null)return NotFound();
        if(vote.ApproverId != Actor || !await ApproverEligible(r.ProjectItemId,Actor,vote.Slot,ct))return Forbid();
        if(r.Project.Status == "Archived" || r.Status != "Pending Approval" || vote.Round != r.ApprovalRound || vote.Status != "Pending" || !r.RowVersion.SequenceEqual(input.RowVersion) || !vote.RowVersion.SequenceEqual(input.ApprovalRowVersion))return Changed();
        var a = await Assess(r,ct);if(input.Decision == "Approved" && (!a.Ready || a.Fingerprint != r.ReadinessFingerprint || !await CurrentApproversValid(r,ct)))return NotReady(a);
        var before = JsonSerializer.Serialize(Snapshot(r));vote.Status = input.Decision;vote.Comment = input.Comment.Trim();vote.DecidedByUserId = Actor;vote.DecidedAtUtc = DateTime.UtcNow;
        if(input.Decision == "Rejected"){r.Status = "Rejected";Withdraw(r);}else if(Current(r).All(v => v.Status == "Approved"))r.Status = "Approved";
        r.UpdatedAtUtc = DateTime.UtcNow;await db.SaveChangesAsync(ct);await Audit(r,$"Approval {input.Decision.ToLowerInvariant()}",before,input.Comment.Trim(),ct,vote.Id);await tx.CommitAsync(ct);return Ok(await Detail(id,ct));
    }
    [HttpPost("{id:int}/revise")]
    public Task<IActionResult> Revise(int id,ReleaseCommand input,CancellationToken ct) => ChangeState(id,input,false,ct);
    [HttpPost("{id:int}/cancel")]
    public Task<IActionResult> Cancel(int id,ReleaseCommand input,CancellationToken ct) => ChangeState(id,input,true,ct);
    async Task<IActionResult> ChangeState(int id,ReleaseCommand input,bool cancel,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id,ct);
        if(r is null)return NotFound();if(!await access.CanManage(User,r.ProjectItemId,ct))return Forbid();if(r.Project.Status == "Archived" || ReleaseRules.Terminal(r.Status) || !r.RowVersion.SequenceEqual(input.RowVersion) || !cancel && r.Status == "Draft")return Changed();
        var before = JsonSerializer.Serialize(Snapshot(r));Withdraw(r);r.Status = cancel ? "Cancelled" : "Draft";r.ReadinessFingerprint = null;r.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);await Audit(r,cancel ? "Release cancelled" : "Release revised",before,input.Comment.Trim(),ct);await tx.CommitAsync(ct);return Ok(await Detail(id,ct));
    }
    [HttpPost("{id:int}/release")]
    public async Task<IActionResult> Release(int id,RecordReleaseRequest input,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id,ct);
        if(r is null)return NotFound();if(!await access.CanManage(User,r.ProjectItemId,ct) || Current(r).Any(a => a.ApproverId == Actor))return Forbid();
        if(r.Project.Status == "Archived" || r.Status != "Approved" || !r.RowVersion.SequenceEqual(input.RowVersion))return Changed();if(!ReleaseRules.Https(input.DeploymentReference))return BadRequest(new {message = "Provide an absolute HTTPS deployment reference without credentials."});
        var a = await Assess(r,ct);if(!a.Ready || a.Fingerprint != r.ReadinessFingerprint || !await CurrentApproversValid(r,ct) || Current(r).Count != 2 || Current(r).Any(v => v.Status != "Approved"))return NotReady(a);
        var before = JsonSerializer.Serialize(Snapshot(r));r.Status = "Released";r.ReleasedAtUtc = DateTime.UtcNow;r.DeploymentReference = input.DeploymentReference;r.DeploymentNotes = input.Comment.Trim();r.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);await Audit(r,"Release recorded",before,input.Comment.Trim(),ct);await tx.CommitAsync(ct);return Ok(await Detail(id,ct));
    }
}





