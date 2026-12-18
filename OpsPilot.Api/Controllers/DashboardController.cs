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
[ApiController, Authorize(Policy = AppRoles.Read), Route("api/dashboard")]
public sealed class DashboardController(OpsPilotDbContext db,ProjectAccess access,ReleaseReadiness releaseReadiness,TimeProvider clock) : ControllerBase
{
    public sealed record Bucket(string Name,int Count);
    static Bucket[] Buckets(IEnumerable<Bucket> values,IEnumerable<string> names)
    {
        var source = values.ToDictionary(b => b.Name,b => b.Count);var known = names.ToArray();
        return known.Select(name => new Bucket(name,source.GetValueOrDefault(name))).Append(new Bucket("Other",source.Where(p => !known.Contains(p.Key)).Sum(p => p.Value))).ToArray();
    }
    public static decimal? Completion(int done,int total) => total == 0 ? null : Math.Round(100m*done/total,1,MidpointRounding.AwayFromZero);
    public static string Health(string status,int tasks,int overdue,int issues,int risks,int actions) => status == "Archived" ? "Archived" : overdue+issues+risks+actions > 0 ? "Attention" : tasks == 0 ? "No task data" : "No flagged blockers";
    static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value,DateTimeKind.Utc);
    sealed record Activity(int Id,string Source,int ProjectId,string ProjectName,int ParentId,string Title,string Action,string ActorEmail,DateTime AtUtc);
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] DashboardFilter filter,CancellationToken ct)
    {
        var now = clock.GetUtcNow();var today = DateOnly.FromDateTime(now.UtcDateTime);var end = today.AddDays(filter.WindowDays);var actor = User.FindFirstValue("sub")!;
        // Consistent scoped aggregates/highlights while membership and business records may be changing.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var projects = access.Visible(User).AsNoTracking();
        if(filter.ProjectId.HasValue){if(!await projects.AnyAsync(p => p.Id == filter.ProjectId,ct))return NotFound();projects = projects.Where(p => p.Id == filter.ProjectId);}
        var search = filter.Search?.Trim() ?? "";if(search.Length > 0)projects = projects.Where(p => p.Name.Contains(search));
        var allIds = projects.Select(p => p.Id);var ids = projects.Where(p => p.Status != "Archived").Select(p => p.Id);
        var tasks = db.Tasks.AsNoTracking().Where(t => ids.Contains(t.ProjectItemId) && !t.IsArchived);
        var issues = db.Issues.AsNoTracking().Where(i => ids.Contains(i.ProjectItemId));var unresolved = issues.Where(i => i.Status != "Closed");
        var risks = db.Risks.AsNoTracking().Where(r => ids.Contains(r.ProjectItemId) && r.Status != "Closed");
        var reviews = db.GovernanceReviews.AsNoTracking().Where(r => ids.Contains(r.ProjectItemId));
        var actions = db.GovernanceActions.AsNoTracking().Where(a => ids.Contains(a.Review.ProjectItemId) && a.Review.Status != "Completed" && a.Review.Status != "Cancelled" && (a.Status == "Open" || a.Status == "In Progress"));
        var releases = db.Releases.AsNoTracking().Where(r => ids.Contains(r.ProjectItemId));
        var upcomingReleases = releases.Where(r => r.Status == "Draft" || r.Status == "Pending Approval" || r.Status == "Approved");
        var approvals = db.ReleaseApprovals.AsNoTracking().Where(a => ids.Contains(a.Release.ProjectItemId) && a.Release.Status == "Pending Approval" && a.Round == a.Release.ApprovalRound && a.Status == "Pending");
        var critical = RiskRules.Levels.Single(l => l.Name == "Critical").Min;
        var projectBuckets = Buckets(await projects.GroupBy(p => p.Status).Select(g => new Bucket(g.Key,g.Count())).ToListAsync(ct),["Planning","Active","Completed","Archived"]);
        var taskBuckets = Buckets(await tasks.GroupBy(t => t.Status).Select(g => new Bucket(g.Key,g.Count())).ToListAsync(ct),TaskRules.Statuses);
        var taskTotal = taskBuckets.Sum(b => b.Count);var done = taskBuckets.Single(b => b.Name == "Done").Count;var overdueTasks = await tasks.CountAsync(t => t.Status != "Done" && t.DueDate < today,ct);
        var issueBuckets = Buckets(await issues.GroupBy(i => i.Status).Select(g => new Bucket(g.Key,g.Count())).ToListAsync(ct),IssueRules.Statuses);
        var severity = Buckets(await unresolved.GroupBy(i => i.Severity).Select(g => new Bucket(g.Key,g.Count())).ToListAsync(ct),TaskRules.Priorities);
        var riskScores = await risks.GroupBy(r => r.Score).Select(g => new {Score = g.Key,Count = g.Count()}).ToListAsync(ct);
        var levels = RiskRules.Levels.Select(l => new Bucket(l.Name,riskScores.Where(g => g.Score >= l.Min && g.Score <= l.Max).Sum(g => g.Count)))
            .Append(new Bucket("Other",riskScores.Where(g => !RiskRules.Levels.Any(l => g.Score >= l.Min && g.Score <= l.Max)).Sum(g => g.Count))).ToArray();
        var riskBlockers = await risks.CountAsync(r => r.Score >= critical && r.Status != "Accepted",ct);
        var governance = await actions.GroupBy(a => 1).Select(g => new {Outstanding = g.Count(),Overdue = g.Count(a => a.DueDate < today)}).SingleOrDefaultAsync(ct);
        var reviewCounts = await reviews.GroupBy(r => 1).Select(g => new {Upcoming = g.Count(r => r.Status == "Scheduled" && r.ScheduledDate >= today && r.ScheduledDate < end),Overdue = g.Count(r => r.Status == "Scheduled" && r.ScheduledDate < today)}).SingleOrDefaultAsync(ct);
        var releaseCounts = await upcomingReleases.GroupBy(r => 1).Select(g => new {Upcoming = g.Count(r => r.PlannedDate >= today && r.PlannedDate < end),Overdue = g.Count(r => r.PlannedDate < today)}).SingleOrDefaultAsync(ct);
        var currentRejected = await releases.CountAsync(r => r.Status == "Rejected",ct);
        var approvalCounts = await approvals.GroupBy(a => 1).Select(g => new {Pending = g.Count(),Mine = g.Count(a => a.ApproverId == actor)}).SingleOrDefaultAsync(ct);
        var rejectedRounds = await db.ReleaseApprovals.Where(a => ids.Contains(a.Release.ProjectItemId) && a.Status == "Rejected").Select(a => new {a.ReleaseRecordId,a.Round}).Distinct().CountAsync(ct);
        var readinessRows = await releaseReadiness.Query(releases.Where(r => r.Status != "Released" && r.Status != "Cancelled"),now).ToListAsync(ct);
        var readiness = readinessRows.Select(r => new {r.Id,r.ProjectItemId,r.Name,r.Version,Checks = r.Checks()}).ToArray();
        var readinessGroups = readiness.SelectMany(r => r.Checks).GroupBy(c => c.Name).Select(g => new Bucket(g.Key,g.Count(c => !c.Passed))).ToArray();
        var projectRows = await projects.OrderBy(p => p.Name).ThenBy(p => p.Id).Take(20).Select(p => new {
            p.Id,p.Name,p.Status,
            Tasks = db.Tasks.Count(t => t.ProjectItemId == p.Id && !t.IsArchived && p.Status != "Archived"),
            Done = db.Tasks.Count(t => t.ProjectItemId == p.Id && !t.IsArchived && t.Status == "Done" && p.Status != "Archived"),
            Overdue = db.Tasks.Count(t => t.ProjectItemId == p.Id && !t.IsArchived && t.Status != "Done" && t.DueDate < today && p.Status != "Archived"),
            Issues = db.Issues.Count(i => i.ProjectItemId == p.Id && i.Status != "Closed" && (i.Severity == "High" || i.Severity == "Critical") && p.Status != "Archived"),
            Risks = db.Risks.Count(r => r.ProjectItemId == p.Id && r.Status != "Closed" && r.Status != "Accepted" && r.Score >= critical && p.Status != "Archived"),
            Actions = db.GovernanceActions.Count(a => a.Review.ProjectItemId == p.Id && a.Review.Status != "Completed" && a.Review.Status != "Cancelled" && (a.Status == "Open" || a.Status == "In Progress") && a.DueDate < today && p.Status != "Archived") }).ToListAsync(ct);
        var lateTasks = await tasks.Where(t => t.Status != "Done" && t.DueDate < today).OrderBy(t => t.DueDate).ThenBy(t => t.Id).Take(10).Select(t => new {t.Id,projectId = t.ProjectItemId,projectName = t.Project!.Name,t.Title,t.Status,t.DueDate}).ToListAsync(ct);
        var lateActions = await actions.Where(a => a.DueDate < today).OrderBy(a => a.DueDate).ThenBy(a => a.Id).Take(10).Select(a => new {a.Id,reviewId = a.GovernanceReviewId,projectId = a.Review.ProjectItemId,projectName = a.Review.Project.Name,a.Description,a.Status,a.DueDate}).ToListAsync(ct);
        var riskHighlights = await risks.OrderByDescending(r => r.Score).ThenBy(r => r.Id).Take(10).Select(r => new {r.Id,projectId = r.ProjectItemId,projectName = r.Project.Name,r.Title,r.Status,r.Score}).ToListAsync(ct);
        var upcomingReviews = await reviews.Where(r => r.Status == "Scheduled" && r.ScheduledDate >= today && r.ScheduledDate < end).OrderBy(r => r.ScheduledDate).ThenBy(r => r.Id).Take(10).Select(r => new {r.Id,projectId = r.ProjectItemId,projectName = r.Project.Name,r.Title,r.ScheduledDate}).ToListAsync(ct);
        var releaseHighlights = await upcomingReleases.Where(r => r.PlannedDate >= today && r.PlannedDate < end).OrderBy(r => r.PlannedDate).ThenBy(r => r.Id).Take(10).Select(r => new {r.Id,projectId = r.ProjectItemId,projectName = r.Project.Name,r.Name,r.Version,r.Status,r.PlannedDate}).ToListAsync(ct);
        var pending = await approvals.OrderByDescending(a => a.ApproverId == actor).ThenBy(a => a.RequestedAtUtc).ThenBy(a => a.Id).Take(10).Select(a => new {a.Id,releaseId = a.ReleaseRecordId,projectId = a.Release.ProjectItemId,projectName = a.Release.Project.Name,releaseName = a.Release.Name,a.Slot,a.ApproverId,approverEmail = a.Approver.Email,a.RequestedAtUtc}).ToListAsync(ct);
        // Governance and release history are the only existing audited sources; never load snapshots/comments here.
        var govHistory = await db.GovernanceHistory.AsNoTracking().Where(h => ids.Contains(h.Review.ProjectItemId)).OrderByDescending(h => h.OccurredAtUtc).ThenByDescending(h => h.Id).Take(20)
            .Select(h => new Activity(h.Id,"Governance",h.Review.ProjectItemId,h.Review.Project.Name,h.GovernanceReviewId,h.Review.Title,h.Action,h.ActorEmail,h.OccurredAtUtc)).ToListAsync(ct);
        var relHistory = await db.ReleaseHistory.AsNoTracking().Where(h => ids.Contains(h.Release.ProjectItemId)).OrderByDescending(h => h.OccurredAtUtc).ThenByDescending(h => h.Id).Take(20)
            .Select(h => new Activity(h.Id,"Release",h.Release.ProjectItemId,h.Release.Project.Name,h.ReleaseRecordId,h.Release.Name,h.Action,h.ActorEmail,h.OccurredAtUtc)).ToListAsync(ct);
        var activity = govHistory.Concat(relHistory).OrderByDescending(h => h.AtUtc).ThenBy(h => h.Source,StringComparer.Ordinal).ThenByDescending(h => h.Id).Take(20)
            .Select(h => new {h.Id,h.Source,h.ProjectId,h.ProjectName,h.ParentId,h.Title,h.Action,h.ActorEmail,atUtc = Utc(h.AtUtc)}).ToArray();
        await tx.CommitAsync(ct);
        return Ok(new {asOfUtc = now.UtcDateTime,today,windowEndExclusive = end,windowLastDateInclusive = end.AddDays(-1),filter.WindowDays,scope = new {filter.ProjectId,search,operationalProjectsExcludeArchived = true},limits = new {projects = 20,highlights = 10,activity = 20},
            projects = new {total = projectBuckets.Sum(b => b.Count),active = projectBuckets.Single(b => b.Name == "Active").Count,archived = projectBuckets.Single(b => b.Name == "Archived").Count,byStatus = projectBuckets},
            tasks = new {total = taskTotal,open = taskTotal-done,completed = done,overdue = overdueTasks,completionPercent = Completion(done,taskTotal),byStatus = taskBuckets},
            issues = new {total = issueBuckets.Sum(b => b.Count),open = severity.Sum(b => b.Count),criticalBlockers = severity.Single(b => b.Name == "Critical").Count,releaseBlockers = severity.Where(b => b.Name is "High" or "Critical").Sum(b => b.Count),byStatus = issueBuckets,bySeverity = severity},
            risks = new {open = levels.Sum(b => b.Count),unacceptedCritical = riskBlockers,byLevel = levels,levelBounds = RiskRules.Levels},
            governance = new {outstandingActions = governance?.Outstanding ?? 0,overdueActions = governance?.Overdue ?? 0,upcomingReviews = reviewCounts?.Upcoming ?? 0,overdueScheduledReviews = reviewCounts?.Overdue ?? 0},
            releases = new {upcoming = releaseCounts?.Upcoming ?? 0,overduePlanned = releaseCounts?.Overdue ?? 0,pendingApprovals = approvalCounts?.Pending ?? 0,myPendingApprovals = approvalCounts?.Mine ?? 0,rejectedRounds,currentRejected,
                readiness = new {candidates = readiness.Length,blockedReleases = readiness.Count(r => r.Checks.Any(c => !c.Passed)),unmetChecks = readiness.Sum(r => r.Checks.Count(c => !c.Passed)),byCheck = Buckets(readinessGroups,["Project","Owner","Release evidence","Included task testing","Included issues","Blocking project issues","Included risks","Critical project risks"]).Where(b => b.Name != "Other")}},
            projectHealth = projectRows.Select(p => new {p.Id,p.Name,p.Status,taskTotal = p.Tasks,completedTasks = p.Done,completionPercent = Completion(p.Done,p.Tasks),overdueTasks = p.Overdue,blockingIssues = p.Issues,unacceptedCriticalRisks = p.Risks,overdueActions = p.Actions,health = Health(p.Status,p.Tasks,p.Overdue,p.Issues,p.Risks,p.Actions)}),
            highlights = new {overdueTasks = lateTasks,overdueActions = lateActions,risks = riskHighlights.Select(r => new {r.Id,r.projectId,r.projectName,r.Title,r.Status,r.Score,riskLevel = RiskRules.Levels.FirstOrDefault(l => r.Score >= l.Min && r.Score <= l.Max)?.Name ?? "Other"}),upcomingReviews,upcomingReleases = releaseHighlights,
                pendingApprovals = pending.Select(a => new {a.Id,a.releaseId,a.projectId,a.projectName,a.releaseName,a.Slot,a.ApproverId,a.approverEmail,requestedAtUtc = Utc(a.RequestedAtUtc),isMine = a.ApproverId == actor})},activity});
    }
}

