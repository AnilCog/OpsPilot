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

[ApiController, Authorize(Policy = AppRoles.Read), Route("api/risks")]
public sealed class RisksController(OpsPilotDbContext db, ProjectAccess access) : ControllerBase
{
    private IQueryable<RiskItem> Visible()
    {
        var projects = access.Visible(User).Select(p => p.Id);
        return db.Risks.Where(r => projects.Contains(r.ProjectItemId));
    }
    private static IQueryable<RiskItem> Names(IQueryable<RiskItem> query) => query.Include(r => r.Project).Include(r => r.WorkTask).Include(r => r.Owner).Include(r => r.CreatedByUser);
    private object View(RiskItem risk, bool manager)
    {
        var writable = risk.Status != "Closed" && risk.Project.Status != "Archived";
        var manage = manager && writable;
        var owner = writable && risk.OwnerId == User.FindFirstValue("sub");
        return new { risk.Id, risk.ProjectItemId, projectName = risk.Project.Name, risk.WorkTaskId, taskTitle = risk.WorkTask?.Title,
            risk.Title, risk.Description, risk.Probability, risk.Impact, risk.Score, riskLevel = RiskRules.LevelFor(risk.Score), risk.OwnerId, ownerEmail = risk.Owner.Email,
            risk.MitigationPlan, risk.ContingencyPlan, risk.ClosureNotes, risk.Status, risk.ReviewDate, risk.CreatedByUserId, creatorEmail = risk.CreatedByUser.Email,
            createdAtUtc = DateTime.SpecifyKind(risk.CreatedAtUtc, DateTimeKind.Utc), updatedAtUtc = DateTime.SpecifyKind(risk.UpdatedAtUtc, DateTimeKind.Utc),
            closedAtUtc = risk.ClosedAtUtc is DateTime closed ? (DateTime?)DateTime.SpecifyKind(closed, DateTimeKind.Utc) : null, risk.RowVersion,
            permissions = new { canManage = manage, canEditContent = manage, canEditPlans = manage || owner, allowedStatuses = RiskRules.Allowed(risk.Status, manage, owner) } };
    }
    [HttpGet("scale")]
    public IActionResult Scale() => Ok(RiskRules.Scale);
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? projectId, [FromQuery] string? status, [FromQuery] string? ownerId,
        [FromQuery] string? riskLevel, [FromQuery] bool includeClosed, CancellationToken ct)
    {
        if (status is not null && !RiskRules.Statuses.Contains(status) || riskLevel is not null && !RiskRules.Levels.Any(l => l.Name == riskLevel))
            return BadRequest(new { message = "Choose a supported status or risk level." });
        if (projectId.HasValue && !await access.CanView(User, projectId.Value, ct)) return NotFound();
        var query = Visible().AsNoTracking();
        if (projectId.HasValue) query = query.Where(r => r.ProjectItemId == projectId);
        if (status is not null) query = query.Where(r => r.Status == status);
        if (!string.IsNullOrEmpty(ownerId)) query = query.Where(r => r.OwnerId == ownerId);
        if (riskLevel is not null) { var level = RiskRules.Levels.Single(l => l.Name == riskLevel); query = query.Where(r => r.Score >= level.Min && r.Score <= level.Max); }
        if (!includeClosed && status != "Closed") query = query.Where(r => r.Status != "Closed");
        var records = await Names(query).OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id).ToListAsync(ct);
        var managed = await access.ManagedIds(User, ct);
        return Ok(records.Select(r => View(r, managed.Contains(r.ProjectItemId))));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var risk = await Names(Visible().AsNoTracking()).SingleOrDefaultAsync(r => r.Id == id, ct);
        return risk is null ? NotFound() : Ok(View(risk, await access.CanManage(User, risk.ProjectItemId, ct)));
    }
    [HttpPost]
    public async Task<IActionResult> Create(RiskWriteRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == request.ProjectItemId, ct);
        if (project is null) return NotFound();
        if (!await access.CanManage(User, project.Id, ct)) return Forbid();
        if (project.Status == "Archived") return Conflict(new { message = "Archived projects are read-only." });
        if (request.Status != "Open") return BadRequest(new { message = "New risks must start Open." });
        if (!await access.ValidTaskLink(project.Id, request.WorkTaskId, ct: ct)) return BadRequest(new { message = "Linked task must be an active task in this project." });
        if (!await access.EligibleAssignee(project.Id, request.OwnerId, ct)) return BadRequest(new { message = "Owner must be an eligible member of this project." });
        var risk = new RiskItem { ProjectItemId = project.Id, Project = project, CreatedByUserId = User.FindFirstValue("sub")! };
        Apply(risk, request); db.Risks.Add(risk); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); await LoadNames(risk, ct);
        return CreatedAtAction(nameof(Get), new { id = risk.Id }, View(risk, true));
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RiskUpdateRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var risk = await Names(Visible()).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (risk is null) return NotFound();
        var manage = await access.CanManage(User, risk.ProjectItemId, ct);
        var owner = risk.OwnerId == User.FindFirstValue("sub");
        if (!manage && !owner) return Forbid();
        if (!risk.RowVersion.SequenceEqual(request.RowVersion)) return Conflict(new { message = "Risk changed. Reload it before saving." });
        if (risk.Status == "Closed" || risk.Project.Status == "Archived") return Conflict(new { message = "Closed risks and archived projects are read-only." });
        if (request.ProjectItemId != risk.ProjectItemId) return BadRequest(new { message = "A risk cannot move to another project." });
        if (!manage && (request.Title.Trim() != risk.Title || (request.Description?.Trim() ?? "") != risk.Description || request.WorkTaskId != risk.WorkTaskId
            || request.OwnerId != risk.OwnerId || request.Probability != risk.Probability || request.Impact != risk.Impact || (request.ClosureNotes?.Trim() ?? "") != risk.ClosureNotes)) return Forbid();
        if (!RiskRules.Allowed(risk.Status, manage, owner).Contains(request.Status)) return Forbid();
        if (request.Status == "Closed" && string.IsNullOrWhiteSpace(request.ClosureNotes)) return BadRequest(new { message = "Closure notes are required to close a risk." });
        if (!await access.ValidTaskLink(risk.ProjectItemId, request.WorkTaskId, risk.WorkTaskId, ct)) return BadRequest(new { message = "Linked task must belong to this project; new links must be active." });
        if (!await access.EligibleAssignee(risk.ProjectItemId, request.OwnerId, ct)) return BadRequest(new { message = "Owner must be an eligible member of this project." });
        db.Entry(risk).Property(r => r.RowVersion).OriginalValue = request.RowVersion;
        if (request.Status == "Closed") risk.ClosedAtUtc = DateTime.UtcNow;
        Apply(risk, request); risk.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); await LoadNames(risk, ct);
        return Ok(View(risk, manage));
    }
    private static void Apply(RiskItem risk, RiskWriteRequest request)
    {
        risk.Title = request.Title.Trim(); risk.Description = request.Description?.Trim() ?? ""; risk.WorkTaskId = request.WorkTaskId;
        risk.Probability = request.Probability; risk.Impact = request.Impact; risk.OwnerId = request.OwnerId;
        risk.MitigationPlan = request.MitigationPlan?.Trim() ?? ""; risk.ContingencyPlan = request.ContingencyPlan?.Trim() ?? "";
        risk.ClosureNotes = request.ClosureNotes?.Trim() ?? ""; risk.Status = request.Status; risk.ReviewDate = request.ReviewDate;
    }
    private async Task LoadNames(RiskItem risk, CancellationToken ct)
    {
        risk.Owner = await db.Users.SingleAsync(u => u.Id == risk.OwnerId, ct);
        risk.CreatedByUser = await db.Users.SingleAsync(u => u.Id == risk.CreatedByUserId, ct);
        risk.WorkTask = risk.WorkTaskId is null ? null : await db.Tasks.SingleAsync(t => t.Id == risk.WorkTaskId, ct);
    }
}
