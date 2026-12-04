using Microsoft.Data.SqlClient;

namespace TaskManagement.Tests;

public class DatabaseSafetyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Server=localhost;Database=TaskManagementDb;Integrated Security=True")]
    [InlineData("Server=localhost;Database=master;Integrated Security=True")]
    [InlineData("Server=localhost;Database=TaskManagementTests_old;Integrated Security=True")]
    [InlineData("Server=localhost;Database=TaskManagementTests;AttachDbFilename=test.mdf;Integrated Security=True")]
    public void UnsafeOrMissingConnectionString_IsRejectedBeforeConnecting(string? configuration)
    {
        // Act and Assert
        Assert.Throws<InvalidOperationException>(() => TestDatabase.CreateConnectionString(configuration, Guid.NewGuid()));
    }

    [Fact]
    public void DedicatedConnectionString_UsesUniqueTestDatabaseName()
    {
        // Arrange
        var runId = Guid.NewGuid();

        // Act
        var connection = TestDatabase.CreateConnectionString(
            "Server=localhost;Database=TaskManagementTests;Integrated Security=True", runId);

        // Assert
        Assert.Equal($"TaskManagementTests_{runId:N}", new SqlConnectionStringBuilder(connection).InitialCatalog);
    }
}
