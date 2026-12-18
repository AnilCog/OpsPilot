using Microsoft.EntityFrameworkCore;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
namespace OpsPilot.Api.Services;
// One SQL projection per scope, shared by dashboard and release commands. No release graphs or per-record queries.
public sealed class ReleaseReadiness(OpsPilotDbContext db)
{
    // Exact .NET whitespace code points; BIN2 avoids collation-dependent bracket comparisons.
    const string NonWhitespace = "%[^\u0009\u000A\u000B\u000C\u000D\u0020\u0085\u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u2028\u2029\u202F\u205F\u3000]%";
    public sealed record Check(string Name,bool Passed,string Detail);
    public sealed class Row
    {
        public int Id { get; set; }
        public int ProjectItemId { get; set; }
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public bool Project { get; set; }
        public bool Owner { get; set; }
        public bool Notes { get; set; }
        public string EvidenceLinks { get; set; } = "";
        public bool Tasks { get; set; }
        public bool Issues { get; set; }
        public int BlockingIssues { get; set; }
        public bool Risks { get; set; }
        public int BlockingRisks { get; set; }
        public Check[] Checks() => [
            new("Project",Project,"Project must not be Archived."),
            new("Owner",Owner,"Owner must remain an eligible project member."),
            new("Release evidence",Notes && ReleaseRules.ValidEvidence(EvidenceLinks) && ReleaseRules.Evidence(EvidenceLinks).Length > 0,"Release notes, testing evidence and supporting HTTPS references are required; external content is not automatically verified."),
            new("Included task testing",Tasks,"Include at least one unarchived Done task with recorded TestingNotes. This is recorded evidence, not a CI test run."),
            new("Included issues",Issues,"Every included issue must be Closed."),
            new("Blocking project issues",BlockingIssues == 0,$"High/Critical issues requiring closure: {BlockingIssues}."),
            new("Included risks",Risks,"Included Critical risks must be Accepted or Closed."),
            new("Critical project risks",BlockingRisks == 0,$"Critical risks requiring acceptance/closure: {BlockingRisks}.") ];
    }
    public IQueryable<Row> Query(IQueryable<ReleaseRecord> releases,DateTimeOffset now)
    {
        var critical = RiskRules.Levels.Single(l => l.Name == "Critical").Min;
        return releases.Select(r => new Row {
            Id = r.Id,ProjectItemId = r.ProjectItemId,Name = r.Name,Version = r.Version,Project = r.Project.Status != "Archived",
            Owner = db.ProjectMembers.Any(m => m.ProjectItemId == r.ProjectItemId && m.UserId == r.OwnerId && (m.User.LockoutEnd == null || m.User.LockoutEnd <= now)
                && db.UserRoles.Any(ur => ur.UserId == m.UserId && db.Roles.Any(role => role.Id == ur.RoleId && AppRoles.All.Contains(role.Name!)))),
            Notes = EF.Functions.Like(EF.Functions.Collate(r.ReleaseNotes,"Latin1_General_100_BIN2"),NonWhitespace) && EF.Functions.Like(EF.Functions.Collate(r.TestingEvidence,"Latin1_General_100_BIN2"),NonWhitespace),
            EvidenceLinks = r.EvidenceLinks,
            Tasks = r.Tasks.Any() && !r.Tasks.Any(l => l.Task.ProjectItemId != r.ProjectItemId || l.Task.IsArchived || l.Task.Status != "Done" || !EF.Functions.Like(EF.Functions.Collate(l.Task.TestingNotes,"Latin1_General_100_BIN2"),NonWhitespace)),
            Issues = !r.Issues.Any(l => l.Issue.ProjectItemId != r.ProjectItemId || l.Issue.Status != "Closed"),
            BlockingIssues = db.Issues.Count(i => i.ProjectItemId == r.ProjectItemId && (i.Severity == "High" || i.Severity == "Critical") && i.Status != "Closed"),
            Risks = !r.Risks.Any(l => l.Risk.ProjectItemId != r.ProjectItemId || l.Risk.Score >= critical && l.Risk.Status != "Accepted" && l.Risk.Status != "Closed"),
            BlockingRisks = db.Risks.Count(i => i.ProjectItemId == r.ProjectItemId && i.Score >= critical && i.Status != "Accepted" && i.Status != "Closed") });
    }
}
