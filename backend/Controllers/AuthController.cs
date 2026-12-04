using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Auth;
using TaskManagement.Api.Data;
using TaskManagement.Api.Models;

namespace TaskManagement.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    AppDbContext db,
    JwtTokenService tokens,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var username = request.UserName.Trim();
        var email = request.Email.Trim();
        var normalizedName = users.NormalizeName(username);
        var normalizedEmail = users.NormalizeEmail(email);
        if (await db.Users.IgnoreQueryFilters().AnyAsync(user =>
            user.NormalizedUserName == normalizedName || user.NormalizedEmail == normalizedEmail))
        {
            return Conflict(new { message = "Username or email is already registered." });
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var user = new ApplicationUser { UserName = username, Email = email };
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code is "DuplicateUserName" or "DuplicateEmail"))
                {
                    return Conflict(new { message = "Username or email is already registered." });
                }

                return BadRequest(new { errors = result.Errors.Select(error => error.Description) });
            }

            var roleResult = await users.AddToRoleAsync(user, AppRoles.User);
            if (!roleResult.Succeeded)
            {
                logger.LogError("Registration could not assign the User role for user {UserId}", user.Id);
                return Problem("Registration could not be completed.", statusCode: StatusCodes.Status500InternalServerError);
            }

            await transaction.CommitAsync();
            logger.LogInformation("User registration succeeded for user {UserId}", user.Id);
            return StatusCode(StatusCodes.Status201Created, new { message = "Registration successful." });
        }
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception))
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = "Username or email is already registered." });
        }
    }

    private static bool IsDuplicateEmail(DbUpdateException exception)
    {
        // SQL Server uses 2601 and 2627 for duplicate keys; match the email index specifically.
        return exception.InnerException is SqlException sqlException
            && sqlException.Errors.Cast<SqlError>().Any(error => error.Number is 2601 or 2627
                && error.Message.Contains("'EmailIndex'", StringComparison.Ordinal));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await users.FindByNameAsync(request.UserName.Trim());
        if (user is null || user.IsDeleted)
        {
            logger.LogWarning("User login failed");
            return Unauthorized(new { message = "Invalid username or password." });
        }

        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            logger.LogWarning("User login failed");
            return Unauthorized(new { message = "Invalid username or password." });
        }

        var roles = await users.GetRolesAsync(user);
        logger.LogInformation("User login succeeded for user {UserId}", user.Id);
        return Ok(tokens.CreateToken(user, roles));
    }

    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var userId = User.FindFirstValue("sub");
        var user = userId is null ? null : await users.FindByIdAsync(userId);
        if (user is null || user.IsDeleted)
        {
            return Unauthorized(new { message = "Account is unavailable." });
        }

        return Ok(new { user.Id, user.UserName, user.Email, roles = await users.GetRolesAsync(user) });
    }
}
