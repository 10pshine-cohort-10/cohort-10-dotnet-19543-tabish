using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TaskManagement.Api.Models;

namespace TaskManagement.Tests;

public abstract class IntegrationTest : IAsyncLifetime
{
    protected TestApplication App { get; } = new();
    protected HttpClient Client => App.Client;

    public Task InitializeAsync() => App.InitializeAsync();
    public Task DisposeAsync() => App.DisposeAsync().AsTask();

    protected async Task<ApplicationUser> CreateUserAsync(bool deleted = false)
    {
        var name = "user" + Guid.NewGuid().ToString("N");
        var user = new ApplicationUser
        {
            UserName = name, NormalizedUserName = name.ToUpperInvariant(),
            Email = name + "@example.com", NormalizedEmail = name.ToUpperInvariant() + "@EXAMPLE.COM",
            IsDeleted = deleted
        };
        await using var db = App.Database.CreateContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    protected async Task<(string Id, string Name, string Token)> RegisterUserAsync()
    {
        var name = "user" + Guid.NewGuid().ToString("N");
        using var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = name, email = name + "@example.com", password = App.Password
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var token = await LoginAsync(name, App.Password);
        using var profile = await SendAsync(HttpMethod.Get, "/api/auth/profile", token);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        var data = await profile.Content.ReadFromJsonAsync<JsonElement>();
        var id = data.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        return (id!, name, token);
    }

    protected async Task<string> LoginAsync(string name, string password)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new { userName = name, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = data.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token!;
    }

    protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token = null, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Client.SendAsync(request);
    }
}
