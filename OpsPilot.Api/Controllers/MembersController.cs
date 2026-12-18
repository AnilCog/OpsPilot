using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
namespace OpsPilot.Api.Controllers;

[ApiController]
[Authorize(Policy = AppRoles.Read)]
[Route("api/projects/{projectId:int}/members")]
public sealed class MembersController(OpsPilotDbContext db, ProjectAccess access) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(int projectId, CancellationToken ct)
    {
        if (!await access.CanView(User, projectId, ct)) return NotFound();
        return Ok(await db.ProjectMembers.AsNoTracking().Where(m => m.ProjectItemId == projectId).OrderBy(m => m.User.Email)
            .Select(m => new { m.UserId, email = m.User.Email, m.CanManage,
                assignable = (m.User.LockoutEnd == null || m.User.LockoutEnd <= DateTimeOffset.UtcNow) && db.UserRoles.Any(ur => ur.UserId == m.UserId && db.Roles.Any(r => r.Id == ur.RoleId && AppRoles.All.Contains(r.Name!))) }).ToListAsync(ct));
    }
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPut("{userId}")]
    public async Task<IActionResult> Put(int projectId, string userId, MemberRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) return NotFound();
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct)) return BadRequest(new { message = "Choose an existing user." });
        var recognized = await db.UserRoles.AnyAsync(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && AppRoles.All.Contains(r.Name!)), ct);
        if (!recognized) return BadRequest(new { message = "The user must have a supported workspace role." });
        if (request.CanManage && !await db.UserRoles.AnyAsync(ur => ur.UserId == userId && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Manager), ct))
            return BadRequest(new { message = "Management membership requires the Project Manager role." });
        var member = await db.ProjectMembers.FindAsync([projectId, userId], ct);
        if (member is null) db.ProjectMembers.Add(new ProjectMember { ProjectItemId = projectId, UserId = userId, CanManage = request.CanManage });
        else member.CanManage = request.CanManage;
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return NoContent();
    }
    [Authorize(Roles = AppRoles.Admin)]
    [HttpDelete("{userId}")]
    public async Task<IActionResult> Delete(int projectId, string userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var member = await db.ProjectMembers.FindAsync([projectId, userId], ct);
        if (member is null) return NotFound();
        if (await db.Tasks.AnyAsync(t => t.ProjectItemId == projectId && t.AssigneeId == userId && !t.IsArchived, ct))
            return Conflict(new { message = "Reassign or archive this user's active tasks before removing membership." });
        if (await db.Issues.AnyAsync(i => i.ProjectItemId == projectId && i.AssigneeId == userId && i.Status != "Closed", ct)
            || await db.Risks.AnyAsync(r => r.ProjectItemId == projectId && r.OwnerId == userId && r.Status != "Closed", ct))
            return Conflict(new { message = "Reassign or close this user's open issues and risks before removing membership." });
        if (await db.GovernanceReviews.AnyAsync(r => r.ProjectItemId == projectId && r.Status != "Completed" && r.Status != "Cancelled" && (r.OwnerId == userId || r.Participants.Any(p => p.UserId == userId)), ct)
            || await db.GovernanceActions.AnyAsync(a => a.Review.ProjectItemId == projectId && a.OwnerId == userId && a.Status != "Completed" && a.Status != "Cancelled", ct))
            return Conflict(new { message = "Reassign or finish governance ownership and remove active review participation before removing membership." });
        if (await db.Releases.AnyAsync(r => r.ProjectItemId == projectId && r.Status != "Released" && r.Status != "Cancelled" &&
            (r.OwnerId == userId || ((r.Status == "Pending Approval" || r.Status == "Approved") && r.Approvals.Any(a => a.Round == r.ApprovalRound && a.ApproverId == userId && (a.Status == "Pending" || a.Status == "Approved")))), ct))
            return Conflict(new { message = "Reassign, revise or finish this user's release ownership/approval commitments before removing membership." });
        db.ProjectMembers.Remove(member);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return NoContent();
    }
}
public sealed class MemberRequest { public bool CanManage { get; set; } }



