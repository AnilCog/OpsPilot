using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
namespace OpsPilot.Api.Controllers;

[ApiController, Authorize(Policy = AppRoles.Read), Route("api/issues")]
public sealed class IssuesController(OpsPilotDbContext db, ProjectAccess access) : ControllerBase
{
    private IQueryable<IssueItem> Visible()
    {
        var projects = access.Visible(User).Select(p => p.Id);
        return db.Issues.Where(i => projects.Contains(i.ProjectItemId));
    }
    private static IQueryable<IssueItem> Names(IQueryable<IssueItem> query) => query.Include(i => i.Project).Include(i => i.WorkTask).Include(i => i.Assignee).Include(i => i.Reporter);
    private object View(IssueItem issue, bool manager)
    {
        var writable = issue.Status != "Closed" && issue.Project.Status != "Archived";
        var manage = manager && writable;
        var develop = writable && User.IsInRole(AppRoles.Developer) && issue.AssigneeId == User.FindFirstValue("sub");
        var verify = writable && User.IsInRole(AppRoles.Tester) && issue.Status == "Resolved";
        return new { issue.Id, issue.ProjectItemId, projectName = issue.Project.Name, issue.WorkTaskId, taskTitle = issue.WorkTask?.Title,
            issue.Title, issue.Description, issue.Category, issue.Severity, issue.Priority, issue.Status, issue.AssigneeId, assigneeEmail = issue.Assignee?.Email,
            issue.ReporterId, reporterEmail = issue.Reporter.Email, issue.TargetResolutionDate, issue.ResolutionNotes,
            createdAtUtc = DateTime.SpecifyKind(issue.CreatedAtUtc, DateTimeKind.Utc), updatedAtUtc = DateTime.SpecifyKind(issue.UpdatedAtUtc, DateTimeKind.Utc),
            resolvedAtUtc = Utc(issue.ResolvedAtUtc), closedAtUtc = Utc(issue.ClosedAtUtc), issue.RowVersion,
            permissions = new { canManage = manage, canEditContent = manage || develop, canEditNotes = manage || develop || verify,
                allowedStatuses = IssueRules.Allowed(issue.Status, manage, develop, verify) } };
    }
    private static DateTime? Utc(DateTime? value) => value is DateTime date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : null;
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? projectId, [FromQuery] string? status, [FromQuery] string? severity,
        [FromQuery] string? priority, [FromQuery] string? assigneeId, [FromQuery] bool includeClosed, CancellationToken ct)
    {
        if (status is not null && !IssueRules.Statuses.Contains(status) || severity is not null && !TaskRules.Priorities.Contains(severity) || priority is not null && !TaskRules.Priorities.Contains(priority))
            return BadRequest(new { message = "Choose supported status, severity and priority filters." });
        if (projectId.HasValue && !await access.CanView(User, projectId.Value, ct)) return NotFound();
        var query = Visible().AsNoTracking();
        if (projectId.HasValue) query = query.Where(i => i.ProjectItemId == projectId);
        if (status is not null) query = query.Where(i => i.Status == status);
        if (severity is not null) query = query.Where(i => i.Severity == severity);
        if (priority is not null) query = query.Where(i => i.Priority == priority);
        if (!string.IsNullOrEmpty(assigneeId)) query = assigneeId == "unassigned" ? query.Where(i => i.AssigneeId == null) : query.Where(i => i.AssigneeId == assigneeId);
        if (!includeClosed && status != "Closed") query = query.Where(i => i.Status != "Closed");
        var records = await Names(query).OrderByDescending(i => i.CreatedAtUtc).ThenByDescending(i => i.Id).ToListAsync(ct);
        var managed = await access.ManagedIds(User, ct);
        return Ok(records.Select(i => View(i, managed.Contains(i.ProjectItemId))));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var issue = await Names(Visible().AsNoTracking()).SingleOrDefaultAsync(i => i.Id == id, ct);
        return issue is null ? NotFound() : Ok(View(issue, await access.CanManage(User, issue.ProjectItemId, ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Create(IssueWriteRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == request.ProjectItemId, ct);
        if (project is null) return NotFound();
        var manage = await access.CanManage(User, project.Id, ct);
        if (project.Status == "Archived") return Conflict(new { message = "Archived projects are read-only." });
        if (request.Status != "Open") return BadRequest(new { message = "New issues must start Open." });
        var assignee = string.IsNullOrWhiteSpace(request.AssigneeId) ? null : request.AssigneeId;
        if (!manage && assignee is not null) return Forbid();
        if (!await access.ValidTaskLink(project.Id, request.WorkTaskId, ct: ct)) return BadRequest(new { message = "Linked task must be an active task in this project." });
        if (assignee is not null && !await access.EligibleAssignee(project.Id, assignee, ct)) return BadRequest(new { message = "Assignee must be an eligible member of this project." });
        var issue = new IssueItem { ProjectItemId = project.Id, Project = project, ReporterId = User.FindFirstValue("sub")! };
        Apply(issue, request); db.Issues.Add(issue); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        await LoadNames(issue, ct);
        return CreatedAtAction(nameof(Get), new { id = issue.Id }, View(issue, manage));
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, IssueUpdateRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var issue = await Names(Visible()).SingleOrDefaultAsync(i => i.Id == id, ct);
        if (issue is null) return NotFound();
        var manage = await access.CanManage(User, issue.ProjectItemId, ct);
        var develop = User.IsInRole(AppRoles.Developer) && issue.AssigneeId == User.FindFirstValue("sub");
        var verify = User.IsInRole(AppRoles.Tester) && issue.Status == "Resolved";
        if (!manage && !develop && !verify) return Forbid();
        if (!issue.RowVersion.SequenceEqual(request.RowVersion)) return Conflict(new { message = "Issue changed. Reload it before saving." });
        if (issue.Status == "Closed" || issue.Project.Status == "Archived") return Conflict(new { message = "Closed issues and archived projects are read-only." });
        if (request.ProjectItemId != issue.ProjectItemId) return BadRequest(new { message = "An issue cannot move to another project." });
        var assignee = string.IsNullOrWhiteSpace(request.AssigneeId) ? null : request.AssigneeId;
        if (!manage && (request.WorkTaskId != issue.WorkTaskId || request.Category != issue.Category || request.Severity != issue.Severity || request.Priority != issue.Priority || assignee != issue.AssigneeId || request.TargetResolutionDate != issue.TargetResolutionDate)) return Forbid();
        if (!manage && !develop && (request.Title.Trim() != issue.Title || (request.Description?.Trim() ?? "") != issue.Description)) return Forbid();
        if (!IssueRules.Allowed(issue.Status, manage, develop, verify).Contains(request.Status)) return Forbid();
        if (request.Status is "Resolved" or "Closed" && string.IsNullOrWhiteSpace(request.ResolutionNotes)) return BadRequest(new { message = "Resolution notes are required to resolve or close an issue." });
        if (!await access.ValidTaskLink(issue.ProjectItemId, request.WorkTaskId, issue.WorkTaskId, ct)) return BadRequest(new { message = "Linked task must belong to this project; new links must be active." });
        if (assignee is not null && !await access.EligibleAssignee(issue.ProjectItemId, assignee, ct)) return BadRequest(new { message = "Assignee must be an eligible member of this project." });
        db.Entry(issue).Property(i => i.RowVersion).OriginalValue = request.RowVersion;
        if (request.Status == "Resolved" && issue.Status != "Resolved") issue.ResolvedAtUtc = DateTime.UtcNow;
        if (request.Status is "Open" or "In Progress") issue.ResolvedAtUtc = null;
        if (request.Status == "Closed") issue.ClosedAtUtc = DateTime.UtcNow;
        Apply(issue, request); issue.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); await LoadNames(issue, ct);
        return Ok(View(issue, manage));
    }
    private static void Apply(IssueItem issue, IssueWriteRequest request)
    {
        issue.Title = request.Title.Trim(); issue.Description = request.Description?.Trim() ?? ""; issue.WorkTaskId = request.WorkTaskId;
        issue.Category = request.Category; issue.Severity = request.Severity; issue.Priority = request.Priority; issue.Status = request.Status;
        issue.AssigneeId = string.IsNullOrWhiteSpace(request.AssigneeId) ? null : request.AssigneeId;
        issue.TargetResolutionDate = request.TargetResolutionDate; issue.ResolutionNotes = request.ResolutionNotes?.Trim() ?? "";
    }
    private async Task LoadNames(IssueItem issue, CancellationToken ct)
    {
        issue.Assignee = issue.AssigneeId is null ? null : await db.Users.SingleAsync(u => u.Id == issue.AssigneeId, ct);
        issue.Reporter = await db.Users.SingleAsync(u => u.Id == issue.ReporterId, ct);
        issue.WorkTask = issue.WorkTaskId is null ? null : await db.Tasks.SingleAsync(t => t.Id == issue.WorkTaskId, ct);
    }
}
