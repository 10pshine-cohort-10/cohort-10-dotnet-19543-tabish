using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Models;

namespace TaskManagement.Tests;

public class TaskApiTests : IntegrationTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_MissingOrDeletedAssignee_ReturnsBadRequest(bool deleted)
    {
        var adminToken = await LoginAsync(App.AdminName, App.Password);
        var assignedId = deleted ? (await CreateUserAsync(deleted: true)).Id : Guid.NewGuid().ToString();

        using var response = await SendAsync(HttpMethod.Post, "/api/tasks", adminToken,
            new TaskRequest { Title = "Invalid assignment", AssignedUserId = assignedId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = App.Database.CreateContext();
        Assert.Empty(await db.Tasks.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task User_CannotAssignTaskToAnotherUser_OnCreateOrUpdate(bool update)
    {
        var user = await RegisterUserAsync();
        var other = await CreateUserAsync();
        var path = "/api/tasks";
        if (update)
        {
            await using var db = App.Database.CreateContext();
            var task = new TaskItem { Title = "Own", AssignedUserId = user.Id, CreatedByUserId = user.Id };
            db.Tasks.Add(task);
            await db.SaveChangesAsync();
            path += $"/{task.Id}";
        }

        using var response = await SendAsync(update ? HttpMethod.Put : HttpMethod.Post, path, user.Token,
            new TaskRequest { Title = "Reassign", AssignedUserId = other.Id });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var verification = App.Database.CreateContext();
        Assert.False(await verification.Tasks.AnyAsync(task => task.AssignedUserId == other.Id));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task User_CannotAccessOrModifyAnotherUsersTask(string method)
    {
        var user = await RegisterUserAsync();
        var other = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var task = new TaskItem { Title = "Private", AssignedUserId = other.Id, CreatedByUserId = user.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        using var response = await SendAsync(new HttpMethod(method), $"/api/tasks/{task.Id}", user.Token,
            method == "PUT" ? new TaskRequest { Title = "Changed", AssignedUserId = user.Id } : null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        db.ChangeTracker.Clear();
        var stored = await db.Tasks.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("Private", stored.Title);
        Assert.False(stored.IsDeleted);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task TaskMutation_WithoutAuthentication_ReturnsUnauthorized(string method)
    {
        var path = method == "POST" ? "/api/tasks" : "/api/tasks/1";

        using var response = await SendAsync(new HttpMethod(method), path, body:
            new TaskRequest { Title = "Unauthenticated", AssignedUserId = Guid.NewGuid().ToString() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_UserSelfAssignment_UsesAuthenticatedCreator()
    {
        var user = await RegisterUserAsync();

        using var response = await SendAsync(HttpMethod.Post, "/api/tasks", user.Token,
            new TaskRequest { Title = "Self assigned", AssignedUserId = user.Id });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await response.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.NotNull(task);
        Assert.Equal(user.Id, task.AssignedUserId);
        Assert.Equal(user.Id, task.CreatedByUserId);
    }

    [Fact]
    public async Task Create_AttemptToOverrideCreator_IsRejected()
    {
        var user = await RegisterUserAsync();

        using var response = await SendAsync(HttpMethod.Post, "/api/tasks", user.Token,
            new { title = "Overpost", assignedUserId = user.Id, createdByUserId = Guid.NewGuid().ToString() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("title", " ")]
    [InlineData("status", 99)]
    [InlineData("priority", -1)]
    [InlineData("dueDate", "not-a-date")]
    [InlineData("assignedUserId", "")]
    public async Task Create_InvalidFields_ReturnsBadRequest(string field, object value)
    {
        var user = await RegisterUserAsync();
        var request = new Dictionary<string, object> { ["title"] = "Valid", ["assignedUserId"] = user.Id, [field] = value };

        using var response = await SendAsync(HttpMethod.Post, "/api/tasks", user.Token, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("title", 201)]
    [InlineData("description", 2001)]
    [InlineData("category", 101)]
    public async Task Create_ExcessiveStringLength_ReturnsBadRequest(string field, int length)
    {
        var user = await RegisterUserAsync();
        var request = new Dictionary<string, object> { ["title"] = "Valid", ["assignedUserId"] = user.Id, [field] = new string('x', length) };

        using var response = await SendAsync(HttpMethod.Post, "/api/tasks", user.Token, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admin_CanAssignUpdateAndSoftDeleteAnyTask()
    {
        var user = await RegisterUserAsync();
        var other = await CreateUserAsync();
        var adminToken = await LoginAsync(App.AdminName, App.Password);
        using var created = await SendAsync(HttpMethod.Post, "/api/tasks", adminToken,
            new TaskRequest { Title = "Admin assigned", AssignedUserId = user.Id });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var task = await created.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.NotNull(task);

        using var updated = await SendAsync(HttpMethod.Put, $"/api/tasks/{task.Id}", adminToken,
            new TaskRequest { Title = "Updated", AssignedUserId = other.Id });
        using var deleted = await SendAsync(HttpMethod.Delete, $"/api/tasks/{task.Id}", adminToken);
        using var missing = await SendAsync(HttpMethod.Get, $"/api/tasks/{task.Id}", adminToken);

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await using var db = App.Database.CreateContext();
        Assert.True((await db.Tasks.IgnoreQueryFilters().SingleAsync(item => item.Id == task.Id)).IsDeleted);
    }

    [Fact]
    public async Task UsersEndpoint_RejectsRegularUserAndReturnsOnlyActiveBasicUsersForAdmin()
    {
        var user = await RegisterUserAsync();
        var deleted = await CreateUserAsync(deleted: true);
        var adminToken = await LoginAsync(App.AdminName, App.Password);

        using var forbidden = await SendAsync(HttpMethod.Get, "/api/users", user.Token);
        using var allowed = await SendAsync(HttpMethod.Get, "/api/users", adminToken);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var users = await allowed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.DoesNotContain(users.EnumerateArray(), item => item.GetProperty("id").GetString() == deleted.Id);
        Assert.All(users.EnumerateArray(), item =>
            Assert.Equal(new[] { "id", "userName" }, item.EnumerateObject().Select(property => property.Name).OrderBy(name => name)));
    }
}
