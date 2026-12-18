using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using static OpsPilot.Api.Tests.ApiFactory;
namespace OpsPilot.Api.Tests;
public sealed class GovernanceTests(TaskFixture f) : IClassFixture<TaskFixture>
{
    const string Path = "/api/governance/reviews";
    HttpClient Admin => f.Clients[AppRoles.Admin]; HttpClient Manager => f.Clients[AppRoles.Manager]; HttpClient Dev => f.Clients[AppRoles.Developer];
    static int Id(JsonObject r) => r["id"]!.GetValue<int>();
    static async Task<JsonObject> Read(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync(); Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {text}"); return JsonNode.Parse(text)!.AsObject();
    }
    async Task<(int Project,int Other)> Setup()
    {
        async Task<int> Project(string name) => Id(await Read(await Post(Admin,"/api/projects",new {name,ownerName="Test"}),HttpStatusCode.Created));
        var project=await Project("Governance");var other=await Project("Private");
        foreach(var role in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester}) Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{project}/members/{f.Ids[role]}",new{canManage=role==AppRoles.Manager},HttpMethod.Put)).StatusCode);
        return(project,other);
    }
    JsonObject Input(int project) => new() { ["projectItemId"]=project,["title"]="Review delivery",["description"]="Control scope",["ownerId"]=f.Ids[AppRoles.Manager],
        ["participantIds"]=new JsonArray(f.Ids[AppRoles.Developer],f.Ids[AppRoles.Tester]),["status"]="Draft",["scheduledDate"]=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd"),["reviewDate"]=null };
    static JsonObject Draft(JsonObject r)
    {
        var input=new JsonObject();foreach(var key in new[]{"projectItemId","title","description","ownerId","status","scheduledDate","reviewDate","rowVersion"})input[key]=r[key]?.DeepClone();
        input["participantIds"]=new JsonArray(r["participants"]!.AsArray().Select(p=>p!["userId"]!.DeepClone()).ToArray());return input;
    }
    Task<HttpResponseMessage> Update(JsonObject r,HttpClient? client=null) => Post(client??Manager,$"{Path}/{Id(r)}",Draft(r),HttpMethod.Put);
    async Task<JsonObject> Create(int project) => await Read(await Post(Manager,Path,Input(project)),HttpStatusCode.Created);
    async Task<JsonObject> Start(JsonObject r)
    {
        r["status"]="Scheduled";r=await Read(await Update(r));r["status"]="In Progress";r["reviewDate"]=DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");return await Read(await Update(r));
    }
    JsonObject ActionInput(JsonObject r,string? role=null) => new() { ["description"]="Follow up",["ownerId"]=f.Ids[role??AppRoles.Developer],["dueDate"]=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd"),["status"]="Open",["reviewRowVersion"]=r["rowVersion"]!.DeepClone() };
    static JsonObject ActionDraft(JsonObject r,int index=0)
    {
        var a=r["actions"]![index]!.DeepClone().AsObject();a["reviewRowVersion"]=r["rowVersion"]!.DeepClone();return a;
    }
    Task<HttpResponseMessage> SaveAction(JsonObject r,JsonObject a,HttpClient? client=null) => Post(client??Manager,$"{Path}/{Id(r)}/actions/{Id(a)}",a,HttpMethod.Put);
    static JsonObject DecisionInput(JsonObject r) => new(){["decisionText"]="Proceed with mitigations",["rationale"]="Evidence reviewed",["reviewRowVersion"]=r["rowVersion"]!.DeepClone(),["decisionMakerId"]="spoofed",["decidedAtUtc"]="2000-01-01"};
    [Theory]
    [InlineData(AppRoles.Admin,true)] [InlineData(AppRoles.Manager,true)] [InlineData(AppRoles.Developer,false)] [InlineData(AppRoles.Tester,false)]
    public async Task Role_matrix_scopes_reads_and_management(string role,bool manage)
    {
        var s=await Setup();var client=f.Clients[role];var result=await Post(client,Path,Input(s.Project));Assert.Equal(manage?HttpStatusCode.Created:HttpStatusCode.Forbidden,result.StatusCode);
        var r=manage?await Read(result,HttpStatusCode.Created):await Create(s.Project);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"{Path}/{Id(r)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"{Path}/{Id(r)}/history")).StatusCode);
        Assert.Equal(manage?HttpStatusCode.OK:HttpStatusCode.Forbidden,(await Update(r,client)).StatusCode);
        r=await Read(await Manager.GetAsync($"{Path}/{Id(r)}"));Assert.Equal(manage?HttpStatusCode.Created:HttpStatusCode.Forbidden,(await Post(client,$"{Path}/{Id(r)}/actions",ActionInput(r))).StatusCode);
    }
    [Fact]
    public async Task Full_lifecycle_decisions_actions_filters_history_and_terminal_preservation()
    {
        var s=await Setup();var r=await Create(s.Project);var id=Id(r);Assert.Equal(f.Ids[AppRoles.Manager],r["createdByUserId"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,$"{Path}/{id}/decisions",DecisionInput(r))).StatusCode);
        r=await Start(r);r=await Read(await Post(Manager,$"{Path}/{id}/decisions",DecisionInput(r)),HttpStatusCode.Created);
        Assert.Equal(f.Ids[AppRoles.Manager],r["decisions"]![0]!["decisionMakerId"]!.GetValue<string>());Assert.EndsWith("Z",r["decisions"]![0]!["decidedAtUtc"]!.GetValue<string>());
        r=await Read(await Post(Manager,$"{Path}/{id}/actions",ActionInput(r)),HttpStatusCode.Created);Assert.True(r["actions"]![0]!["overdue"]!.GetValue<bool>());
        var filtered=await Manager.GetFromJsonAsync<JsonArray>($"{Path}?projectId={s.Project}&status=In%20Progress&ownerId={f.Ids[AppRoles.Manager]}&actionOwnerId={f.Ids[AppRoles.Developer]}&outstandingOnly=true&overdueOnly=true");Assert.Single(filtered!);
        var originalStatus=r["status"]!.DeepClone();r["status"]="Completed";Assert.Equal(HttpStatusCode.Conflict,(await Update(r)).StatusCode);r["status"]=originalStatus;
        var a=ActionDraft(r);a["status"]="Completed";Assert.Equal(HttpStatusCode.BadRequest,(await SaveAction(r,a,Dev)).StatusCode);a["completionDetails"]="Delivered with evidence";r=await Read(await SaveAction(r,a,Dev));
        Assert.NotNull(r["actions"]![0]!["completedAtUtc"]);Assert.False(r["actions"]![0]!["outstanding"]!.GetValue<bool>());Assert.Equal(HttpStatusCode.Conflict,(await SaveAction(r,ActionDraft(r),Dev)).StatusCode);
        r["status"]="Completed";r=await Read(await Update(r));Assert.False(r["permissions"]!["canManage"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.Conflict,(await Update(r)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,$"{Path}/{id}/decisions",DecisionInput(r))).StatusCode);
        Assert.Empty((await Manager.GetFromJsonAsync<JsonArray>($"{Path}?projectId={s.Project}&outstandingOnly=true"))!);
        var history=(await Manager.GetFromJsonAsync<JsonArray>($"{Path}/{id}/history"))!;Assert.Equal(7,history.Count);
        var completed=history.First(h=>h!["recordType"]!.GetValue<string>()=="Action"&&h["beforeJson"]!=null)!;
        Assert.Equal(f.Ids[AppRoles.Developer],completed["actorId"]!.GetValue<string>());Assert.Contains("Completed",completed["afterJson"]!.GetValue<string>());Assert.Contains("Open",completed["beforeJson"]!.GetValue<string>());
        Assert.All(history,h=>{Assert.EndsWith("Z",h!["occurredAtUtc"]!.GetValue<string>());Assert.False(string.IsNullOrWhiteSpace(h["actorEmail"]!.GetValue<string>()));});
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await Post(Manager,$"{Path}/{id}/history",new{})).StatusCode);
        await using var scope=f.Api.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();Assert.Equal("Completed",(await db.GovernanceReviews.AsNoTracking().SingleAsync(v=>v.Id==id)).Status);Assert.Equal(7,await db.GovernanceHistory.CountAsync(h=>h.GovernanceReviewId==id));
    }
    [Theory]
    [InlineData("title")] [InlineData("owner")] [InlineData("participant")] [InlineData("duplicates")] [InlineData("tooMany")] [InlineData("description")] [InlineData("status")] [InlineData("date")] [InlineData("project")]
    public async Task Invalid_review_inputs_rejected_without_history(string field)
    {
        var s=await Setup();var input=Input(s.Project);if(field=="title")input["title"]=" ";if(field=="owner")input["ownerId"]="missing";if(field=="participant")input["participantIds"]=new JsonArray("missing");if(field=="duplicates")input["participantIds"]=new JsonArray(f.Ids[AppRoles.Developer],f.Ids[AppRoles.Developer]);
        if(field=="tooMany")input["participantIds"]=new JsonArray(Enumerable.Range(0,51).Select(i=>JsonValue.Create(i.ToString()) as JsonNode).ToArray());if(field=="description")input["description"]=new string('x',2001);if(field=="status")input["status"]="Completed";if(field=="date")input["reviewDate"]=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");if(field=="project")input["projectItemId"]=int.MaxValue;
        Assert.Equal(field=="project"?HttpStatusCode.NotFound:HttpStatusCode.BadRequest,(await Post(Manager,Path,input)).StatusCode);
        Assert.Empty((await Manager.GetFromJsonAsync<JsonArray>($"{Path}?projectId={s.Project}"))!);
    }
    [Fact]
    public async Task Review_dates_transitions_completion_and_cancellation_constraints()
    {
        var s=await Setup();var r=await Create(s.Project);r["status"]="In Progress";Assert.Equal(HttpStatusCode.Forbidden,(await Update(r)).StatusCode);
        r["status"]="Scheduled";r["scheduledDate"]=null;Assert.Equal(HttpStatusCode.BadRequest,(await Update(r)).StatusCode);r["scheduledDate"]=DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");r=await Read(await Update(r));
        r["status"]="In Progress";Assert.Equal(HttpStatusCode.BadRequest,(await Update(r)).StatusCode);r["reviewDate"]=DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");Assert.Equal(HttpStatusCode.BadRequest,(await Update(r)).StatusCode);r["reviewDate"]=DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");r=await Read(await Update(r));
        r["status"]="Completed";Assert.Equal(HttpStatusCode.BadRequest,(await Update(r)).StatusCode);r["status"]="In Progress";r=await Read(await Post(Manager,$"{Path}/{Id(r)}/actions",ActionInput(r)),HttpStatusCode.Created);
        r["status"]="Cancelled";Assert.Equal(HttpStatusCode.Conflict,(await Update(r)).StatusCode);r["status"]="In Progress";
        var a=ActionDraft(r);a["status"]="Cancelled";a["completionDetails"]="No longer required";Assert.Equal(HttpStatusCode.Forbidden,(await SaveAction(r,a,Dev)).StatusCode);r=await Read(await SaveAction(r,a));r["status"]="Cancelled";r=await Read(await Update(r));Assert.Equal(HttpStatusCode.Conflict,(await Update(r)).StatusCode);
    }
    [Theory] [InlineData(AppRoles.Developer)] [InlineData(AppRoles.Tester)] [InlineData(AppRoles.Manager)]
    public async Task Action_owner_can_progress_but_cannot_reassign_or_change_governance(string role)
    {
        var s=await Setup();var r=await Create(s.Project);if(role==AppRoles.Manager){Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[role]}",new{canManage=false},HttpMethod.Put)).StatusCode);}
        r=await Read(await Post(Admin,$"{Path}/{Id(r)}/actions",ActionInput(r,role)),HttpStatusCode.Created);var client=f.Clients[role];var a=ActionDraft(r);
        a["description"]="Unauthorized change";Assert.Equal(HttpStatusCode.Forbidden,(await SaveAction(r,a,client)).StatusCode);a=ActionDraft(r);a["ownerId"]=f.Ids[AppRoles.Tester==role?AppRoles.Developer:AppRoles.Tester];Assert.Equal(HttpStatusCode.Forbidden,(await SaveAction(r,a,client)).StatusCode);
        a=ActionDraft(r);a["status"]="In Progress";a["completionDetails"]="Working";r=await Read(await SaveAction(r,a,client));Assert.Equal("In Progress",r["actions"]![0]!["status"]!.GetValue<string>());
        var other=role==AppRoles.Tester?Dev:f.Clients[AppRoles.Tester];Assert.Equal(HttpStatusCode.Forbidden,(await SaveAction(r,ActionDraft(r),other)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Update(r,client)).StatusCode);
    }

    [Theory] [InlineData(AppRoles.Manager)] [InlineData(AppRoles.Developer)] [InlineData(AppRoles.Tester)]
    public async Task Cross_project_reads_writes_children_and_history_are_hidden(string role)
    {
        var s=await Setup();Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Other}/members/{f.Ids[AppRoles.Admin]}",new{canManage=false},HttpMethod.Put)).StatusCode);
        var input=Input(s.Other);input["ownerId"]=f.Ids[AppRoles.Admin];input["participantIds"]=new JsonArray();var r=await Read(await Post(Admin,Path,input),HttpStatusCode.Created);var client=f.Clients[role];
        foreach(var path in new[]{$"{Path}/{Id(r)}",$"{Path}/{Id(r)}/history",$"{Path}?projectId={s.Other}"})Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Update(r,client)).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Post(client,$"{Path}/{Id(r)}/decisions",DecisionInput(r))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(client,$"{Path}/{Id(r)}/actions",ActionInput(r))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(client,$"{Path}/{Id(r)}/actions/123",GovernanceActionUpdateBody(r),HttpMethod.Put)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>($"{Path}?projectId={s.Project}"))!);
    }
    // A fully valid shape ensures cross-project authorization, rather than model validation, decides the response.
    JsonObject GovernanceActionUpdateBody(JsonObject r) { var body=ActionInput(r);body["rowVersion"]=r["rowVersion"]!.DeepClone();return body; }
    [Theory] [InlineData("task")] [InlineData("issue")] [InlineData("risk")]
    public async Task Business_links_require_same_project_active_records_and_preserve_historical_links(string kind)
    {
        var s=await Setup();var r=await Start(await Create(s.Project));var endpoint=kind=="task"?"tasks":kind=="issue"?"issues":"risks";var key=kind=="task"?"workTaskId":kind=="issue"?"issueItemId":"riskItemId";
        async Task<JsonObject> Work(int project) { var b=new JsonObject{["projectItemId"]=project,["title"]="Linked",["ownerId"]=f.Ids[AppRoles.Developer],["probability"]=1,["impact"]=1};return await Read(await Post(Admin,$"/api/{endpoint}",b),HttpStatusCode.Created); }
        Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Other}/members/{f.Ids[AppRoles.Developer]}",new{canManage=false},HttpMethod.Put)).StatusCode);
        var foreign=await Work(s.Other);var local=await Work(s.Project);var a=ActionInput(r);a[key]=Id(foreign);Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}/actions",a)).StatusCode);
        var decision=DecisionInput(r);decision[key]=Id(foreign);Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}/decisions",decision)).StatusCode);
        a[key]=Id(local);r=await Read(await Post(Manager,$"{Path}/{Id(r)}/actions",a),HttpStatusCode.Created);decision=DecisionInput(r);decision[key]=Id(local);r=await Read(await Post(Manager,$"{Path}/{Id(r)}/decisions",decision),HttpStatusCode.Created);
        if(kind=="task")Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/tasks/{Id(local)}/archive",new{rowVersion=local["rowVersion"]!.GetValue<string>()})).StatusCode);
        else { local["status"]="Closed";local[kind=="issue"?"resolutionNotes":"closureNotes"]="Terminal work";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/{endpoint}/{Id(local)}",local,HttpMethod.Put)).StatusCode); }
        a=ActionInput(r);a[key]=Id(local);Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}/actions",a)).StatusCode);
        a=ActionDraft(r);a["completionDetails"]="Retain historical link";r=await Read(await SaveAction(r,a));Assert.Equal(Id(local),r["actions"]![0]![key]!.GetValue<int>());
        decision=DecisionInput(r);decision[key]=int.MaxValue;Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}/decisions",decision)).StatusCode);
        // Existing administrative project deletion must still cascade through business and governance records.
        Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}",method:HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Admin.GetAsync($"{Path}/{Id(r)}")).StatusCode);
        await using var scope=f.Api.Services.CreateAsyncScope();Assert.False(await scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>().GovernanceHistory.AnyAsync(h=>h.GovernanceReviewId==Id(r)));
    }
    [Theory] [InlineData("owner")] [InlineData("description")] [InlineData("date")] [InlineData("status")] [InlineData("link")] [InlineData("details")]
    public async Task Invalid_actions_rejected_without_changing_parent_or_history(string invalid)
    {
        var s=await Setup();var r=await Create(s.Project);var a=ActionInput(r);if(invalid=="owner")a["ownerId"]="missing";if(invalid=="description")a["description"]=" ";if(invalid=="date")a.Remove("dueDate");if(invalid=="status")a["status"]="Completed";if(invalid=="link")a["workTaskId"]=int.MaxValue;if(invalid=="details")a["completionDetails"]=new string('x',2001);
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}/actions",a)).StatusCode);var current=await Read(await Manager.GetAsync($"{Path}/{Id(r)}"));Assert.Equal(r["rowVersion"]!.GetValue<string>(),current["rowVersion"]!.GetValue<string>());Assert.Single((await Manager.GetFromJsonAsync<JsonArray>($"{Path}/{Id(r)}/history"))!);
    }
    [Fact]
    public async Task Concurrency_parent_versions_protect_child_and_review_updates()
    {
        var s=await Setup();var r=await Create(s.Project);var old=r.DeepClone().AsObject();var a=ActionInput(r);r=await Read(await Post(Manager,$"{Path}/{Id(r)}/actions",a),HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict,(await Update(old)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,$"{Path}/{Id(r)}/actions",a)).StatusCode);
        var input=Draft(r);input["title"]="Concurrent one";var second=input.DeepClone().AsObject();second["title"]="Concurrent two";
        var responses=await Task.WhenAll(Post(Manager,$"{Path}/{Id(r)}",input,HttpMethod.Put),Post(Admin,$"{Path}/{Id(r)}",second,HttpMethod.Put));Assert.Single(responses,x=>x.StatusCode==HttpStatusCode.OK);Assert.Single(responses,x=>x.StatusCode==HttpStatusCode.Conflict);
        r=await Read(await Manager.GetAsync($"{Path}/{Id(r)}"));a=ActionDraft(r);a["completionDetails"]="Edit one";var b=a.DeepClone().AsObject();b["completionDetails"]="Edit two";
        responses=await Task.WhenAll(SaveAction(r,a),SaveAction(r,b,Dev));Assert.Single(responses,x=>x.StatusCode==HttpStatusCode.OK);Assert.Single(responses,x=>x.StatusCode==HttpStatusCode.Conflict);
        r=await Read(await Manager.GetAsync($"{Path}/{Id(r)}"));a=ActionDraft(r);a["rowVersion"]="AAAAAAAAAAA=";Assert.Equal(HttpStatusCode.Conflict,(await SaveAction(r,a)).StatusCode);
        input=Draft(r);input.Remove("rowVersion");Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}",input,HttpMethod.Put)).StatusCode);
        input=Draft(r);input["projectItemId"]=s.Other;Assert.Equal(HttpStatusCode.BadRequest,(await Post(Manager,$"{Path}/{Id(r)}",input,HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Post(Manager,$"{Path}/{Id(r)}/actions/2147483647",ActionDraft(r),HttpMethod.Put)).StatusCode);
    }
    [Fact]
    public async Task Anonymous_and_CSRF_protect_all_endpoints()
    {
        var s=await Setup();var r=await Create(s.Project);using var anonymous=f.Api.Browser();
        foreach(var path in new[]{Path,$"{Path}/{Id(r)}",$"{Path}/{Id(r)}/history"})Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path)).StatusCode);
        foreach(var (path,method,body) in new[]{(Path,HttpMethod.Post,Input(s.Project)),($"{Path}/{Id(r)}",HttpMethod.Put,Draft(r)),($"{Path}/{Id(r)}/decisions",HttpMethod.Post,DecisionInput(r)),($"{Path}/{Id(r)}/actions",HttpMethod.Post,ActionInput(r)),($"{Path}/{Id(r)}/actions/1",HttpMethod.Put,GovernanceActionUpdateBody(r))}){
            Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.SendAsync(new HttpRequestMessage(method,path){Content=JsonContent.Create(body)})).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,(await Manager.SendAsync(new HttpRequestMessage(method,path){Content=JsonContent.Create(body)})).StatusCode);
        }
    }
    [Fact]
    public async Task Ownership_participation_and_active_actions_block_member_removal_until_finished()
    {
        var s=await Setup();var r=await Create(s.Project);
        foreach(var role in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester})Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[role]}",method:HttpMethod.Delete)).StatusCode);
        r["participants"]=new JsonArray();r=await Read(await Update(r));r=await Read(await Post(Manager,$"{Path}/{Id(r)}/actions",ActionInput(r)),HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Developer]}",method:HttpMethod.Delete)).StatusCode);
        var a=ActionDraft(r);a["status"]="Cancelled";a["completionDetails"]="No longer needed";r=await Read(await SaveAction(r,a));r["status"]="Cancelled";r=await Read(await Update(r));
        foreach(var role in new[]{AppRoles.Manager,AppRoles.Developer,AppRoles.Tester})Assert.Equal(HttpStatusCode.NoContent,(await Post(Admin,$"/api/projects/{s.Project}/members/{f.Ids[role]}",method:HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Dev.GetAsync($"{Path}/{Id(r)}/history")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Admin.GetAsync($"{Path}/{Id(r)}/history")).StatusCode);
    }
    [Fact]
    public async Task Archived_project_and_missing_records_are_handled()
    {
        var s=await Setup();var r=await Start(await Create(s.Project));var project=await Read(await Admin.GetAsync($"/api/projects/{s.Project}"));project["status"]="Archived";Assert.Equal(HttpStatusCode.OK,(await Post(Admin,$"/api/projects/{s.Project}",project,HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Update(r)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,$"{Path}/{Id(r)}/actions",ActionInput(r))).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,$"{Path}/{Id(r)}/decisions",DecisionInput(r))).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Post(Manager,Path,Input(s.Project))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await Manager.GetAsync($"{Path}/2147483647")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Manager.GetAsync($"{Path}/2147483647/history")).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Manager.GetAsync($"{Path}?status=Invalid")).StatusCode);
    }
}

