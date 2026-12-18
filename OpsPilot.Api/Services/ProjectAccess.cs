using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
namespace OpsPilot.Api.Services;

public sealed class ProjectAccess(OpsPilotDbContext db)
{
    public IQueryable<ProjectItem> Visible(ClaimsPrincipal user) => user.IsInRole(AppRoles.Admin)
        ? db.Projects : db.Projects.Where(p => p.Members.Any(m => m.UserId == user.FindFirstValue("sub")));
    public Task<bool> CanView(ClaimsPrincipal user, int id, CancellationToken ct = default) => Visible(user).AnyAsync(p => p.Id == id, ct);
    public Task<bool> CanManage(ClaimsPrincipal user, int id, CancellationToken ct = default) => user.IsInRole(AppRoles.Admin)
        ? db.Projects.AnyAsync(p => p.Id == id, ct)
        : db.ProjectMembers.AnyAsync(m => m.ProjectItemId == id && m.UserId == user.FindFirstValue("sub") && m.CanManage && user.IsInRole(AppRoles.Manager), ct);
    public async Task<HashSet<int>> ManagedIds(ClaimsPrincipal user, CancellationToken ct = default) => (await (user.IsInRole(AppRoles.Admin)
        ? db.Projects.Select(p => p.Id)
        : db.ProjectMembers.Where(m => m.UserId == user.FindFirstValue("sub") && m.CanManage && user.IsInRole(AppRoles.Manager)).Select(m => m.ProjectItemId)).ToListAsync(ct)).ToHashSet();
    public Task<bool> EligibleAssignee(int projectId, string userId, CancellationToken ct = default) => db.ProjectMembers.AnyAsync(m =>
        m.ProjectItemId == projectId && m.UserId == userId && (m.User.LockoutEnd == null || m.User.LockoutEnd <= DateTimeOffset.UtcNow)
        && db.UserRoles.Any(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && AppRoles.All.Contains(r.Name!))), ct);
    public Task<bool> ValidTaskLink(int projectId, int? taskId, int? existingTaskId = null, CancellationToken ct = default) => taskId is null
        ? Task.FromResult(true)
        : db.Tasks.AnyAsync(t => t.Id == taskId && t.ProjectItemId == projectId && (!t.IsArchived || t.Id == existingTaskId), ct);
}
