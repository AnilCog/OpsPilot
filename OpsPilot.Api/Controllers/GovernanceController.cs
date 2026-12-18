using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
namespace OpsPilot.Api.Controllers;

[ApiController, Authorize(Policy = AppRoles.Read), Route("api/governance/reviews")]
public sealed class GovernanceController(OpsPilotDbContext db, ProjectAccess access) : ControllerBase
{
    string Actor => User.FindFirstValue("sub")!;
    static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    IQueryable<GovernanceReview> Visible() => db.GovernanceReviews.Where(r => access.Visible(User).Select(p => p.Id).Contains(r.ProjectItemId));
    static IQueryable<GovernanceReview> Full(IQueryable<GovernanceReview> query) => query.Include(r => r.Project).Include(r => r.Owner)
        .Include(r => r.Participants).ThenInclude(p => p.User).Include(r => r.Decisions).ThenInclude(d => d.DecisionMaker)
        .Include(r => r.Actions).ThenInclude(a => a.Owner).AsSplitQuery();
    bool Writable(GovernanceReview r) => !GovernanceRules.Terminal(r.Status) && r.Project.Status != "Archived";
    static object ReviewSnapshot(GovernanceReview r) => new { r.Id, r.ProjectItemId, r.Title, r.Description, r.OwnerId, r.Status, r.ScheduledDate, r.ReviewDate,
        participantIds = r.Participants.Select(p => p.UserId).Order().ToArray() };
    static object ActionSnapshot(GovernanceAction a) => new { a.Id, a.GovernanceReviewId, a.Description, a.OwnerId, a.DueDate, a.Status, a.CompletionDetails, a.WorkTaskId, a.IssueItemId, a.RiskItemId };
    static object DecisionSnapshot(GovernanceDecision d) => new { d.Id, d.GovernanceReviewId, d.DecisionText, d.Rationale, d.DecisionMakerId, d.DecidedAtUtc, d.WorkTaskId, d.IssueItemId, d.RiskItemId };
    async Task Audit(GovernanceReview review, string action, string type, int id, string? before, object after, CancellationToken ct)
    {
        db.GovernanceHistory.Add(new GovernanceHistory { Review = review, ActorId = Actor,
            ActorEmail = await db.Users.Where(u => u.Id == Actor).Select(u => u.Email).SingleAsync(ct) ?? "",
            Action = action, RecordType = type, RecordId = id, BeforeJson = before, AfterJson = JsonSerializer.Serialize(after) });
        await db.SaveChangesAsync(ct);
    }
    object View(GovernanceReview r, bool manager)
    {
        var manage = manager && Writable(r);
        return new { r.Id, r.ProjectItemId, projectName = r.Project.Name, r.Title, r.Description, r.OwnerId, ownerEmail = r.Owner.Email,
            r.ScheduledDate, r.ReviewDate, r.Status, r.CreatedByUserId, createdAtUtc = Utc(r.CreatedAtUtc), updatedAtUtc = Utc(r.UpdatedAtUtc), r.RowVersion, asOfDate = Today,
            participants = r.Participants.OrderBy(p => p.User.Email).Select(p => new { p.UserId, email = p.User.Email }),
            decisions = r.Decisions.OrderBy(d => d.Id).Select(d => new { d.Id, d.DecisionText, d.Rationale, d.DecisionMakerId, decisionMakerEmail = d.DecisionMaker.Email,
                decidedAtUtc = Utc(d.DecidedAtUtc), d.WorkTaskId, d.IssueItemId, d.RiskItemId }),
            actions = r.Actions.OrderBy(a => a.DueDate).ThenBy(a => a.Id).Select(a => {
                var edit = Writable(r) && !GovernanceRules.Terminal(a.Status) && (manage || a.OwnerId == Actor);
                return new { a.Id, a.Description, a.OwnerId, ownerEmail = a.Owner.Email, a.DueDate, a.Status, a.CompletionDetails, a.WorkTaskId, a.IssueItemId, a.RiskItemId,
                    createdAtUtc = Utc(a.CreatedAtUtc), updatedAtUtc = Utc(a.UpdatedAtUtc), completedAtUtc = a.CompletedAtUtc is DateTime date ? (DateTime?)Utc(date) : null,
                    a.RowVersion, outstanding = !GovernanceRules.Terminal(a.Status), overdue = !GovernanceRules.Terminal(a.Status) && a.DueDate < Today,
                    permissions = new { canManage = manage && edit, canEdit = edit, allowedStatuses = edit ? GovernanceRules.ActionNext(a.Status, manage) : [a.Status] } };
            }), permissions = new { canManage = manage, canDecide = manage && r.Status == "In Progress", allowedStatuses = manage ? GovernanceRules.ReviewNext(r.Status) : [r.Status] } };
    }
    async Task<object> Detail(int id, CancellationToken ct)
    {
        var review = await Full(Visible().AsNoTracking()).SingleAsync(r => r.Id == id, ct);
        return View(review, await access.CanManage(User, review.ProjectItemId, ct));
    }
    async Task<bool> PeopleValid(int project, string owner, string[] people, CancellationToken ct)
    {
        if (people.Any(string.IsNullOrWhiteSpace) || people.Distinct().Count() != people.Length) return false;
        foreach (var id in people.Append(owner).Distinct()) if (!await access.EligibleAssignee(project, id, ct)) return false;
        return true;
    }
    async Task<bool> LinksValid(int project, GovernanceLinks links, CancellationToken ct, GovernanceAction? previous = null) =>
        await access.ValidTaskLink(project, links.WorkTaskId, previous?.WorkTaskId, ct)
        && (links.IssueItemId is null || await db.Issues.AnyAsync(i => i.Id == links.IssueItemId && i.ProjectItemId == project && (i.Status != "Closed" || i.Id == (previous == null ? null : previous.IssueItemId)), ct))
        && (links.RiskItemId is null || await db.Risks.AnyAsync(r => r.Id == links.RiskItemId && r.ProjectItemId == project && (r.Status != "Closed" || r.Id == (previous == null ? null : previous.RiskItemId)), ct));
    static string? Dates(GovernanceReviewRequest r)
    {
        if (r.Status is "Scheduled" or "In Progress" or "Completed" && r.ScheduledDate is null) return "Scheduled date is required for this status.";
        if (r.Status is "In Progress" or "Completed" && r.ReviewDate is null) return "Actual review date is required.";
        if (r.ReviewDate > Today || r.ReviewDate < r.ScheduledDate) return "Review date must not be in the future or before the scheduled date.";
        return null;
    }
    static void Apply(GovernanceReview r, GovernanceReviewRequest input)
    {
        r.Title = input.Title.Trim(); r.Description = input.Description?.Trim() ?? ""; r.OwnerId = input.OwnerId;
        r.Status = input.Status; r.ScheduledDate = input.ScheduledDate; r.ReviewDate = input.ReviewDate;
        r.Participants.RemoveAll(p => !input.ParticipantIds.Contains(p.UserId));
        foreach (var id in input.ParticipantIds.Where(id => !r.Participants.Any(p => p.UserId == id))) r.Participants.Add(new GovernanceParticipant { UserId = id });
    }
    static void Apply(GovernanceAction a, GovernanceActionRequest input)
    {
        a.Description = input.Description.Trim(); a.OwnerId = input.OwnerId; a.DueDate = input.DueDate!.Value; a.Status = input.Status;
        a.CompletionDetails = input.CompletionDetails?.Trim() ?? ""; a.WorkTaskId = input.WorkTaskId; a.IssueItemId = input.IssueItemId; a.RiskItemId = input.RiskItemId;
    }
    [HttpGet]
    public async Task<IActionResult> List(int? projectId, string? status, string? ownerId, string? actionOwnerId, bool outstandingOnly, bool overdueOnly, CancellationToken ct)
    {
        if (status is not null && !GovernanceRules.ReviewStatuses.Contains(status)) return BadRequest(new { message = "Choose a supported review status." });
        if (projectId.HasValue && !await access.CanView(User, projectId.Value, ct)) return NotFound();
        var query = Visible().AsNoTracking();
        if (projectId.HasValue) query = query.Where(r => r.ProjectItemId == projectId);
        if (status is not null) query = query.Where(r => r.Status == status);
        if (!string.IsNullOrEmpty(ownerId)) query = query.Where(r => r.OwnerId == ownerId);
        if (!string.IsNullOrEmpty(actionOwnerId)) query = query.Where(r => r.Actions.Any(a => a.OwnerId == actionOwnerId && a.Status != "Completed" && a.Status != "Cancelled"));
        if (outstandingOnly) query = query.Where(r => r.Actions.Any(a => a.Status != "Completed" && a.Status != "Cancelled"));
        if (overdueOnly) query = query.Where(r => r.Actions.Any(a => a.Status != "Completed" && a.Status != "Cancelled" && a.DueDate < Today));
        var today = Today;
        return Ok(await query.OrderByDescending(r => r.UpdatedAtUtc).ThenByDescending(r => r.Id).Select(r => new {
            r.Id, r.ProjectItemId, projectName = r.Project.Name, r.Title, r.Status, r.OwnerId, ownerEmail = r.Owner.Email, r.ScheduledDate, r.ReviewDate,
            outstandingCount = r.Actions.Count(a => a.Status != "Completed" && a.Status != "Cancelled"),
            overdueCount = r.Actions.Count(a => a.Status != "Completed" && a.Status != "Cancelled" && a.DueDate < today), asOfDate = today }).ToListAsync(ct));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct) => !await Visible().AnyAsync(r => r.Id == id, ct) ? NotFound() : Ok(await Detail(id, ct));
    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id, CancellationToken ct)
    {
        if (!await Visible().AnyAsync(r => r.Id == id, ct)) return NotFound();
        var history = await db.GovernanceHistory.AsNoTracking().Where(h => h.GovernanceReviewId == id).OrderByDescending(h => h.Id).ToListAsync(ct);
        return Ok(history.Select(h => new { h.Id, h.ActorId, h.ActorEmail, occurredAtUtc = Utc(h.OccurredAtUtc), h.Action, h.RecordType, h.RecordId, h.BeforeJson, h.AfterJson }));
    }
    [HttpPost]
    public async Task<IActionResult> Create(GovernanceReviewRequest input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == input.ProjectItemId, ct);
        if (project is null) return NotFound();
        if (!await access.CanManage(User, project.Id, ct)) return Forbid();
        if (project.Status == "Archived") return Conflict(new { message = "Archived projects are read-only." });
        if (input.Status != "Draft") return BadRequest(new { message = "New reviews start Draft." });
        if (Dates(input) is string error) return BadRequest(new { message = error });
        if (!await PeopleValid(project.Id, input.OwnerId, input.ParticipantIds, ct)) return BadRequest(new { message = "Owner and distinct participants must be eligible project members." });
        var review = new GovernanceReview { Project = project, CreatedByUserId = Actor };
        Apply(review, input); db.GovernanceReviews.Add(review); await db.SaveChangesAsync(ct);
        await Audit(review, "Review created", "Review", review.Id, null, ReviewSnapshot(review), ct); await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = review.Id }, await Detail(review.Id, ct));
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, GovernanceReviewUpdate input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var r = await Full(Visible()).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (r is null) return NotFound();
        if (!await access.CanManage(User, r.ProjectItemId, ct)) return Forbid();
        if (!Writable(r) || !r.RowVersion.SequenceEqual(input.RowVersion)) return Conflict(new { message = "Review is terminal, archived or changed. Reload before saving." });
        if (input.ProjectItemId != r.ProjectItemId) return BadRequest(new { message = "A review cannot move projects." });
        if (!GovernanceRules.ReviewNext(r.Status).Contains(input.Status)) return Forbid();
        if (Dates(input) is string error) return BadRequest(new { message = error });
        if (GovernanceRules.Terminal(input.Status) && r.Actions.Any(a => !GovernanceRules.Terminal(a.Status))) return Conflict(new { message = "Complete or cancel all outstanding actions first." });
        if (input.Status == "Completed" && r.Decisions.Count == 0) return BadRequest(new { message = "Record at least one decision before completing the review." });
        if (!await PeopleValid(r.ProjectItemId, input.OwnerId, input.ParticipantIds, ct)) return BadRequest(new { message = "Owner and distinct participants must be eligible project members." });
        var before = JsonSerializer.Serialize(ReviewSnapshot(r)); var changed = r.Status != input.Status;
        db.Entry(r).Property(r => r.RowVersion).OriginalValue = input.RowVersion;
        Apply(r, input); r.UpdatedAtUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct);
        await Audit(r, changed ? "Review status changed" : "Review edited", "Review", r.Id, before, ReviewSnapshot(r), ct);
        await tx.CommitAsync(ct); return Ok(await Detail(r.Id, ct));
    }
    [HttpPost("{id:int}/decisions")]
    public async Task<IActionResult> Decide(int id, GovernanceDecisionRequest input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var r = await Visible().Include(r => r.Project).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (r is null) return NotFound();
        if (!await access.CanManage(User, r.ProjectItemId, ct)) return Forbid();
        if (!Writable(r) || !r.RowVersion.SequenceEqual(input.ReviewRowVersion)) return Conflict(new { message = "Review is terminal, archived or changed. Reload before saving." });
        if (r.Status != "In Progress") return Conflict(new { message = "Decisions require an In Progress review." });
        if (!await LinksValid(r.ProjectItemId, input, ct)) return BadRequest(new { message = "New links must reference active work in this project." });
        var d = new GovernanceDecision { Review = r, DecisionText = input.DecisionText.Trim(), Rationale = input.Rationale.Trim(), DecisionMakerId = Actor,
            WorkTaskId = input.WorkTaskId, IssueItemId = input.IssueItemId, RiskItemId = input.RiskItemId };
        r.UpdatedAtUtc = DateTime.UtcNow; db.GovernanceDecisions.Add(d); await db.SaveChangesAsync(ct);
        await Audit(r, "Decision recorded", "Decision", d.Id, null, DecisionSnapshot(d), ct); await tx.CommitAsync(ct);
        return StatusCode(201, await Detail(r.Id, ct));
    }
    [HttpPost("{id:int}/actions")]
    public async Task<IActionResult> CreateAction(int id, GovernanceActionRequest input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var r = await Visible().Include(r => r.Project).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (r is null) return NotFound();
        if (!await access.CanManage(User, r.ProjectItemId, ct)) return Forbid();
        if (!Writable(r) || !r.RowVersion.SequenceEqual(input.ReviewRowVersion)) return Conflict(new { message = "Review is terminal, archived or changed. Reload before saving." });
        if (input.Status != "Open") return BadRequest(new { message = "New actions start Open." });
        if (!await access.EligibleAssignee(r.ProjectItemId, input.OwnerId, ct) || !await LinksValid(r.ProjectItemId, input, ct)) return BadRequest(new { message = "Choose an eligible owner and active same-project links." });
        var a = new GovernanceAction { Review = r }; Apply(a, input); db.GovernanceActions.Add(a); r.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await Audit(r, "Action created", "Action", a.Id, null, ActionSnapshot(a), ct); await tx.CommitAsync(ct);
        return StatusCode(201, await Detail(r.Id, ct));
    }
    [HttpPut("{id:int}/actions/{actionId:int}")]
    public async Task<IActionResult> UpdateAction(int id, int actionId, GovernanceActionUpdate input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var r = await Visible().Include(r => r.Project).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (r is null) return NotFound();
        var a = await db.GovernanceActions.SingleOrDefaultAsync(a => a.Id == actionId && a.GovernanceReviewId == id, ct);
        if (a is null) return NotFound();
        var manage = await access.CanManage(User, r.ProjectItemId, ct);
        if (!manage && a.OwnerId != Actor) return Forbid();
        if (!Writable(r) || GovernanceRules.Terminal(a.Status) || !r.RowVersion.SequenceEqual(input.ReviewRowVersion) || !a.RowVersion.SequenceEqual(input.RowVersion))
            return Conflict(new { message = "Review/action is terminal, archived or changed. Reload before saving." });
        if (!manage && (a.Description != input.Description.Trim() || a.OwnerId != input.OwnerId || a.DueDate != input.DueDate || a.WorkTaskId != input.WorkTaskId || a.IssueItemId != input.IssueItemId || a.RiskItemId != input.RiskItemId)) return Forbid();
        if (!GovernanceRules.ActionNext(a.Status, manage).Contains(input.Status)) return Forbid();
        if (GovernanceRules.Terminal(input.Status) && string.IsNullOrWhiteSpace(input.CompletionDetails)) return BadRequest(new { message = "Completion/cancellation details are required." });
        if (!await access.EligibleAssignee(r.ProjectItemId, input.OwnerId, ct) || !await LinksValid(r.ProjectItemId, input, ct, a)) return BadRequest(new { message = "Choose an eligible owner and same-project links; new links must be active." });
        var before = JsonSerializer.Serialize(ActionSnapshot(a)); var changed = a.Status != input.Status;
        db.Entry(a).Property(a => a.RowVersion).OriginalValue = input.RowVersion;
        Apply(a, input); a.UpdatedAtUtc = DateTime.UtcNow; if (a.Status == "Completed") a.CompletedAtUtc = DateTime.UtcNow;
        r.UpdatedAtUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct);
        await Audit(r, changed ? "Action status changed" : "Action edited", "Action", a.Id, before, ActionSnapshot(a), ct); await tx.CommitAsync(ct);
        return Ok(await Detail(r.Id, ct));
    }
}

