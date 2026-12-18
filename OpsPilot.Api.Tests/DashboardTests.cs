using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Controllers;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using OpsPilot.Api.Services;
using static OpsPilot.Api.Tests.ApiFactory;
namespace OpsPilot.Api.Tests;
public sealed class DashboardFixture : IAsyncLifetime
{
    public TaskFixture Workspace { get; } = new();
    public QueryCounter Counter { get; } = new();
    public static readonly DateTimeOffset Now = new(2026,10,27,23,59,59,TimeSpan.Zero);
    sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    public DashboardFixture() { Workspace.Api.Clock = new FixedClock();Workspace.Api.Observer = Counter; }
    public Task InitializeAsync() => Workspace.InitializeAsync();
    public Task DisposeAsync() => Workspace.DisposeAsync();
}
public sealed class QueryCounter : DbCommandInterceptor
{
    public int Count;
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken ct = default){Interlocked.Increment(ref Count);return ValueTask.FromResult(result);}
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<object> result,CancellationToken ct = default){Interlocked.Increment(ref Count);return ValueTask.FromResult(result);}
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<int> result,CancellationToken ct = default){Interlocked.Increment(ref Count);return ValueTask.FromResult(result);}
}
public sealed class DashboardTests(DashboardFixture fixture) : IClassFixture<DashboardFixture>
{
    TaskFixture F => fixture.Workspace;
    HttpClient Admin => F.Clients[AppRoles.Admin];HttpClient Tester => F.Clients[AppRoles.Tester];
    static readonly DateOnly Today = DateOnly.FromDateTime(DashboardFixture.Now.UtcDateTime);
    static int Count(JsonNode d,string group,string field) => d[group]![field]!.GetValue<int>();
    static int Bucket(JsonNode d,string group,string list,string name) => d[group]![list]!.AsArray().Single(b => b!["name"]!.GetValue<string>() == name)!["count"]!.GetValue<int>();
    async Task<JsonObject> Read(string query,HttpClient? client=null){var response=await (client??Tester).GetAsync("/api/dashboard"+query);var text=await response.Content.ReadAsStringAsync();Assert.True(response.IsSuccessStatusCode,text);return JsonNode.Parse(text)!.AsObject();}
    sealed record Data(string Prefix,int A,int B,int Archived,int Hidden,int Release,int Review,int DoneTask);
    async Task<Data> Seed()
    {
        await using var scope=F.Api.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();var prefix="Dash-"+Guid.NewGuid().ToString("N");
        ProjectItem P(string suffix,string status)=>new(){Name=prefix+suffix,OwnerName="Display",Status=status};var a=P("-A","Active");var b=P("-B","Planning");var archived=P("-Archived","Archived");var hidden=P("-HiddenSecret","Active");db.Projects.AddRange(a,b,archived,hidden);await db.SaveChangesAsync();
        foreach(var project in new[]{a,b,archived})foreach(var role in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester})db.ProjectMembers.Add(new(){ProjectItemId=project.Id,UserId=F.Ids[role],CanManage=role==AppRoles.Manager});
        WorkTask T(string status,DateOnly? due,bool archive=false)=>new(){ProjectItemId=a.Id,Title="Task "+status,Status=status,DueDate=due,TestingNotes="Passed",IsArchived=archive};
        var done=T("Done",Today.AddDays(-1));db.Tasks.AddRange(T("To Do",Today.AddDays(-1)),T("In Progress",Today),T("Ready for Test",Today.AddDays(1)),T("Testing",null),done,T("Legacy",Today.AddDays(-1)),T("To Do",Today.AddDays(-2),true));
        db.Tasks.AddRange(new WorkTask{ProjectItemId=archived.Id,Title="Archived parent secret",DueDate=Today.AddDays(-10)},new WorkTask{ProjectItemId=hidden.Id,Title="HiddenSecretTask",DueDate=Today.AddDays(-10)});
        foreach(var (severity,status) in new[]{("Low","Open"),("Medium","In Progress"),("High","Resolved"),("Critical","Open"),("Critical","Closed"),("Unknown","Legacy")})db.Issues.Add(new(){ProjectItemId=a.Id,Title="Issue "+severity,Severity=severity,Status=status,ReporterId=F.Ids[AppRoles.Admin]});
        foreach(var (p,i,status) in new[]{(1,1,"Open"),(2,3,"Mitigating"),(3,4,"Open"),(5,5,"Open"),(4,5,"Accepted"),(5,5,"Closed")})db.Risks.Add(new(){ProjectItemId=a.Id,Title="Risk "+status,Probability=p,Impact=i,Status=status,OwnerId=F.Ids[AppRoles.Developer],CreatedByUserId=F.Ids[AppRoles.Admin]});
        GovernanceReview R(string status,DateOnly? date)=>new(){ProjectItemId=a.Id,Title="Review "+status,Status=status,ScheduledDate=date,OwnerId=F.Ids[AppRoles.Manager],CreatedByUserId=F.Ids[AppRoles.Admin]};
        var draft=R("Draft",null);var completed=R("Completed",Today.AddDays(-1));var working=R("In Progress",Today.AddDays(-1));db.GovernanceReviews.AddRange(draft,completed,working,R("Scheduled",Today.AddDays(-1)),R("Scheduled",Today),R("Scheduled",Today.AddDays(29)),R("Scheduled",Today.AddDays(30)));
        void Action(GovernanceReview review,string state,DateOnly due)=>db.GovernanceActions.Add(new(){Review=review,Description="Follow up",OwnerId=F.Ids[AppRoles.Tester],Status=state,DueDate=due});
        Action(draft,"Open",Today.AddDays(-1));Action(draft,"In Progress",Today.AddDays(-1));Action(draft,"Completed",Today.AddDays(-1));Action(working,"Open",Today);Action(completed,"Open",Today.AddDays(-1));
        ReleaseRecord Release(string status,DateOnly date)=>new(){ProjectItemId=a.Id,Name="Release "+status,Version=Guid.NewGuid().ToString("N"),OwnerId=F.Ids[AppRoles.Developer],CreatedByUserId=F.Ids[AppRoles.Admin],Status=status,PlannedDate=date};
        var release=Release("Draft",Today);release.ReleaseNotes="Notes";release.TestingEvidence="Evidence";release.EvidenceLinks="https://example.test/report";release.Tasks.Add(new(){Task=done});
        var pending=Release("Pending Approval",Today.AddDays(29));pending.ApprovalRound=2;var released=Release("Released",Today.AddDays(-1));released.ReleasedAtUtc=DashboardFixture.Now.UtcDateTime;
        db.Releases.AddRange(release,pending,released,Release("Approved",Today.AddDays(30)),Release("Rejected",Today),Release("Cancelled",Today),Release("Draft",Today.AddDays(-1)));
        ReleaseApproval A(ReleaseRecord r,int round,string slot,string state)=>new(){Release=r,Round=round,Slot=slot,Status=state,ApproverId=F.Ids[slot],RequestedByUserId=F.Ids[AppRoles.Admin],RequestedAtUtc=DashboardFixture.Now.UtcDateTime};
        db.ReleaseApprovals.AddRange(A(pending,2,AppRoles.Tester,"Pending"),A(pending,2,AppRoles.Manager,"Pending"),A(pending,1,AppRoles.Tester,"Rejected"),A(pending,1,AppRoles.Manager,"Withdrawn"),A(pending,0,AppRoles.Tester,"Pending"),A(released,1,AppRoles.Tester,"Rejected"));
        db.GovernanceHistory.Add(new(){Review=draft,ActorId=F.Ids[AppRoles.Manager],ActorEmail="manager@example.test",Action="Review edited",RecordType="Review",RecordId=1,OccurredAtUtc=DashboardFixture.Now.UtcDateTime,AfterJson="Sensitive snapshot"});
        db.ReleaseHistory.Add(new(){Release=release,ActorId=F.Ids[AppRoles.Tester],ActorEmail="tester@example.test",Action="Approval rejected",RecordId=1,OccurredAtUtc=DashboardFixture.Now.UtcDateTime,AfterJson="Sensitive snapshot",Comment="Not a dashboard field"});
        var privateReview=new GovernanceReview{ProjectItemId=hidden.Id,Title="HiddenSecretReview",OwnerId=F.Ids[AppRoles.Admin],CreatedByUserId=F.Ids[AppRoles.Admin]};db.GovernanceHistory.Add(new(){Review=privateReview,ActorId=F.Ids[AppRoles.Admin],ActorEmail="hidden@example.test",Action="HiddenSecretEvent",AfterJson="Private",OccurredAtUtc=DashboardFixture.Now.UtcDateTime.AddHours(1)});
        await db.SaveChangesAsync();return new(prefix,a.Id,b.Id,archived.Id,hidden.Id,release.Id,draft.Id,done.Id);
    }
    [Fact]
    public async Task Persisted_statuses_denominators_risks_governance_releases_and_readiness_are_exact()
    {
        var s=await Seed();var d=await Read("?search="+s.Prefix);Assert.Equal(3,Count(d,"projects","total"));Assert.Equal(1,Count(d,"projects","active"));Assert.Equal(1,Count(d,"projects","archived"));
        Assert.Equal(6,Count(d,"tasks","total"));Assert.Equal(5,Count(d,"tasks","open"));Assert.Equal(1,Count(d,"tasks","completed"));Assert.Equal(2,Count(d,"tasks","overdue"));Assert.Equal(16.7m,d["tasks"]!["completionPercent"]!.GetValue<decimal>());Assert.Equal(1,Bucket(d,"tasks","byStatus","Other"));
        Assert.Equal(6,Count(d,"issues","total"));Assert.Equal(5,Count(d,"issues","open"));Assert.Equal(1,Count(d,"issues","criticalBlockers"));Assert.Equal(2,Count(d,"issues","releaseBlockers"));foreach(var severity in new[]{"Low","Medium","High","Critical","Other"})Assert.Equal(1,Bucket(d,"issues","bySeverity",severity));
        Assert.Equal(5,Count(d,"risks","open"));Assert.Equal(1,Count(d,"risks","unacceptedCritical"));Assert.Equal(2,Bucket(d,"risks","byLevel","Critical"));Assert.Equal(1,Bucket(d,"risks","byLevel","Moderate"));
        Assert.Equal(3,Count(d,"governance","outstandingActions"));Assert.Equal(2,Count(d,"governance","overdueActions"));Assert.Equal(2,Count(d,"governance","upcomingReviews"));Assert.Equal(1,Count(d,"governance","overdueScheduledReviews"));
        Assert.Equal(2,Count(d,"releases","upcoming"));Assert.Equal(1,Count(d,"releases","overduePlanned"));Assert.Equal(2,Count(d,"releases","pendingApprovals"));Assert.Equal(1,Count(d,"releases","myPendingApprovals"));Assert.Equal(2,Count(d,"releases","rejectedRounds"));Assert.Equal(1,Count(d,"releases","currentRejected"));
        var readiness=d["releases"]!["readiness"]!;Assert.Equal(5,readiness["candidates"]!.GetValue<int>());Assert.Equal(5,readiness["blockedReleases"]!.GetValue<int>());Assert.Equal(18,readiness["unmetChecks"]!.GetValue<int>());
        Assert.Equal("2026-10-27",d["today"]!.GetValue<string>());Assert.Equal("2026-11-26",d["windowEndExclusive"]!.GetValue<string>());Assert.EndsWith("Z",d["asOfUtc"]!.GetValue<string>());
        var health=d["projectHealth"]!.AsArray();Assert.Equal("Attention",health.Single(p=>p!["id"]!.GetValue<int>()==s.A)!["health"]!.GetValue<string>());Assert.Equal("No task data",health.Single(p=>p!["id"]!.GetValue<int>()==s.B)!["health"]!.GetValue<string>());Assert.Equal("Archived",health.Single(p=>p!["id"]!.GetValue<int>()==s.Archived)!["health"]!.GetValue<string>());
        var serialized=d.ToJsonString();Assert.DoesNotContain("HiddenSecret",serialized);Assert.DoesNotContain("Sensitive snapshot",serialized);Assert.DoesNotContain("Not a dashboard field",serialized);Assert.Equal(2,d["activity"]!.AsArray().Count);Assert.Equal("Governance",d["activity"]![0]!["source"]!.GetValue<string>());
    }
    [Theory][InlineData(AppRoles.Manager)][InlineData(AppRoles.Developer)][InlineData(AppRoles.Tester)]
    public async Task Nonadmins_cannot_infer_hidden_totals_highlights_or_history(string role)
    {
        var s=await Seed();var d=await Read("?search="+s.Prefix,F.Clients[role]);Assert.Equal(3,Count(d,"projects","total"));Assert.DoesNotContain("HiddenSecret",d.ToJsonString());
        Assert.Equal(HttpStatusCode.NotFound,(await F.Clients[role].GetAsync($"/api/dashboard?projectId={s.Hidden}")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await F.Clients[role].GetAsync("/api/dashboard?projectId=2147483647")).StatusCode);
        var empty=await Read("?search="+s.Prefix+"-HiddenSecret",F.Clients[role]);Assert.Equal(0,Count(empty,"projects","total"));Assert.Empty(empty["activity"]!.AsArray());
        var admin=await Read("?search="+s.Prefix,Admin);Assert.Equal(4,Count(admin,"projects","total"));Assert.Contains("HiddenSecretEvent",admin.ToJsonString());
    }
    [Fact]
    public async Task Empty_project_archived_scope_and_search_are_well_defined()
    {
        var s=await Seed();foreach(var query in new[]{"?search=NoSuch"+s.Prefix,$"?projectId={s.B}",$"?projectId={s.Archived}"}){var d=await Read(query);Assert.Equal(0,Count(d,"tasks","total"));Assert.Null(d["tasks"]!["completionPercent"]);Assert.Equal(0,Count(d,"issues","open"));Assert.Empty(d["activity"]!.AsArray());Assert.Equal(0,d["releases"]!["readiness"]!["unmetChecks"]!.GetValue<int>());}
        var a=await Read($"?projectId={s.A}&search=does-not-match");Assert.Equal(0,Count(a,"projects","total"));
    }
    [Theory][InlineData(1,1)][InlineData(30,2)][InlineData(31,3)]
    public async Task Upcoming_windows_include_today_and_exclude_end(int days,int expected)
    {
        var s=await Seed();var d=await Read($"?projectId={s.A}&windowDays={days}");Assert.Equal(expected,Count(d,"governance","upcomingReviews"));Assert.Equal(expected,Count(d,"releases","upcoming"));Assert.Equal(2,Count(d,"tasks","overdue"));Assert.Equal(2,Count(d,"governance","overdueActions"));
    }
    [Theory][InlineData("?windowDays=0")][InlineData("?windowDays=91")][InlineData("?projectId=0")][InlineData("?projectId=bad")]
    public async Task Invalid_filters_are_400_and_anonymous_is_401(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest,(await Admin.GetAsync("/api/dashboard"+query)).StatusCode);using var anon=F.Api.Browser();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync("/api/dashboard")).StatusCode);
    }
    [Fact]
    public async Task Query_roundtrips_are_bounded_when_project_count_grows_and_payload_limits_are_explicit()
    {
        var s=await Seed();fixture.Counter.Count=0;await Read($"?projectId={s.A}");var single=fixture.Counter.Count;
        await using(var scope=F.Api.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();for(var i=0;i<25;i++)db.Projects.Add(new(){Name=s.Prefix+"-bulk"+i,OwnerName="Owner"});await db.SaveChangesAsync();}
        fixture.Counter.Count=0;var many=await Read("?search="+s.Prefix,Admin);var count=fixture.Counter.Count;Assert.InRange(single,1,40);Assert.InRange(count,1,40);Assert.True(count<=single+1,$"Single scope: {single}, expanded: {count}");Assert.Equal(29,Count(many,"projects","total"));Assert.Equal(20,many["projectHealth"]!.AsArray().Count);
    }
    [Fact]
    public async Task Shared_readiness_matches_release_API_and_whitespace_is_not_testing_evidence()
    {
        var s=await Seed();var release=await Admin.GetFromJsonAsync<JsonObject>($"/api/releases/{s.Release}");await using var scope=F.Api.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();var service=scope.ServiceProvider.GetRequiredService<ReleaseReadiness>();var row=await service.Query(db.Releases.Where(r=>r.Id==s.Release),DashboardFixture.Now).SingleAsync();
        var expected=release!["readiness"]!["checks"]!.AsArray().Select(c=>(c!["name"]!.GetValue<string>(),c["passed"]!.GetValue<bool>())).ToArray();Assert.Equal(expected,row.Checks().Select(c=>(c.Name,c.Passed)).ToArray());
        var task=await db.Tasks.SingleAsync(t=>t.Id==s.DoneTask);task.TestingNotes="\t\r\n\u00A0\u2003";await db.SaveChangesAsync();row=await service.Query(db.Releases.Where(r=>r.Id==s.Release),DashboardFixture.Now).SingleAsync();Assert.False(row.Checks().Single(c=>c.Name=="Included task testing").Passed);
    }
    [Fact]
    public async Task Highlights_and_recent_activity_are_bounded_and_deterministically_ordered()
    {
        var s=await Seed();await using(var scope=F.Api.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();for(var i=0;i<24;i++){
            db.Tasks.Add(new(){ProjectItemId=s.A,Title="Late "+i,DueDate=Today.AddDays(-10)});
            db.GovernanceHistory.Add(new(){GovernanceReviewId=s.Review,ActorId=F.Ids[AppRoles.Manager],ActorEmail="actor@example.test",Action="Review edited",OccurredAtUtc=DashboardFixture.Now.UtcDateTime.AddMinutes(i+1),AfterJson="Private snapshot"});}
            await db.SaveChangesAsync();}
        var d=await Read($"?projectId={s.A}");Assert.Equal(26,Count(d,"tasks","overdue"));Assert.Equal(10,d["highlights"]!["overdueTasks"]!.AsArray().Count);Assert.Equal(20,d["activity"]!.AsArray().Count);Assert.DoesNotContain("Private snapshot",d.ToJsonString());
        var times=d["activity"]!.AsArray().Select(h=>DateTimeOffset.Parse(h!["atUtc"]!.GetValue<string>())).ToArray();Assert.Equal(times.OrderDescending(),times);
    }
    [Theory][InlineData(0,0,null)][InlineData(1,3,33.3)][InlineData(2,3,66.7)][InlineData(1,1,100.0)]
    public void Progress_rounding_and_zero_denominator_are_explicit(int done,int total,double? expected){Assert.Equal(expected.HasValue?(decimal?)Convert.ToDecimal(expected):null,DashboardController.Completion(done,total));}
}
