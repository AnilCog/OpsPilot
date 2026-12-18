using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpsPilot.Api.Auth;
using OpsPilot.Api.Data;
using OpsPilot.Api.Models;
using static OpsPilot.Api.Tests.ApiFactory;
namespace OpsPilot.Api.Tests;

public sealed class TaskFixture : IAsyncLifetime
{
    public ApiFactory Api { get; } = new();
    public Dictionary<string, HttpClient> Clients { get; } = [];
    public Dictionary<string, string> Ids { get; } = [];
    public async Task InitializeAsync()
    {
        await Api.InitializeAsync();
        foreach (var role in AppRoles.All)
        {
            var client = Api.Browser(); Assert.Equal(HttpStatusCode.OK, (await Api.Login(client, role)).StatusCode); Clients[role] = client;
        }
        var users = await Clients[AppRoles.Admin].GetFromJsonAsync<JsonElement>("/api/users");
        foreach (var role in AppRoles.All) Ids[role] = users.EnumerateArray().Single(u => u.GetProperty("email").GetString() == Email(role)).GetProperty("id").GetString()!;
    }
    public async Task DisposeAsync() { foreach (var client in Clients.Values) client.Dispose(); await ((IAsyncLifetime)Api).DisposeAsync(); }
}

public sealed class TaskMembershipTests(TaskFixture f) : IClassFixture<TaskFixture>
{
    HttpClient Admin => f.Clients[AppRoles.Admin];
    HttpClient Manager => f.Clients[AppRoles.Manager];
    HttpClient Dev => f.Clients[AppRoles.Developer];
    HttpClient Tester => f.Clients[AppRoles.Tester];
    static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode code = HttpStatusCode.OK)
    {
        Assert.True(response.StatusCode == code, $"Expected {(int)code}, received {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
    static TaskUpdateRequest Draft(JsonElement task) => task.Deserialize<TaskUpdateRequest>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    async Task<(int Project, int Other)> Setup()
    {
        async Task<int> Project(string name) => (await Json(await Post(Admin, "/api/projects", new { name, ownerName = "Display name" }), HttpStatusCode.Created)).GetProperty("id").GetInt32();
        var a = await Project("Member project"); var b = await Project("Private project");
        foreach (var role in new[] { AppRoles.Manager, AppRoles.Developer, AppRoles.Tester })
            Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, $"/api/projects/{a}/members/{f.Ids[role]}", new { canManage = role == AppRoles.Manager }, HttpMethod.Put)).StatusCode);
        return (a, b);
    }
    async Task<JsonElement> Create(int project, string status = "To Do", bool assigned = true, HttpClient? client = null)
    {
        return await Json(await Post(client ?? Manager, "/api/tasks", new { projectItemId = project, title = "Build workflow", description = "Implementation",
            status, priority = "High", dueDate = "2026-12-01", assigneeId = assigned ? f.Ids[AppRoles.Developer] : null }), HttpStatusCode.Created);
    }
    [Fact]
    public async Task Full_lifecycle_filters_archive_and_concurrency_persist_in_SQL()
    {
        var s = await Setup(); var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32();
        Assert.Equal(f.Ids[AppRoles.Manager], task.GetProperty("createdByUserId").GetString());
        Assert.EndsWith("Z", task.GetProperty("createdAtUtc").GetString());
        Assert.Equal(8, task.GetProperty("rowVersion").GetBytesFromBase64().Length);
        var path = $"/api/tasks?projectId={s.Project}&assigneeId={f.Ids[AppRoles.Developer]}&status=To%20Do&priority=High";
        Assert.Single((await Json(await Manager.GetAsync(path))).EnumerateArray());
        Assert.Empty((await Json(await Manager.GetAsync($"/api/tasks?projectId={s.Project}&assigneeId=unassigned"))).EnumerateArray());
        var draft = Draft(task); draft.Title = "Changed task"; draft.DueDate = new DateOnly(2026, 12, 2); draft.AssigneeId = null;
        var saved = await Json(await Post(Manager, $"/api/tasks/{id}", draft, HttpMethod.Put));
        Assert.Equal("Changed task", saved.GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, $"/api/tasks/{id}/archive", new { rowVersion = draft.RowVersion })).StatusCode);
        var archived = await Json(await Post(Manager, $"/api/tasks/{id}/archive", new { rowVersion = saved.GetProperty("rowVersion").GetString() }));
        Assert.True(archived.GetProperty("isArchived").GetBoolean());
        Assert.Empty((await Json(await Manager.GetAsync($"/api/tasks?projectId={s.Project}"))).EnumerateArray());
        Assert.Single((await Json(await Manager.GetAsync($"/api/tasks?projectId={s.Project}&includeArchived=true"))).EnumerateArray());
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, $"/api/tasks/{id}", Draft(archived), HttpMethod.Put)).StatusCode);
        await using var scope = f.Api.Services.CreateAsyncScope();
        var persisted = await scope.ServiceProvider.GetRequiredService<OpsPilotDbContext>().Tasks.AsNoTracking().SingleAsync(t => t.Id == id);
        Assert.True(persisted.IsArchived); Assert.NotNull(persisted.ArchivedAtUtc); Assert.Null(persisted.AssigneeId);
    }
    [Theory]
    [InlineData(AppRoles.Manager)] [InlineData(AppRoles.Developer)] [InlineData(AppRoles.Tester)]
    public async Task Guessed_project_task_and_membership_IDs_do_not_grant_access(string role)
    {
        var s = await Setup(); var hidden = await Create(s.Other, assigned: false, client: Admin);
        var id = hidden.GetProperty("id").GetInt32(); var client = f.Clients[role];
        foreach (var path in new[] { $"/api/projects/{s.Other}", $"/api/projects/{s.Other}/members", $"/api/tasks/{id}", $"/api/tasks?projectId={s.Other}" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(client, $"/api/tasks/{id}", Draft(hidden), HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(client, $"/api/tasks/{id}/archive", new { rowVersion = hidden.GetProperty("rowVersion").GetString() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(client, "/api/tasks", new { projectItemId = s.Other, title = "Denied" })).StatusCode);
        Assert.DoesNotContain((await Json(await client.GetAsync("/api/projects"))).EnumerateArray(), p => p.GetProperty("id").GetInt32() == s.Other);
        Assert.DoesNotContain((await Json(await client.GetAsync("/api/tasks?includeArchived=true"))).EnumerateArray(), t => t.GetProperty("id").GetInt32() == id);
        Assert.Equal(HttpStatusCode.OK, (await Admin.GetAsync($"/api/tasks/{id}")).StatusCode);
    }
    [Fact]
    public async Task Assigned_developer_edits_content_and_only_development_transitions()
    {
        var s = await Setup(); var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32();
        var draft = Draft(task); draft.Title = "Developer edit"; draft.Status = "In Progress";
        var saved = await Json(await Post(Dev, $"/api/tasks/{id}", draft, HttpMethod.Put));
        draft = Draft(saved); draft.Status = "Done";
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        draft = Draft(saved); draft.Priority = "Critical";
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        draft = Draft(saved); draft.TestingNotes = "Not allowed";
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        draft = Draft(saved); draft.Status = "Ready for Test";
        await Json(await Post(Dev, $"/api/tasks/{id}", draft, HttpMethod.Put));
        var unassigned = await Create(s.Project, assigned: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, $"/api/tasks/{unassigned.GetProperty("id").GetInt32()}", Draft(unassigned), HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, "/api/tasks", new { projectItemId = s.Project, title = "Denied" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Dev, $"/api/tasks/{id}/archive", new { rowVersion = saved.GetProperty("rowVersion").GetString() })).StatusCode);
    }
    [Fact]
    public async Task Tester_can_record_testing_and_finish_or_return_work_but_not_change_content()
    {
        var s = await Setup(); var task = await Create(s.Project, "Ready for Test"); var id = task.GetProperty("id").GetInt32();
        var draft = Draft(task); draft.Title = "Forbidden content";
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Tester, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        draft = Draft(task); draft.Status = "Testing"; draft.TestingNotes = "Verification started";
        var saved = await Json(await Post(Tester, $"/api/tasks/{id}", draft, HttpMethod.Put));
        draft = Draft(saved); draft.Status = "Done";
        saved = await Json(await Post(Tester, $"/api/tasks/{id}", draft, HttpMethod.Put));
        Assert.Equal("Done", saved.GetProperty("status").GetString());
        draft = Draft(saved); draft.Status = "To Do";
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Tester, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
    }
    [Fact]
    public async Task Membership_admin_and_manager_delegation_rules_are_enforced()
    {
        var s = await Setup();
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Manager, $"/api/projects/{s.Other}/members/{f.Ids[AppRoles.Manager]}", new { canManage = true }, HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Admin, $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Developer]}", new { canManage = true }, HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Manager.GetAsync("/api/users")).StatusCode);
        await Post(Admin, $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Manager]}", new { canManage = false }, HttpMethod.Put);
        Assert.Equal(HttpStatusCode.OK, (await Manager.GetAsync($"/api/projects/{s.Project}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Manager, "/api/tasks", new { projectItemId = s.Project, title = "Denied" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(Manager, $"/api/projects/{s.Project}", new { name = "Denied", ownerName = "Owner" }, HttpMethod.Put)).StatusCode);
    }
    [Fact]
    public async Task Membership_cannot_be_removed_with_active_assignments_then_revocation_hides_records()
    {
        var s = await Setup(); var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32();
        var memberPath = $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Developer]}";
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Admin, memberPath, method: HttpMethod.Delete)).StatusCode);
        await Post(Manager, $"/api/tasks/{id}/archive", new { rowVersion = task.GetProperty("rowVersion").GetString() });
        Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, memberPath, method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Dev.GetAsync($"/api/tasks/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Dev.GetAsync($"/api/projects/{s.Project}")).StatusCode);
    }
    [Theory]
    [InlineData("title")] [InlineData("status")] [InlineData("priority")] [InlineData("assignee")] [InlineData("project")]
    public async Task Invalid_task_inputs_and_references_are_rejected(string field)
    {
        var s = await Setup(); var body = new TaskWriteRequest { ProjectItemId = s.Project, Title = "Valid" };
        if (field == "title") body.Title = " ";
        if (field == "status") body.Status = "Unexpected";
        if (field == "priority") body.Priority = "Unexpected";
        if (field == "assignee") body.AssigneeId = "missing-user";
        if (field == "project") body.ProjectItemId = int.MaxValue;
        Assert.Equal(field == "project" ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest, (await Post(Manager, "/api/tasks", body)).StatusCode);
    }
    [Fact]
    public async Task Assignment_requires_same_project_membership_and_cannot_move_task()
    {
        var s = await Setup();
        var email = Guid.NewGuid() + "@example.test";
        Assert.Equal(HttpStatusCode.Created, (await Post(Admin, "/api/users", new { email, password = f.Api.Password, role = AppRoles.Developer })).StatusCode);
        var directory = await Admin.GetFromJsonAsync<JsonElement>("/api/users");
        var otherUser = directory.EnumerateArray().Single(u => u.GetProperty("email").GetString() == email).GetProperty("id").GetString()!;
        await Post(Admin, $"/api/projects/{s.Other}/members/{otherUser}", new { canManage = false }, HttpMethod.Put);
        var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32(); var draft = Draft(task); draft.AssigneeId = otherUser;
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Manager, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        draft = Draft(task); draft.ProjectItemId = s.Other;
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Admin, $"/api/tasks/{id}", draft, HttpMethod.Put)).StatusCode);
        await Post(Admin, $"/api/projects/{s.Project}/members/{otherUser}", new { canManage = false }, HttpMethod.Put);
        draft = Draft(task); draft.AssigneeId = otherUser;
        var assigned = await Json(await Post(Manager, $"/api/tasks/{id}", draft, HttpMethod.Put));
        Assert.Equal(email, assigned.GetProperty("assigneeEmail").GetString());
    }
    [Fact]
    public async Task Anonymous_CSRF_missing_records_and_archived_project_checks()
    {
        var s = await Setup(); var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32();
        using var anon = f.Api.Browser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/tasks", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"/api/tasks/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin.PostAsJsonAsync("/api/tasks", new { projectItemId = s.Project, title = "Valid" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin.PutAsJsonAsync($"/api/tasks/{id}", Draft(task))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin.PostAsJsonAsync($"/api/tasks/{id}/archive", new { rowVersion = task.GetProperty("rowVersion").GetString() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Admin.GetAsync("/api/tasks/2147483647")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Admin, $"/api/tasks/{id}", new { projectItemId = s.Project, title = "Missing version" }, HttpMethod.Put)).StatusCode);
        await Post(Admin, $"/api/projects/{s.Project}", new { name = "Archived project", ownerName = "Owner", status = "Archived" }, HttpMethod.Put);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, "/api/tasks", new { projectItemId = s.Project, title = "Denied" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Manager, $"/api/tasks/{id}", Draft(task), HttpMethod.Put)).StatusCode);
    }
    [Fact]
    public async Task Simultaneous_updates_cannot_overwrite_each_other()
    {
        var s = await Setup(); var task = await Create(s.Project); var id = task.GetProperty("id").GetInt32();
        var first = Draft(task); first.Title = "First editor";
        var second = Draft(task); second.Title = "Second editor";
        var responses = await Task.WhenAll(Post(Admin, $"/api/tasks/{id}", first, HttpMethod.Put), Post(Manager, $"/api/tasks/{id}", second, HttpMethod.Put));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }
    [Fact]
    public async Task Locked_member_is_not_assignable_and_invalid_members_are_rejected()
    {
        var s = await Setup(); var email = Guid.NewGuid() + "@example.test";
        Assert.Equal(HttpStatusCode.Created, (await Post(Admin, "/api/users", new { email, password = f.Api.Password, role = AppRoles.Developer })).StatusCode);
        await using var scope = f.Api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>(); var user = (await users.FindByEmailAsync(email))!;
        await Post(Admin, $"/api/projects/{s.Project}/members/{user.Id}", new { canManage = false }, HttpMethod.Put);
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Manager, "/api/tasks", new { projectItemId = s.Project, title = "Denied assignment", assigneeId = user.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Admin, $"/api/projects/{s.Project}/members/missing-user", new { canManage = false }, HttpMethod.Put)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(Admin, $"/api/projects/2147483647/members/{user.Id}", new { canManage = false }, HttpMethod.Put)).StatusCode);
    }
    [Fact]
    public async Task Admin_has_explicit_nonmember_access_and_creator_fields_cannot_be_spoofed()
    {
        var s = await Setup();
        Assert.Equal(HttpStatusCode.NoContent, (await Post(Admin, $"/api/projects/{s.Project}/members/{f.Ids[AppRoles.Admin]}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Admin.GetAsync($"/api/projects/{s.Project}")).StatusCode);
        var created = await Json(await Post(Admin, "/api/tasks", new { projectItemId = s.Project, title = "Administrative task",
            createdByUserId = f.Ids[AppRoles.Tester], createdAtUtc = "2000-01-01T00:00:00Z", isArchived = true }), HttpStatusCode.Created);
        Assert.Equal(f.Ids[AppRoles.Admin], created.GetProperty("createdByUserId").GetString());
        Assert.False(created.GetProperty("isArchived").GetBoolean());
        Assert.DoesNotContain("2000-01-01", created.GetProperty("createdAtUtc").GetString()!);
        var id = created.GetProperty("id").GetInt32(); var draft = Draft(created); draft.Title = "Admin updated without membership";
        await Json(await Post(Admin, $"/api/tasks/{id}", draft, HttpMethod.Put));
    }
}
