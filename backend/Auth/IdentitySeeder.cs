using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Data;
using TaskManagement.Api.Models;

namespace TaskManagement.Api.Auth;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var username = Environment.GetEnvironmentVariable("Admin__UserName")?.Trim();
        var email = Environment.GetEnvironmentVariable("Admin__Email")?.Trim();
        var password = Environment.GetEnvironmentVariable("Admin__Password");
        if (string.IsNullOrWhiteSpace(username) || username.Length > 256
            || string.IsNullOrWhiteSpace(email) || email.Length > 256
            || !new EmailAddressAttribute().IsValid(email) || string.IsNullOrWhiteSpace(password)
            || password.Length > 128)
        {
            throw new InvalidOperationException("Set valid Admin__UserName, Admin__Email, and Admin__Password environment variables.");
        }

        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        await using var transaction = await db.Database.BeginTransactionAsync();

        foreach (var role in new[] { AppRoles.Admin, AppRoles.User })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole(role)), "Create role");
            }
        }

        var normalizedName = users.NormalizeName(username);
        var admin = await db.Users.IgnoreQueryFilters()
            .SingleOrDefaultAsync(user => user.NormalizedUserName == normalizedName);
        if (admin is null)
        {
            var normalizedEmail = users.NormalizeEmail(email);
            if (await db.Users.IgnoreQueryFilters().AnyAsync(user => user.NormalizedEmail == normalizedEmail))
            {
                throw new InvalidOperationException("Admin email is already used by another account.");
            }

            admin = new ApplicationUser { UserName = username, Email = email };
            EnsureSucceeded(await users.CreateAsync(admin, password), "Create admin");
            EnsureSucceeded(await users.AddToRoleAsync(admin, AppRoles.Admin), "Assign admin role");
        }
        else if (admin.IsDeleted || !string.Equals(admin.Email, email, StringComparison.OrdinalIgnoreCase)
            || !await users.IsInRoleAsync(admin, AppRoles.Admin))
        {
            throw new InvalidOperationException("Configured admin conflicts with an existing account. Existing accounts are not promoted or restored automatically.");
        }

        await transaction.CommitAsync();
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"{operation} failed: {codes}.");
        }
    }
}
