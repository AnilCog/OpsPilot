using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using static OpsPilot.Api.Tests.ApiFactory;
namespace OpsPilot.Api.Tests;
public sealed class ReleaseTests(TaskFixture f) : IClassFixture<TaskFixture>
{
    const string Path="/api/releases";
    HttpClient Admin=>f.Clients[AppRoles.Admin];HttpClient PM=>f.Clients[AppRoles.Manager];HttpClient Tester=>f.Clients[AppRoles.Tester];HttpClient Dev=>f.Clients[AppRoles.Developer];
    static int Id(JsonObject r)=>r["id"]!.GetValue<int>();
    static async Task<JsonObject> Read(HttpResponseMessage response,HttpStatusCode code=HttpStatusCode.OK){var text=await response.Content.ReadAsStringAsync();Assert.True(response.StatusCode==code,$"Expected {code}, got {response.StatusCode}: {text}");return JsonNode.Parse(text)!.AsObject();}
    async Task<(int Project,int Other,int Task)> Setup()
    {
        async Task<int> Project(string name)=>Id(await Read(await Post(Admin,"/api/projects",new{name,ownerName="Test"}),HttpStatusCode.Created));
        var project=await Project("Releases");var other=await Project("Private");foreach(var role in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester})Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{project}/members/{f.Ids[role]}",new{canManage=role==AppRoles.Manager},HttpMethod.Put)).StatusCode);
        var task=await Read(await Post(Admin,"/api/tasks",new{projectItemId=project,title="Ready task",testingNotes="Recorded test evidence"}),HttpStatusCode.Created);
        foreach(var state in new[]{"In Progress","Ready for Test","Testing","Done"}){task["status"]=state;task=await Read(await Post(Admin,$"/api/tasks/{Id(task)}",task,HttpMethod.Put));}
        return(project,other,Id(task));
    }
    JsonObject Input(int project,int task)=>new(){["projectItemId"]=project,["name"]="Delivery",["version"]="1.0.0",["ownerId"]=f.Ids[AppRoles.Developer],["plannedDate"]="2026-12-01",["releaseNotes"]="Changes delivered",["testingEvidence"]="Manual test report",["evidenceLinks"]="https://example.test/evidence",["taskIds"]=new JsonArray(task),["issueIds"]=new JsonArray(),["riskIds"]=new JsonArray()};
    async Task<JsonObject> Create(int project,int task)=>await Read(await Post(Admin,Path,Input(project,task)),HttpStatusCode.Created);
    static JsonObject Draft(JsonObject r){var b=new JsonObject();foreach(var key in new[]{"projectItemId","name","version","description","ownerId","plannedDate","releaseNotes","testingEvidence","evidenceLinks","rowVersion"})b[key]=r[key]?.DeepClone();foreach(var (name,plural) in new[]{("taskIds","tasks"),("issueIds","issues"),("riskIds","risks")})b[name]=new JsonArray(r[plural]!.AsArray().Select(n=>n!["id"]!.DeepClone()).ToArray());return b;}
    JsonObject RequestBody(JsonObject r)=>new(){["rowVersion"]=r["rowVersion"]!.DeepClone(),["testerId"]=f.Ids[AppRoles.Tester],["managerId"]=f.Ids[AppRoles.Manager]};
    Task<HttpResponseMessage> Request(JsonObject r,HttpClient? client=null)=>Post(client??Admin,$"{Path}/{Id(r)}/request-approvals",RequestBody(r));
    static JsonObject Command(JsonObject r)=>new(){["rowVersion"]=r["rowVersion"]!.DeepClone(),["comment"]="Reviewed evidence",["deploymentReference"]="https://example.test/deployment/1"};
    Task<HttpResponseMessage> Decide(JsonObject r,string role,string decision="Approved",HttpClient? actor=null){var vote=r["approvals"]!.AsArray().Single(v=>v!["round"]!.GetValue<int>()==r["approvalRound"]!.GetValue<int>()&&v["slot"]!.GetValue<string>()==role)!;var body=Command(r);body["approvalRowVersion"]=vote["rowVersion"]!.DeepClone();body["decision"]=decision;body["decidedByUserId"]="spoofed";return Post(actor??f.Clients[role],$"{Path}/{Id(r)}/approvals/{vote["id"]}/decision",body);}
    async Task<JsonObject> Approved(JsonObject r){r=await Read(await Request(r));r=await Read(await Decide(r,AppRoles.Tester));return await Read(await Decide(r,AppRoles.Manager));}
    [Fact]
    public async Task Full_lifecycle_separated_approvals_release_filters_history_and_SQL_persistence()
    {
        var s=await Setup();var r=await Create(s.Project,s.Task);Assert.True(r["readiness"]!["ready"]!.GetValue<bool>());Assert.Equal(f.Ids[AppRoles.Admin],r["createdByUserId"]!.GetValue<string>());
        var options=(await Admin.GetFromJsonAsync<JsonArray>($"{Path}/{Id(r)}/approver-options"))!;Assert.Equal(2,options.Count);
        r=await Read(await Request(r));Assert.Equal("Pending Approval",r["status"]!.GetValue<string>());Assert.Equal(2,r["approvals"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.Forbidden,(await Decide(r,AppRoles.Tester,actor:Admin)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/release",Command(r))).StatusCode);
        var old=r.DeepClone().AsObject();r=await Read(await Decide(r,AppRoles.Tester));Assert.Equal("Pending Approval",r["status"]!.GetValue<string>());Assert.Equal(HttpStatusCode.Conflict,(await Decide(r,AppRoles.Tester)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Decide(old,AppRoles.Manager)).StatusCode);
        r=await Read(await Decide(r,AppRoles.Manager));Assert.Equal("Approved",r["status"]!.GetValue<string>());Assert.Equal(HttpStatusCode.Forbidden,(await Post(PM,$"{Path}/{Id(r)}/release",Command(r))).StatusCode);
        var invalid=Command(r);invalid["deploymentReference"]="javascript:bad";Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,$"{Path}/{Id(r)}/release",invalid)).StatusCode);
        r=await Read(await Post(Admin,$"{Path}/{Id(r)}/release",Command(r)));Assert.Equal("Released",r["status"]!.GetValue<string>());Assert.EndsWith("Z",r["releasedAtUtc"]!.GetValue<string>());Assert.NotNull(r["actualReleaseDate"]);Assert.False(r["permissions"]!["canEdit"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/cancel",Command(r))).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}",Draft(r),HttpMethod.Put)).StatusCode);
        var date=DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");Assert.Single((await PM.GetFromJsonAsync<JsonArray>($"{Path}?projectId={s.Project}&status=Released&ownerId={f.Ids[AppRoles.Developer]}&plannedFrom=2026-12-01&plannedTo=2026-12-01&releasedFrom={date}&releasedTo={date}"))!);
        var history=(await Tester.GetFromJsonAsync<JsonArray>($"{Path}/{Id(r)}/history"))!;Assert.Equal(5,history.Count);Assert.Contains("ReadinessFingerprint",history[0]!["afterJson"]!.GetValue<string>());Assert.Contains("Recorded test evidence",history[0]!["afterJson"]!.GetValue<string>());Assert.Contains(history,h=>h!["actorId"]!.GetValue<string>()==f.Ids[AppRoles.Tester]);Assert.All(history,h=>Assert.EndsWith("Z",h!["occurredAtUtc"]!.GetValue<string>()));
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await Post(Admin,$"{Path}/{Id(r)}/history",new{})).StatusCode);
        await using var scope=f.Api.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();Assert.Equal("Released",(await db.Releases.AsNoTracking().SingleAsync(v=>v.Id==Id(r))).Status);Assert.Equal(2,await db.ReleaseApprovals.CountAsync(v=>v.ReleaseRecordId==Id(r)&&v.Status=="Approved"));
    }
    [Theory][InlineData(AppRoles.Admin,true)][InlineData(AppRoles.Manager,true)][InlineData(AppRoles.Developer,false)][InlineData(AppRoles.Tester,false)]
    public async Task Global_role_and_membership_manage_boundaries(string role,bool manages)
    {
        var s=await Setup();var result=await Post(f.Clients[role],Path,Input(s.Project,s.Task));Assert.Equal(manages?HttpStatusCode.Created:HttpStatusCode.Forbidden,result.StatusCode);var r=manages?await Read(result,HttpStatusCode.Created):await Create(s.Project,s.Task);
        Assert.Equal(HttpStatusCode.OK,(await f.Clients[role].GetAsync($"{Path}/{Id(r)}")).StatusCode);Assert.Equal(manages?HttpStatusCode.OK:HttpStatusCode.Forbidden,(await Post(f.Clients[role],$"{Path}/{Id(r)}",Draft(r),HttpMethod.Put)).StatusCode);
        r=await Read(await Admin.GetAsync($"{Path}/{Id(r)}"));if(!manages){Assert.Equal(HttpStatusCode.Forbidden,(await Request(r,f.Clients[role])).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Post(f.Clients[role],$"{Path}/{Id(r)}/cancel",Command(r))).StatusCode);}
    }
    [Fact]
    public async Task Rejection_withdraws_pending_round_and_revision_requires_new_approvals()
    {
        var s=await Setup();var r=await Read(await Request(await Create(s.Project,s.Task)));var prior=r.DeepClone().AsObject();r=await Read(await Decide(r,AppRoles.Tester,"Rejected"));Assert.Equal("Rejected",r["status"]!.GetValue<string>());Assert.Contains(r["approvals"]!.AsArray(),v=>v!["status"]!.GetValue<string>()=="Withdrawn");Assert.Equal(HttpStatusCode.Conflict,(await Decide(r,AppRoles.Manager)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Request(r)).StatusCode);r=await Read(await Post(Admin,$"{Path}/{Id(r)}/revise",Command(r)));var body=Draft(r);body["description"]="Remediated";r=await Read(await Post(Admin,$"{Path}/{Id(r)}",body,HttpMethod.Put));r=await Approved(r);Assert.Equal(2,r["approvalRound"]!.GetValue<int>());Assert.Equal(4,r["approvals"]!.AsArray().Count);
        Assert.Equal(HttpStatusCode.Conflict,(await Decide(prior,AppRoles.Tester)).StatusCode);r=await Read(await Post(Admin,$"{Path}/{Id(r)}/release",Command(r)));Assert.Equal("Released",r["status"]!.GetValue<string>());
    }
    [Theory][InlineData("tasks")][InlineData("notes")][InlineData("evidence")][InlineData("testing")][InlineData("taskNotes")][InlineData("taskStatus")][InlineData("archived")][InlineData("issue")][InlineData("risk")]
    public async Task Explicit_SQL_readiness_blocks_request_and_records_no_history(string missing)
    {
        var s=await Setup();var input=Input(s.Project,s.Task);if(missing=="tasks")input["taskIds"]=new JsonArray();if(missing=="notes")input["releaseNotes"]="";if(missing=="testing")input["testingEvidence"]="";if(missing=="evidence")input["evidenceLinks"]="";
        if(missing is "taskNotes" or "taskStatus"){var task=await Read(await Admin.GetAsync($"/api/tasks/{s.Task}"));if(missing=="taskNotes")task["testingNotes"]="";else task["status"]="To Do";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/tasks/{s.Task}",task,HttpMethod.Put)).StatusCode);}
        var r=await Read(await Post(Admin,Path,input),HttpStatusCode.Created);
        if(missing=="archived")Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/tasks/{s.Task}/archive",new{rowVersion=(await Read(await Admin.GetAsync($"/api/tasks/{s.Task}")))["rowVersion"]!.GetValue<string>()})).StatusCode);
        if(missing=="issue")await Read(await Post(Admin,"/api/issues",new{projectItemId=s.Project,title="Blocking",severity="High"}),HttpStatusCode.Created);
        if(missing=="risk")await Read(await Post(Admin,"/api/risks",new{projectItemId=s.Project,title="Blocking",ownerId=f.Ids[AppRoles.Developer],probability=5,impact=5}),HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict,(await Request(r)).StatusCode);var current=await Read(await Admin.GetAsync($"{Path}/{Id(r)}"));Assert.False(current["readiness"]!["ready"]!.GetValue<bool>());Assert.Equal("Draft",current["status"]!.GetValue<string>());Assert.Single((await Admin.GetFromJsonAsync<JsonArray>($"{Path}/{Id(r)}/history"))!);
    }
    [Theory][InlineData("fingerprint")][InlineData("issue")][InlineData("risk")][InlineData("role")][InlineData("manage")][InlineData("lockout")]
    public async Task Final_release_rechecks_readiness_evidence_and_current_approver_eligibility(string changed)
    {
        var s=await Setup();var r=await Approved(await Create(s.Project,s.Task));
        if(changed=="fingerprint"){var task=await Read(await Admin.GetAsync($"/api/tasks/{s.Task}"));task["testingNotes"]="Changed recorded evidence";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/tasks/{s.Task}",task,HttpMethod.Put)).StatusCode);}
        if(changed=="issue")await Read(await Post(Admin,"/api/issues",new{projectItemId=s.Project,title="New blocker",severity="Critical"}),HttpStatusCode.Created);
        if(changed=="risk")await Read(await Post(Admin,"/api/risks",new{projectItemId=s.Project,title="New critical risk",ownerId=f.Ids[AppRoles.Developer],probability=5,impact=5}),HttpStatusCode.Created);
        if(changed=="manage")Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Manager]}",new{canManage=false},HttpMethod.Put)).StatusCode);
        if(changed is "role" or "lockout"){
            await using var scope=f.Api.Services.CreateAsyncScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(f.Ids[AppRoles.Tester]))!;
            if(changed=="role")Assert.True((await users.RemoveFromRoleAsync(user,AppRoles.Tester)).Succeeded);else Assert.True((await users.SetLockoutEndDateAsync(user,DateTimeOffset.UtcNow.AddHours(1))).Succeeded);
            try{Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/release",Command(r))).StatusCode);}finally{if(changed=="role")Assert.True((await users.AddToRoleAsync(user,AppRoles.Tester)).Succeeded);else Assert.True((await users.SetLockoutEndDateAsync(user,null)).Succeeded);}return;
        }
        Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/release",Command(r))).StatusCode);Assert.Equal("Approved",(await Read(await Admin.GetAsync($"{Path}/{Id(r)}")))["status"]!.GetValue<string>());
    }
    [Theory][InlineData("same")][InlineData("wrongRole")][InlineData("owner")][InlineData("creator")][InlineData("requestor")][InlineData("nonmember")][InlineData("notManaging")]
    public async Task Approvers_require_exact_roles_membership_and_separation(string invalid)
    {
        var s=await Setup();var r=await Create(s.Project,s.Task);var body=RequestBody(r);if(invalid=="same")body["managerId"]=f.Ids[AppRoles.Tester];if(invalid=="wrongRole")body["testerId"]=f.Ids[AppRoles.Developer];
        if(invalid=="owner"){var draft=Draft(r);draft["ownerId"]=f.Ids[AppRoles.Tester];r=await Read(await Post(Admin,$"{Path}/{Id(r)}",draft,HttpMethod.Put));body=RequestBody(r);}
        if(invalid=="creator"){var draft=Input(s.Project,s.Task);draft["version"]="created-by-pm";r=await Read(await Post(PM,Path,draft),HttpStatusCode.Created);body=RequestBody(r);}
        if(invalid=="nonmember")Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Tester]}",method:HttpMethod.Delete)).StatusCode);
        if(invalid=="notManaging")Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Manager]}",new{canManage=false},HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(invalid=="requestor"?PM:Admin,$"{Path}/{Id(r)}/request-approvals",body)).StatusCode);
    }
    [Theory][InlineData("name")][InlineData("version")][InlineData("owner")][InlineData("date")][InlineData("link")][InlineData("credentials")][InlineData("duplicateIds")][InlineData("unknown")][InlineData("length")]
    public async Task Invalid_creation_references_and_fields_are_rejected(string invalid)
    {
        var s=await Setup();var input=Input(s.Project,s.Task);if(invalid=="name")input["name"]=" ";if(invalid=="version")input["version"]="bad version";if(invalid=="owner")input["ownerId"]="missing";if(invalid=="date")input.Remove("plannedDate");if(invalid=="link")input["evidenceLinks"]="http://example.test";if(invalid=="credentials")input["evidenceLinks"]="https://user:secret@example.test/";if(invalid=="duplicateIds")input["taskIds"]=new JsonArray(s.Task,s.Task);if(invalid=="unknown")input["riskIds"]=new JsonArray(int.MaxValue);if(invalid=="length")input["releaseNotes"]=new string('x',4001);
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,Path,input)).StatusCode);
    }
    [Theory][InlineData(AppRoles.Manager)][InlineData(AppRoles.Developer)][InlineData(AppRoles.Tester)]
    public async Task Cross_project_reads_commands_and_work_references_are_denied(string role)
    {
        var s=await Setup();var r=await Create(s.Project,s.Task);var actor=f.Clients[role];
        var foreign=await Read(await Post(Admin,"/api/tasks",new{projectItemId=s.Other,title="Hidden task"}),HttpStatusCode.Created);var input=Input(s.Project,s.Task);input["version"]="foreign";input["taskIds"]=new JsonArray(Id(foreign));Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,Path,input)).StatusCode);
        foreach(var member in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester}){if(member==AppRoles.Developer)continue;Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[member]}",method:HttpMethod.Delete)).StatusCode);}
        if(role==AppRoles.Developer){ // Owner membership cannot be removed until the release is terminal; use the truly foreign project below.
            Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Other}/members/{f.Ids[AppRoles.Admin]}",new{canManage=false},HttpMethod.Put)).StatusCode);input=Input(s.Other,Id(foreign));input["ownerId"]=f.Ids[AppRoles.Admin];r=await Read(await Post(Admin,Path,input),HttpStatusCode.Created);
        }
        foreach(var path in new[]{$"{Path}/{Id(r)}",$"{Path}/{Id(r)}/history",$"{Path}/{Id(r)}/approver-options",$"{Path}?projectId={r["projectItemId"]}"})Assert.Equal(HttpStatusCode.NotFound,(await actor.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(actor,$"{Path}/{Id(r)}",Draft(r),HttpMethod.Put)).StatusCode);foreach(var command in new[]{"request-approvals","cancel","revise","release"})Assert.Equal(HttpStatusCode.NotFound,(await Post(actor,$"{Path}/{Id(r)}/{command}",command=="request-approvals"?RequestBody(r):Command(r))).StatusCode);
    }
    [Fact]
    public async Task Concurrency_duplicate_versions_and_terminal_cancellation_are_protected()
    {
        var s=await Setup();var r=await Create(s.Project,s.Task);Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,Path,Input(s.Project,s.Task))).StatusCode);
        var one=Draft(r);one["name"]="One";var two=one.DeepClone().AsObject();two["name"]="Two";var responses=await Task.WhenAll(Post(Admin,$"{Path}/{Id(r)}",one,HttpMethod.Put),Post(PM,$"{Path}/{Id(r)}",two,HttpMethod.Put));Assert.Single(responses,v=>v.StatusCode==HttpStatusCode.OK);Assert.Single(responses,v=>v.StatusCode==HttpStatusCode.Conflict);
        r=await Read(await Admin.GetAsync($"{Path}/{Id(r)}"));r=await Read(await Request(r));var stale=r.DeepClone().AsObject();responses=await Task.WhenAll(Decide(r,AppRoles.Tester),Decide(r,AppRoles.Tester,"Rejected"));Assert.Single(responses,v=>v.StatusCode==HttpStatusCode.OK);Assert.Single(responses,v=>v.StatusCode==HttpStatusCode.Conflict);
        r=await Read(await Admin.GetAsync($"{Path}/{Id(r)}"));Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/cancel",Command(stale))).StatusCode);r=await Read(await Post(Admin,$"{Path}/{Id(r)}/cancel",Command(r)));Assert.Equal("Cancelled",r["status"]!.GetValue<string>());Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}/revise",Command(r))).StatusCode);
    }
    [Fact]
    public async Task Membership_commitments_release_history_and_project_cascade_remain_consistent()
    {
        var s=await Setup();var r=await Read(await Request(await Create(s.Project,s.Task)));foreach(var role in new[]{AppRoles.Manager,AppRoles.Tester,AppRoles.Developer})Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[role]}",method:HttpMethod.Delete)).StatusCode);
        r=await Read(await Post(Admin,$"{Path}/{Id(r)}/cancel",Command(r)));foreach(var role in new[]{AppRoles.Manager,AppRoles.Tester,AppRoles.Developer})Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[role]}",method:HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Tester.GetAsync($"{Path}/{Id(r)}/history")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Admin.GetAsync($"{Path}/{Id(r)}/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}",method:HttpMethod.Delete)).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Admin.GetAsync($"{Path}/{Id(r)}")).StatusCode);
        await using var scope=f.Api.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();Assert.False(await db.ReleaseHistory.AnyAsync(h=>h.ReleaseRecordId==Id(r)));
    }
    [Fact]
    public async Task Anonymous_CSRF_bad_versions_and_archived_projects_are_handled()
    {
        var s=await Setup();var r=await Create(s.Project,s.Task);using var anon=f.Api.Browser();foreach(var path in new[]{Path,$"{Path}/{Id(r)}",$"{Path}/{Id(r)}/history",$"{Path}/{Id(r)}/approver-options"})Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync(path)).StatusCode);
        foreach(var (path,body) in new[]{(Path,Input(s.Project,s.Task)),($"{Path}/{Id(r)}/request-approvals",RequestBody(r)),($"{Path}/{Id(r)}/cancel",Command(r)),($"{Path}/{Id(r)}/revise",Command(r)),($"{Path}/{Id(r)}/release",Command(r))}){Assert.Equal(HttpStatusCode.Unauthorized,(await anon.PostAsJsonAsync(path,body)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Admin.PostAsJsonAsync(path,body)).StatusCode);}
        var draft=Draft(r);draft.Remove("rowVersion");Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,$"{Path}/{Id(r)}",draft,HttpMethod.Put)).StatusCode);draft=Draft(r);draft["projectItemId"]=s.Other;Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,$"{Path}/{Id(r)}",draft,HttpMethod.Put)).StatusCode);
        var project=await Read(await Admin.GetAsync($"/api/projects/{s.Project}"));project["status"]="Archived";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/projects/{s.Project}",project,HttpMethod.Put)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Request(r)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Admin.GetAsync(Path+"?plannedFrom=2026-12-02&plannedTo=2026-12-01")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Admin.GetAsync(Path+"/2147483647")).StatusCode);
    }

    [Theory][InlineData("tasks")][InlineData("issues")][InlineData("risks")]
    public async Task Included_records_are_same_project_and_readiness_requires_issue_closure_and_critical_risk_acceptance(string kind)
    {
        var s=await Setup();Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Other}/members/{f.Ids[AppRoles.Developer]}",new{canManage=false},HttpMethod.Put)).StatusCode);
        async Task<JsonObject> Work(int p)=>await Read(await Post(Admin,$"/api/{kind}",new{projectItemId=p,title="Related",ownerId=f.Ids[AppRoles.Developer],probability=5,impact=5}),HttpStatusCode.Created);
        var foreign=await Work(s.Other);var local=await Work(s.Project);var input=Input(s.Project,s.Task);var key=kind=="tasks"?"taskIds":kind=="issues"?"issueIds":"riskIds";
        input[key]=new JsonArray(Id(foreign));Assert.Equal(HttpStatusCode.BadRequest,(await Post(Admin,Path,input)).StatusCode);input[key]=new JsonArray(Id(local));var r=await Read(await Post(Admin,Path,input),HttpStatusCode.Created);Assert.False(r["readiness"]!["ready"]!.GetValue<bool>());
        if(kind=="issues"){local["status"]="Closed";local["resolutionNotes"]="Verified closure";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/issues/{Id(local)}",local,HttpMethod.Put)).StatusCode);}
        if(kind=="risks"){local["status"]="Accepted";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/risks/{Id(local)}",local,HttpMethod.Put)).StatusCode);}
        if(kind=="tasks"){foreach(var state in new[]{"In Progress","Ready for Test","Testing","Done"}){local["status"]=state;local["testingNotes"]="Verified testing";local=await Read(await Post(Admin,$"/api/tasks/{Id(local)}",local,HttpMethod.Put));}}
        r=await Read(await Admin.GetAsync($"{Path}/{Id(r)}"));Assert.True(r["readiness"]!["ready"]!.GetValue<bool>());r=await Approved(r);
        Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}",method:HttpMethod.Delete)).StatusCode);
    }
    [Fact]
    public async Task Changed_evidence_blocks_approval_but_named_rejection_is_still_allowed()
    {
        var s=await Setup();var r=await Read(await Request(await Create(s.Project,s.Task)));var task=await Read(await Admin.GetAsync($"/api/tasks/{s.Task}"));task["testingNotes"]="Changed after requesting";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/tasks/{s.Task}",task,HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Decide(r,AppRoles.Tester)).StatusCode);r=await Read(await Tester.GetAsync($"{Path}/{Id(r)}"));Assert.False(r["permissions"]!["canApprove"]!.GetValue<bool>());Assert.True(r["permissions"]!["canReject"]!.GetValue<bool>());r=await Read(await Decide(r,AppRoles.Tester,"Rejected"));Assert.Equal("Rejected",r["status"]!.GetValue<string>());
    }
    [Fact]
    public async Task Approval_commands_require_CSRF_and_comments_and_cannot_edit_approved_decisions()
    {
        var s=await Setup();var r=await Read(await Request(await Create(s.Project,s.Task)));var vote=r["approvals"]!.AsArray().Single(a=>a!["slot"]!.GetValue<string>()==AppRoles.Tester)!;var body=Command(r);body["approvalRowVersion"]=vote["rowVersion"]!.DeepClone();body["decision"]="Approved";var path=$"{Path}/{Id(r)}/approvals/{vote["id"]}/decision";
        using var anonymous=f.Api.Browser();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.PostAsJsonAsync(path,body)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Tester.PostAsJsonAsync(path,body)).StatusCode);body["comment"]=" ";Assert.Equal(HttpStatusCode.BadRequest,(await Post(Tester,path,body)).StatusCode);
        r=await Read(await Decide(r,AppRoles.Tester));Assert.Equal(HttpStatusCode.Conflict,(await Decide(r,AppRoles.Tester,"Rejected")).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"{Path}/{Id(r)}",Draft(r),HttpMethod.Put)).StatusCode);
    }
}

