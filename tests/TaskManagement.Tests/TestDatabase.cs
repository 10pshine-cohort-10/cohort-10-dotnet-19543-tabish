using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Data;

namespace TaskManagement.Tests;

public sealed class TestDatabase
{
    public const string BaseDatabaseName = "TaskManagementTests";
    public string ConnectionString { get; }
    public string DatabaseName { get; }
    private bool created;

    public TestDatabase()
    {
        ConnectionString = CreateConnectionString(
            Environment.GetEnvironmentVariable("TASKMANAGEMENT_TEST_CONNECTION"), Guid.NewGuid());
        DatabaseName = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
    }

    public static string CreateConnectionString(string? configuration, Guid runId)
    {
        if (string.IsNullOrWhiteSpace(configuration))
        {
            throw new InvalidOperationException("Set TASKMANAGEMENT_TEST_CONNECTION with Database=TaskManagementTests. Tests never use the application connection string.");
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(configuration);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("TASKMANAGEMENT_TEST_CONNECTION must be a valid SQL Server connection string.");
        }

        if (!string.Equals(builder.InitialCatalog, BaseDatabaseName, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(builder.DataSource) || !string.IsNullOrEmpty(builder.AttachDBFilename)
            || builder.UserInstance || runId == Guid.Empty)
        {
            throw new InvalidOperationException("Tests require Database=TaskManagementTests, a server, and no attached database file or user instance.");
        }

        builder.InitialCatalog = $"{BaseDatabaseName}_{runId:N}";
        return builder.ConnectionString;
    }

    public AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        if (await db.Database.CanConnectAsync())
        {
            throw new InvalidOperationException("Refusing to reuse an existing database for tests.");
        }

        await db.Database.MigrateAsync();
        created = true;
    }

    public async Task DeleteAsync()
    {
        var actualName = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
        var suffix = actualName[(BaseDatabaseName.Length + 1)..];
        if (actualName != DatabaseName || !actualName.StartsWith(BaseDatabaseName + "_", StringComparison.Ordinal)
            || !Guid.TryParseExact(suffix, "N", out _))
        {
            throw new InvalidOperationException("Refusing to clean up a database outside this test instance.");
        }
        if (!created) return;
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}
