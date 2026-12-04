using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskManagement.Api.Data;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace TaskManagement.Tests;

public sealed class TestApplication : WebApplicationFactory<Program>
{
    public TestDatabase Database { get; } = new();
    public string Password { get; } = NewPassword();
    public string AdminName { get; } = "testadmin";
    public HttpClient Client { get; private set; } = null!;
    private readonly Dictionary<string, string?> previousEnvironment = new();

    public static string NewPassword() => "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "TestLogs", Database.DatabaseName);
        Directory.CreateDirectory(contentRoot);
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings__DefaultConnection"] = Database.ConnectionString,
            ["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Jwt__Issuer"] = "TaskManagement.Tests",
            ["Jwt__Audience"] = "TaskManagement.Tests",
            ["Jwt__ExpirationMinutes"] = "60",
            ["Admin__UserName"] = AdminName,
            ["Admin__Email"] = "testadmin@example.com",
            ["Admin__Password"] = Password,
            // Prevent WebApplicationFactory from requiring a solution file to locate the content root.
            ["ASPNETCORE_TEST_CONTENTROOT_TASKMANAGEMENT_API"] = contentRoot
        };
        foreach (var (name, value) in settings)
        {
            previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        Client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<AppDbContext>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlServer(Database.ConnectionString));
        });
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            foreach (var (name, value) in previousEnvironment) Environment.SetEnvironmentVariable(name, value);
            await Database.DeleteAsync();
        }
    }
}
