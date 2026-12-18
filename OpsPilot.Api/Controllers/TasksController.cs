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

[Authorize(Policy = AppRoles.Read)]
[ApiController]
[Route("api/tasks")]
public sealed class TasksController(OpsPilotDbContext db, ProjectAccess access) : ControllerBase
{
    private IQueryable<WorkTask> VisibleTasks()
    {
        var projects = access.Visible(User).Select(p => p.Id);
        return db.Tasks.Where(t => projects.Contains(t.ProjectItemId));
    }
    private static IQueryable<WorkTask> WithNames(IQueryable<WorkTask> query) => query.Include(t => t.Project).Include(t => t.Assignee).Include(t => t.CreatedByUser);
    private object View(WorkTask task, bool manager)
    {
        var writable = !task.IsArchived && task.Project!.Status != "Archived";
        var manage = manager && writable;
        var develop = writable && User.IsInRole(AppRoles.Developer) && task.AssigneeId == User.FindFirstValue("sub");
        var test = writable && User.IsInRole(AppRoles.Tester);
        return new { task.Id, task.ProjectItemId, projectName = task.Project!.Name, task.Title, task.Description, task.Status, task.Priority,
            task.DueDate, task.AssigneeId, assigneeEmail = task.Assignee?.Email, task.CreatedByUserId, creatorEmail = task.CreatedByUser?.Email,
            createdAtUtc = DateTime.SpecifyKind(task.CreatedAtUtc, DateTimeKind.Utc), updatedAtUtc = DateTime.SpecifyKind(task.UpdatedAtUtc, DateTimeKind.Utc),
            task.IsArchived, archivedAtUtc = task.ArchivedAtUtc is DateTime archived ? (DateTime?)DateTime.SpecifyKind(archived, DateTimeKind.Utc) : null,
            task.TestingNotes, task.RowVersion, permissions = new { canManage = manage, canEditContent = manage || develop, canTest = manage || test,
                allowedStatuses = TaskRules.AllowedStatuses(task.Status, manage, develop, test) } };
    }
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? projectId, [FromQuery] string? assigneeId,
        [FromQuery] string? status, [FromQuery] string? priority, [FromQuery] bool includeArchived, CancellationToken ct)
    {
        if (status is not null && !TaskRules.Statuses.Contains(status)) return BadRequest(new { message = "Choose a supported task status." });
        if (priority is not null && !TaskRules.Priorities.Contains(priority)) return BadRequest(new { message = "Choose a supported priority." });
        if (projectId.HasValue && !await access.CanView(User, projectId.Value, ct)) return NotFound();
        var query = VisibleTasks().AsNoTracking();
        if (projectId.HasValue) query = query.Where(t => t.ProjectItemId == projectId);
        if (!string.IsNullOrEmpty(assigneeId)) query = assigneeId == "unassigned" ? query.Where(t => t.AssigneeId == null) : query.Where(t => t.AssigneeId == assigneeId);
        if (status is not null) query = query.Where(t => t.Status == status);
        if (priority is not null) query = query.Where(t => t.Priority == priority);
        if (!includeArchived) query = query.Where(t => !t.IsArchived);
        var tasks = await WithNames(query).OrderByDescending(t => t.CreatedAtUtc).ThenByDescending(t => t.Id).ToListAsync(ct);
        var managed = await access.ManagedIds(User, ct);
        return Ok(tasks.Select(t => View(t, managed.Contains(t.ProjectItemId))));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var task = await WithNames(VisibleTasks().AsNoTracking()).SingleOrDefaultAsync(t => t.Id == id, ct);
        return task is null ? NotFound() : Ok(View(task, await access.CanManage(User, task.ProjectItemId, ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Create(TaskWriteRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == request.ProjectItemId, ct);
        if (project is null) return NotFound();
        if (!await access.CanManage(User, project.Id, ct)) return Forbid();
        if (project.Status == "Archived") return Conflict(new { message = "Unarchive the project before changing its tasks." });
        var assignee = string.IsNullOrWhiteSpace(request.AssigneeId) ? null : request.AssigneeId;
        if (assignee is not null && !await access.EligibleAssignee(project.Id, assignee, ct)) return BadRequest(new { message = "Assignee must be an eligible member of this project." });
        var task = new WorkTask { ProjectItemId = project.Id, Project = project, Title = request.Title.Trim(), Description = request.Description?.Trim() ?? "",
            Status = request.Status, Priority = request.Priority, DueDate = request.DueDate, AssigneeId = assignee,
            CreatedByUserId = User.FindFirstValue("sub"), TestingNotes = request.TestingNotes?.Trim() ?? "", CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };
        db.Tasks.Add(task); await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        // Reload names without ever serializing Identity entities.
        await db.Entry(task).Reference(t => t.Assignee).LoadAsync(ct);
        await db.Entry(task).Reference(t => t.CreatedByUser).LoadAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, View(task, true));
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TaskUpdateRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var task = await WithNames(VisibleTasks()).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (task is null) return NotFound();
        var manager = await access.CanManage(User, task.ProjectItemId, ct);
        var develop = User.IsInRole(AppRoles.Developer) && task.AssigneeId == User.FindFirstValue("sub");
        var test = User.IsInRole(AppRoles.Tester);
        if (!manager && !develop && !test) return Forbid();
        if (!task.RowVersion.SequenceEqual(request.RowVersion)) return Conflict(new { message = "This task changed. Reload the current task before saving." });
        if (task.IsArchived || task.Project!.Status == "Archived") return Conflict(new { message = "Archived tasks and tasks in archived projects are read-only." });
        if (request.ProjectItemId != task.ProjectItemId) return BadRequest(new { message = "A task cannot be moved to a different project." });
        var title = request.Title.Trim(); var description = request.Description?.Trim() ?? "";
        var notes = request.TestingNotes?.Trim() ?? "";
        var assignee = string.IsNullOrWhiteSpace(request.AssigneeId) ? null : request.AssigneeId;
        if (!manager && (request.Priority != task.Priority || request.DueDate != task.DueDate || assignee != task.AssigneeId)) return Forbid();
        if (!manager && !develop && (title != task.Title || description != task.Description)) return Forbid();
        if (!manager && !test && notes != task.TestingNotes) return Forbid();
        if (!TaskRules.AllowedStatuses(task.Status, manager, develop, test).Contains(request.Status)) return Forbid();
        if (assignee is not null && !await access.EligibleAssignee(task.ProjectItemId, assignee, ct))
            return BadRequest(new { message = "Assignee must be an eligible member of this project." });
        db.Entry(task).Property(t => t.RowVersion).OriginalValue = request.RowVersion;
        task.Title = title; task.Description = description; task.TestingNotes = notes;
        task.Priority = request.Priority; task.Status = request.Status; task.DueDate = request.DueDate; task.AssigneeId = assignee;
        task.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        // A changed FK can leave the old tracked navigation attached; load the actual current assignee.
        task.Assignee = assignee is null ? null : await db.Users.SingleAsync(u => u.Id == assignee, ct);
        return Ok(View(task, manager));
    }
    [HttpPost("{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, ArchiveTaskRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var task = await WithNames(VisibleTasks()).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (task is null) return NotFound();
        if (!await access.CanManage(User, task.ProjectItemId, ct)) return Forbid();
        if (!task.RowVersion.SequenceEqual(request.RowVersion)) return Conflict(new { message = "This task changed. Reload the current task before archiving." });
        if (task.IsArchived || task.Project!.Status == "Archived") return Conflict(new { message = "This task is already archived or its project is read-only." });
        db.Entry(task).Property(t => t.RowVersion).OriginalValue = request.RowVersion;
        task.IsArchived = true; task.ArchivedAtUtc = DateTime.UtcNow; task.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return Ok(View(task, true));
    }
}


