using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using OpsPilot.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
namespace OpsPilot.Api.Controllers;

[Authorize(Policy = AppRoles.Read)]
[ApiController]
[Route("api/[controller]")]
public class ProjectsController(OpsPilotDbContext dbContext, ProjectAccess access) : ControllerBase
{
    private static object View(ProjectItem p, bool canManage) => new { p.Id, p.Name, p.Description, p.OwnerName, p.Status,
        createdAtUtc = DateTime.SpecifyKind(p.CreatedAtUtc, DateTimeKind.Utc), canManage };
    [HttpGet]
    public async Task<IActionResult> GetProjects(CancellationToken ct)
    {
        var projects = await access.Visible(User).AsNoTracking().OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
        var managed = await access.ManagedIds(User, ct);
        return Ok(projects.Select(p => View(p, managed.Contains(p.Id))));
    }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProject(int id, CancellationToken ct)
    {
        var project = await access.Visible(User).AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        return project is null ? NotFound() : Ok(View(project, await access.CanManage(User, id, ct)));
    }
    [Authorize(Policy = AppRoles.Write)]
    [HttpPost]
    public async Task<IActionResult> CreateProject(CreateProjectRequest request, CancellationToken ct)
    {
        var project = new ProjectItem { Name = request.Name.Trim(), OwnerName = request.OwnerName.Trim(),
            Description = request.Description?.Trim() ?? "", Status = request.Status, CreatedAtUtc = DateTime.UtcNow };
        project.Members.Add(new ProjectMember { UserId = User.FindFirstValue("sub")!, CanManage = User.IsInRole(AppRoles.Manager) });
        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetProject), new { id = project.Id }, View(project, true));
    }
    [Authorize(Policy = AppRoles.Write)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateProject(int id, CreateProjectRequest request, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        if (!await access.CanManage(User, id, ct)) return Forbid();
        project.Name = request.Name.Trim(); project.OwnerName = request.OwnerName.Trim();
        project.Description = request.Description?.Trim() ?? ""; project.Status = request.Status;
        await dbContext.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return Ok(View(project, true));
    }
    [Authorize(Policy = AppRoles.Write)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var project = await access.Visible(User).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (project is null) return NotFound();
        if (!await access.CanManage(User, id, ct)) return Forbid();
        dbContext.Projects.Remove(project);
        await dbContext.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return NoContent();
    }
}

public sealed class CreateProjectRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Planning|Active|Completed|Archived)$")]
    public string Status { get; set; } = "Active";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(120)]
    public string Name { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.MaxLength(1000)] public string? Description { get; set; }
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(120)]
    public string OwnerName { get; set; } = string.Empty;
}
