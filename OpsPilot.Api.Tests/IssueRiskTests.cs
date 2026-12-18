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

public sealed class IssueRiskTests(TaskFixture f) : IClassFixture<TaskFixture>
{
    HttpClient Admin => f.Clients[AppRoles.Admin];
    HttpClient Manager => f.Clients[AppRoles.Manager];
    HttpClient Dev => f.Clients[AppRoles.Developer];
    HttpClient Tester => f.Clients[AppRoles.Tester];
    static async Task<JsonObject> Read(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {content}");
        return JsonNode.Parse(content)!.AsObject();
    }
    async Task<(int Project, int Other, int Task, int OtherTask)> Setup()
    {
        async Task<int> Project(string name) => (await Read(await Post(Admin, "/api/projects", new { name, ownerName = "Owner" }), HttpStatusCode.Created))["id"]!.GetValue<int>();
        var project = await Project("Issue/risk project"); var other = await Project("Other project");
        foreach (var role in new[] { AppRoles.Manager, AppRoles.Developer, AppRoles.Tester })
            Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, $"/api/projects/{project}/members/{f.Ids[role]}", new { canManage = role == AppRoles.Manager }, HttpMethod.Put)).StatusCode);
        async Task<int> Work(int id) => (await Read(await Post(Admin, "/api/tasks", new { projectItemId = id, title = "Linked work" }), HttpStatusCode.Created))["id"]!.GetValue<int>();
        return (project, other, await Work(project), await Work(other));
    }
    JsonObject Input(string kind, int project, int? task = null, string? owner = null)
    {
        var body = new JsonObject { ["projectItemId"] = project, ["workTaskId"] = task, ["title"] = "Tracked record", ["description"] = "Details", ["status"] = "Open" };
        if (kind == "issues") { body["category"] = "Bug"; body["severity"] = "High"; body["priority"] = "High"; body["assigneeId"] = owner ?? f.Ids[AppRoles.Developer]; body["targetResolutionDate"] = "2026-12-01"; }
        else { body["probability"] = 3; body["impact"] = 4; body["ownerId"] = owner ?? f.Ids[AppRoles.Developer]; body["mitigationPlan"] = "Reduce exposure"; body["contingencyPlan"] = "Fallback"; body["reviewDate"] = "2026-12-02"; }
        return body;
    }
    Task<HttpResponseMessage> Save(string kind, JsonObject body, HttpClient? client = null) => Post(client ?? Manager, $"/api/{kind}/{body["id"]!.GetValue<int>()}", body, HttpMethod.Put);
    static int Id(JsonObject body) => body["id"]!.GetValue<int>();

    [Theory]
    [InlineData(AppRoles.Admin, true)] [InlineData(AppRoles.Manager, true)] [InlineData(AppRoles.Developer, false)] [InlineData(AppRoles.Tester, false)]
    public async Task Role_matrix_reports_issues_but_only_managers_create_risks(string role, bool manages)
    {
        var s = await Setup(); var issueInput = Input("issues", s.Project, s.Task); issueInput["assigneeId"] = null;
        issueInput["reporterId"] = "spoofed";
        var response = await Post(f.Clients[role], "/api/issues", issueInput);
        var issue = await Read(response, HttpStatusCode.Created);
        Assert.EndsWith($"/api/Issues/{Id(issue)}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(f.Ids[role], issue["reporterId"]!.GetValue<string>());
        Assert.EndsWith("Z", issue["createdAtUtc"]!.GetValue<string>());
        Assert.Equal(8, Convert.FromBase64String(issue["rowVersion"]!.GetValue<string>()).Length);
        Assert.Equal(HttpStatusCode.OK, (await f.Clients[role].GetAsync($"/api/issues/{Id(issue)}")).StatusCode);
        Assert.Equal(manages ? HttpStatusCode.Created : HttpStatusCode.Forbidden, (await Post(f.Clients[role], "/api/risks", Input("risks", s.Project, s.Task))).StatusCode);
        if (!manages)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(f.Clients[role], "/api/issues", Input("issues", s.Project))).StatusCode);
            issue["title"] = "Reporter alone does not grant edits";
            Assert.Equal(HttpStatusCode.Forbidden, (await Save("issues", issue, f.Clients[role])).StatusCode);
        }
    }
    [Fact]
    public async Task Assigned_developer_resolves_and_tester_verifies_issue_with_notes()
    {
        var s = await Setup(); var issue = await Read(await Post(Manager, "/api/issues", Input("issues", s.Project, s.Task)), HttpStatusCode.Created);
        var id = Id(issue); var illegal = issue.DeepClone().AsObject(); illegal["priority"] = "Critical";
        Assert.Equal(HttpStatusCode.Forbidden, (await Save("issues", illegal, Dev)).StatusCode);
        illegal = issue.DeepClone().AsObject(); illegal["status"] = "Resolved"; illegal["resolutionNotes"] = "Skip progress";
        Assert.Equal(HttpStatusCode.Forbidden, (await Save("issues", illegal, Dev)).StatusCode);
        issue["status"] = "In Progress"; issue["title"] = "Developer investigated";
        issue = await Read(await Save("issues", issue, Dev));
        issue["status"] = "Resolved";
        Assert.Equal(HttpStatusCode.BadRequest, (await Save("issues", issue, Dev)).StatusCode);
        issue["resolutionNotes"] = "Fix implemented"; issue = await Read(await Save("issues", issue, Dev));
        Assert.NotNull(issue["resolvedAtUtc"]);
        illegal = issue.DeepClone().AsObject(); illegal["title"] = "Tester cannot edit content";
        Assert.Equal(HttpStatusCode.Forbidden, (await Save("issues", illegal, Tester)).StatusCode);
        issue["status"] = "Open"; issue["resolutionNotes"] = "Verification found a remaining problem";
        issue = await Read(await Save("issues", issue, Tester)); Assert.Null(issue["resolvedAtUtc"]);
        issue["status"] = "In Progress"; issue = await Read(await Save("issues", issue, Dev));
        issue["status"] = "Resolved"; issue["resolutionNotes"] = "Retest ready"; issue = await Read(await Save("issues", issue, Dev));
        issue["status"] = "Closed"; issue["resolutionNotes"] = "Tester confirmed the fix"; issue = await Read(await Save("issues", issue, Tester));
        Assert.NotNull(issue["closedAtUtc"]); Assert.False(issue["permissions"]!["canManage"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.Conflict, (await Save("issues", issue)).StatusCode);
        Assert.Empty((await Manager.GetFromJsonAsync<JsonArray>($"/api/issues?projectId={s.Project}"))!);
        Assert.Single((await Manager.GetFromJsonAsync<JsonArray>($"/api/issues?projectId={s.Project}&status=Closed&severity=High&priority=High&assigneeId={f.Ids[AppRoles.Developer]}"))!);
        await using var scope = f.Api.Services.CreateAsyncScope();
        Assert.Equal("Closed", (await scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>().Issues.AsNoTracking().SingleAsync(i => i.Id == id)).Status);
    }
    [Fact]
    public async Task Owner_updates_risk_response_but_managers_assess_accept_and_close()
    {
        var s = await Setup(); var input = Input("risks", s.Project, s.Task); input["score"] = 999; input["createdByUserId"] = "spoofed";
        var risk = await Read(await Post(Manager, "/api/risks", input), HttpStatusCode.Created);
        Assert.Equal(12, risk["score"]!.GetValue<int>()); Assert.Equal("High", risk["riskLevel"]!.GetValue<string>());
        Assert.Equal(f.Ids[AppRoles.Manager], risk["createdByUserId"]!.GetValue<string>());
        var illegal = risk.DeepClone().AsObject(); illegal["probability"] = 5;
        Assert.Equal(HttpStatusCode.Forbidden, (await Save("risks", illegal, Dev)).StatusCode);
        illegal = risk.DeepClone().AsObject(); illegal["ownerId"] = f.Ids[AppRoles.Tester];
        Assert.Equal(HttpStatusCode.Forbidden, (await Save("risks", illegal, Dev)).StatusCode);
        risk["mitigationPlan"] = "Owner mitigation update"; risk["contingencyPlan"] = "Owner fallback"; risk["reviewDate"] = "2026-12-03"; risk["status"] = "Mitigating";
        risk = await Read(await Save("risks", risk, Dev));
        risk["status"] = "Accepted"; Assert.Equal(HttpStatusCode.Forbidden, (await Save("risks", risk, Dev)).StatusCode);
        risk = await Read(await Save("risks", risk));
        risk["status"] = "Closed"; Assert.Equal(HttpStatusCode.BadRequest, (await Save("risks", risk)).StatusCode);
        risk["closureNotes"] = "Response complete"; risk = await Read(await Save("risks", risk));
        Assert.NotNull(risk["closedAtUtc"]); Assert.Equal(HttpStatusCode.Conflict, (await Save("risks", risk)).StatusCode);
        Assert.Empty((await Manager.GetFromJsonAsync<JsonArray>($"/api/risks?projectId={s.Project}"))!);
        Assert.Single((await Manager.GetFromJsonAsync<JsonArray>($"/api/risks?projectId={s.Project}&status=Closed&ownerId={f.Ids[AppRoles.Developer]}&riskLevel=High"))!);
    }
    public static IEnumerable<object[]> Assessments()
    {
        string[][] expected = [["Low","Low","Low","Low","Moderate"], ["Low","Low","Moderate","Moderate","High"], ["Low","Moderate","Moderate","High","High"], ["Low","Moderate","High","High","Critical"], ["Moderate","High","High","Critical","Critical"]];
        for (var p = 1; p <= 5; p++) for (var i = 1; i <= 5; i++) yield return [p, i, expected[p - 1][i - 1]];
    }
    [Theory, MemberData(nameof(Assessments))]
    public async Task All_probability_impact_pairs_match_SQL_score_API_level_and_filter(int probability, int impact, string expectedLevel)
    {
        var s = await Setup(); var body = Input("risks", s.Project); body["probability"] = probability; body["impact"] = impact;
        var saved = await Read(await Post(Manager, "/api/risks", body), HttpStatusCode.Created);
        Assert.Equal(probability * impact, saved["score"]!.GetValue<int>()); Assert.Equal(expectedLevel, saved["riskLevel"]!.GetValue<string>());
        Assert.Single((await Manager.GetFromJsonAsync<JsonArray>($"/api/risks?projectId={s.Project}&riskLevel={expectedLevel}"))!);
        body = saved.DeepClone().AsObject(); body["probability"] = 5; body["impact"] = 5; body["score"] = -1;
        var updated = await Read(await Save("risks", body)); Assert.Equal(25, updated["score"]!.GetValue<int>()); Assert.Equal("Critical", updated["riskLevel"]!.GetValue<string>());
    }
    [Theory]
    [InlineData("issues", AppRoles.Manager)] [InlineData("issues", AppRoles.Developer)] [InlineData("issues", AppRoles.Tester)]
    [InlineData("risks", AppRoles.Manager)] [InlineData("risks", AppRoles.Developer)] [InlineData("risks", AppRoles.Tester)]
    public async Task Cross_project_reads_writes_filters_and_ID_guesses_are_denied(string kind, string role)
    {
        var s = await Setup(); var body = Input(kind, s.Other, s.OtherTask, f.Ids[AppRoles.Admin]);
        var hidden = await Read(await Post(Admin, $"/api/{kind}", body), HttpStatusCode.Created); var client = f.Clients[role];
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/{kind}/{Id(hidden)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/{kind}?projectId={s.Other}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Save(kind, hidden, client)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(client, $"/api/{kind}", body)).StatusCode);
        Assert.DoesNotContain((await client.GetFromJsonAsync<JsonArray>($"/api/{kind}?includeClosed=true"))!, r => r!["id"]!.GetValue<int>() == Id(hidden));
        Assert.Equal(HttpStatusCode.OK, (await Admin.GetAsync($"/api/{kind}/{Id(hidden)}")).StatusCode);
    }
    [Theory]
    [InlineData("issues", "title")] [InlineData("issues", "user")] [InlineData("issues", "task")] [InlineData("issues", "project")]
    [InlineData("issues", "status")] [InlineData("issues", "severity")] [InlineData("issues", "priority")]
    [InlineData("risks", "title")] [InlineData("risks", "user")] [InlineData("risks", "task")] [InlineData("risks", "project")]
    [InlineData("risks", "status")] [InlineData("risks", "probability")] [InlineData("risks", "impact")]
    public async Task Input_validation_rejects_invalid_fields_and_references(string kind, string invalid)
    {
        var s = await Setup(); var body = Input(kind, s.Project, s.Task);
        if (invalid == "title") body["title"] = " ";
        if (invalid == "user") body[kind == "risks" ? "ownerId" : "assigneeId"] = "missing-user";
        if (invalid == "task") body["workTaskId"] = s.OtherTask;
        if (invalid == "project") body["projectItemId"] = int.MaxValue;
        if (invalid == "status") body["status"] = kind == "issues" ? "Resolved" : "Accepted";
        if (invalid == "severity" || invalid == "priority") body[invalid] = "Unexpected";
        if (invalid == "probability") body["probability"] = 0;
        if (invalid == "impact") body["impact"] = 6;
        Assert.Equal(invalid == "project" ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest, (await Post(Manager, $"/api/{kind}", body)).StatusCode);
    }
    [Theory, InlineData("issues"), InlineData("risks")]
    public async Task Concurrency_CSRF_anonymous_immutability_and_missing_record_checks(string kind)
    {
        var s = await Setup(); var record = await Read(await Post(Manager, $"/api/{kind}", Input(kind, s.Project)), HttpStatusCode.Created);
        var stale = record.DeepClone().AsObject(); record["title"] = "Editor one";
        record = await Read(await Save(kind, record)); stale["title"] = "Stale overwrite";
        Assert.Equal(HttpStatusCode.Conflict, (await Save(kind, stale)).StatusCode);
        var moved = record.DeepClone().AsObject(); moved["projectItemId"] = s.Other;
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(kind, moved, Admin)).StatusCode);
        var noVersion = record.DeepClone().AsObject(); noVersion.Remove("rowVersion");
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(kind, noVersion)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Manager.PutAsJsonAsync($"/api/{kind}/{Id(record)}", record)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Manager.PostAsJsonAsync($"/api/{kind}", Input(kind, s.Project))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Manager.GetAsync($"/api/{kind}/2147483647")).StatusCode);
        using var anonymous = f.Api.Browser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/{kind}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/{kind}", Input(kind, s.Project))).StatusCode);
        var a = record.DeepClone().AsObject(); a["title"] = "Concurrent A"; var b = record.DeepClone().AsObject(); b["title"] = "Concurrent B";
        var updates = await Task.WhenAll(Save(kind, a), Save(kind, b, Admin));
        Assert.Single(updates, response => response.StatusCode == HttpStatusCode.OK); Assert.Single(updates, response => response.StatusCode == HttpStatusCode.Conflict);
    }
    [Fact]
    public async Task Open_assignments_block_removal_and_closed_history_remains()
    {
        var s = await Setup(); var issue = await Read(await Post(Manager, "/api/issues", Input("issues", s.Project)), HttpStatusCode.Created);
        var risk = await Read(await Post(Manager, "/api/risks", Input("risks", s.Project)), HttpStatusCode.Created);
        var member = $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Developer]}";
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Admin, member, method: HttpMethod.Delete)).StatusCode);
        issue["status"] = "Closed"; issue["resolutionNotes"] = "Duplicate report closed"; await Read(await Save("issues", issue));
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Admin, member, method: HttpMethod.Delete)).StatusCode);
        risk["status"] = "Closed"; risk["closureNotes"] = "Response complete"; await Read(await Save("risks", risk));
        Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, member, method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Dev.GetAsync($"/api/issues/{Id(issue)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Dev.GetAsync($"/api/risks/{Id(risk)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Admin.GetAsync($"/api/issues/{Id(issue)}")).StatusCode);
    }
    [Fact]
    public async Task Archived_project_is_read_only_and_project_deletion_cascades_linked_records()
    {
        var s = await Setup(); var issue = await Read(await Post(Manager, "/api/issues", Input("issues", s.Project, s.Task)), HttpStatusCode.Created);
        var risk = await Read(await Post(Manager, "/api/risks", Input("risks", s.Project, s.Task)), HttpStatusCode.Created);
        await Post(Admin, $"/api/projects/{s.Project}", new { name = "Archived", ownerName = "Owner", status = "Archived" }, HttpMethod.Put);
        Assert.Equal(HttpStatusCode.Conflict, (await Save("issues", issue)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Save("risks", risk)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, "/api/issues", Input("issues", s.Project))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, "/api/risks", Input("risks", s.Project))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, $"/api/projects/{s.Project}", method: HttpMethod.Delete)).StatusCode);
        await using var scope = f.Api.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>();
        Assert.False(await db.Issues.AnyAsync(i => i.ProjectItemId == s.Project)); Assert.False(await db.Risks.AnyAsync(r => r.ProjectItemId == s.Project));
        Assert.False(await db.Tasks.AnyAsync(t => t.ProjectItemId == s.Project));
    }
    [Fact]
    public async Task Task_links_validate_active_same_project_tasks_and_keep_historical_links()
    {
        var s = await Setup(); var issue = await Read(await Post(Manager, "/api/issues", Input("issues", s.Project, s.Task)), HttpStatusCode.Created);
        var task = await Manager.GetFromJsonAsync<JsonObject>($"/api/tasks/{s.Task}");
        Assert.Equal(HttpStatusCode.OK, (await Post(Manager, $"/api/tasks/{s.Task}/archive", new { rowVersion = task!["rowVersion"]!.GetValue<string>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Manager, "/api/issues", Input("issues", s.Project, s.Task))).StatusCode);
        issue["title"] = "Historic task retained"; await Read(await Save("issues", issue));
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Manager, "/api/risks", Input("risks", s.Project, s.Task))).StatusCode);
        var invalid = Input("issues", s.Project); invalid["workTaskId"] = int.MaxValue;
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Manager, "/api/issues", invalid)).StatusCode);
    }
    [Fact]
    public async Task Scale_metadata_is_documented_and_admin_nonmember_access_is_explicit()
    {
        var scale = await Admin.GetFromJsonAsync<JsonObject>("/api/risks/scale");
        Assert.Equal(1, scale!["min"]!.GetValue<int>()); Assert.Equal(5, scale["max"]!.GetValue<int>()); Assert.Equal("probability * impact", scale["formula"]!.GetValue<string>());
        Assert.Equal(4, scale["levels"]![0]!["max"]!.GetValue<int>()); Assert.Equal(5, scale["probabilityLabels"]!.AsArray().Count);
        var s = await Setup(); await Post(Admin, $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Admin]}", method: HttpMethod.Delete);
        await Read(await Post(Admin, "/api/issues", Input("issues", s.Project)), HttpStatusCode.Created);
        await Read(await Post(Admin, "/api/risks", Input("risks", s.Project)), HttpStatusCode.Created);
    }
}
