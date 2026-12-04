using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Api.Auth;
using TaskManagement.Api.Models;

namespace TaskManagement.Tests;

public class AuthenticationTests : IntegrationTest
{
    [Fact]
    public async Task Register_ConcurrentSameEmail_PersistsOnlyOneAccountAndReturnsConflict()
    {
        // Arrange
        var email = "concurrent@example.com";

        // Act
        var responses = await Task.WhenAll(
            Client.PostAsJsonAsync("/api/auth/register", new { userName = "first", email, password = App.Password }),
            Client.PostAsJsonAsync("/api/auth/register", new { userName = "second", email, password = App.Password }));

        // Assert
        try
        {
            Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, responses.Select(response => response.StatusCode).OrderBy(status => status));
            await using var db = App.Database.CreateContext();
            Assert.Single(await db.Users.Where(user => user.NormalizedEmail == email.ToUpperInvariant()).ToListAsync());
            Assert.Equal(2, await db.Users.CountAsync());
            Assert.Equal(2, await db.UserRoles.CountAsync());
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    [Fact]
    public async Task Register_ValidRequest_CreatesHashedPasswordAndOnlyUserRole()
    {
        // Arrange
        var request = new { userName = "newuser", email = "newuser@example.com", password = App.Password };

        // Act
        using var response = await Client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var scope = App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByNameAsync(request.userName);
        Assert.NotNull(user);
        Assert.True(await users.CheckPasswordAsync(user, App.Password));
        Assert.False(user.PasswordHash == App.Password, "Password must be hashed.");
        Assert.Equal([AppRoles.User], await users.GetRolesAsync(user));
    }

    [Theory]
    [InlineData(null, "valid@example.com")]
    [InlineData("", "valid@example.com")]
    [InlineData(" ", "valid@example.com")]
    [InlineData("user", null)]
    [InlineData("user", "")]
    [InlineData("user", "invalid-email")]
    public async Task Register_MissingOrInvalidFields_ReturnsBadRequest(string? userName, string? email)
    {
        // Act
        using var response = await Client.PostAsJsonAsync("/api/auth/register", new { userName, email, password = App.Password });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = App.Database.CreateContext();
        Assert.Equal(1, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Register_NullBody_ReturnsBadRequest()
    {
        using var response = await Client.PostAsJsonAsync<object?>("/api/auth/register", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WeakPassword_ReturnsIdentityValidationErrors()
    {
        // Arrange: a lowercase hexadecimal value has no uppercase character or symbol.
        var request = new { userName = "weakpassword", email = "weak@example.com", password = Guid.NewGuid().ToString("N") };

        // Act
        using var response = await Client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(body.GetProperty("errors").EnumerateArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Register_DuplicateEmailIncludingDeletedAccount_ReturnsConflict(bool deleted)
    {
        // Arrange
        var existing = await RegisterUserAsync();
        if (deleted)
        {
            await using var db = App.Database.CreateContext();
            var user = await db.Users.SingleAsync(user => user.Id == existing.Id);
            user.IsDeleted = true;
            await db.SaveChangesAsync();
        }

        // Act
        using var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "differentuser", email = (existing.Name + "@example.com").ToUpperInvariant(), password = App.Password
        });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Username or email is already registered.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Register_DuplicateUsername_ReturnsConflict()
    {
        var existing = await RegisterUserAsync();

        using var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = existing.Name.ToUpperInvariant(), email = "other@example.com", password = App.Password
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_PublicAdminRoleField_IsRejected()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "privileged", email = "privileged@example.com", password = App.Password, role = AppRoles.Admin
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = App.Database.CreateContext();
        Assert.False(await db.Users.AnyAsync(user => user.UserName == "privileged"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_ValidUserOrAdmin_ReturnsUsableBearerToken(bool admin)
    {
        var name = admin ? App.AdminName : (await RegisterUserAsync()).Name;

        var token = await LoginAsync(name, App.Password);
        using var response = await SendAsync(HttpMethod.Get, "/api/auth/profile", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(name, profile.GetProperty("userName").GetString());
        Assert.Contains(admin ? AppRoles.Admin : AppRoles.User,
            profile.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_UnknownUserOrWrongPassword_ReturnsUnauthorized(bool knownUser)
    {
        var name = knownUser ? (await RegisterUserAsync()).Name : "nonexistent";

        using var response = await Client.PostAsJsonAsync("/api/auth/login", new { userName = name, password = TestApplication.NewPassword() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeletedUser_CannotLogInOrReuseExistingToken()
    {
        var existing = await RegisterUserAsync();
        await using (var db = App.Database.CreateContext())
        {
            var user = await db.Users.SingleAsync(user => user.Id == existing.Id);
            user.IsDeleted = true;
            await db.SaveChangesAsync();
        }

        using var login = await Client.PostAsJsonAsync("/api/auth/login", new { userName = existing.Name, password = App.Password });
        using var profile = await SendAsync(HttpMethod.Get, "/api/auth/profile", existing.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/profile")]
    [InlineData("/api/tasks")]
    [InlineData("/api/tasks/1")]
    [InlineData("/api/users")]
    public async Task ProtectedGet_WithoutToken_ReturnsUnauthorized(string path)
    {
        using var response = await Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_ExposesOnlyBasicUserInformation()
    {
        var user = await RegisterUserAsync();

        using var response = await SendAsync(HttpMethod.Get, "/api/auth/profile", user.Token);
        var profile = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { "email", "id", "roles", "userName" }, profile.EnumerateObject().Select(property => property.Name).OrderBy(name => name));
    }

    [Fact]
    public async Task Health_WithoutToken_RemainsAvailable()
    {
        using var response = await Client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
