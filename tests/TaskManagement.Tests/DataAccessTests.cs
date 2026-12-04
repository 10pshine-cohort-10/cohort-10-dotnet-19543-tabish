using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Models;

namespace TaskManagement.Tests;

public class DataAccessTests : IntegrationTest
{
    [Fact]
    public async Task SoftDelete_FiltersUsersAndTasksButRetainsStoredRecords()
    {
        // Arrange
        var active = await CreateUserAsync();
        var deleted = await CreateUserAsync(deleted: true);
        await using var db = App.Database.CreateContext();
        var activeTask = new TaskItem { Title = "Active", AssignedUserId = active.Id };
        var deletedTask = new TaskItem { Title = "Deleted", AssignedUserId = deleted.Id, IsDeleted = true };
        db.Tasks.AddRange(activeTask, deletedTask);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Act and Assert
        Assert.False(await db.Users.AnyAsync(user => user.Id == deleted.Id));
        Assert.True(await db.Users.IgnoreQueryFilters().AnyAsync(user => user.Id == deleted.Id && user.IsDeleted));
        Assert.Equal([activeTask.Id], await db.Tasks.Select(task => task.Id).ToArrayAsync());
        Assert.Equal(2, await db.Tasks.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task IncludingDeletedAssigneeAndCreator_DoesNotHideActiveTask()
    {
        var deletedUser = await CreateUserAsync(deleted: true);
        await using var db = App.Database.CreateContext();
        var task = new TaskItem { Title = "Still active", AssignedUserId = deletedUser.Id, CreatedByUserId = deletedUser.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.Tasks.Include(item => item.AssignedUser).Include(item => item.CreatedByUser)
            .SingleAsync(item => item.Id == task.Id);

        Assert.Null(stored.AssignedUser);
        Assert.Null(stored.CreatedByUser);
        Assert.Equal(deletedUser.Id, stored.AssignedUserId);
        Assert.Equal(deletedUser.Id, stored.CreatedByUserId);
    }

    [Fact]
    public async Task UniqueEmailIndex_RejectsDuplicateNonNullNormalizedEmail()
    {
        var existing = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        db.Users.Add(new ApplicationUser { NormalizedEmail = existing.NormalizedEmail });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var sql = Assert.IsType<SqlException>(error.InnerException);
        Assert.Equal(2601, sql.Number);
        Assert.Contains("'EmailIndex'", sql.Message);
        await using var verification = App.Database.CreateContext();
        Assert.Single(await verification.Users.IgnoreQueryFilters()
            .Where(user => user.NormalizedEmail == existing.NormalizedEmail).ToListAsync());
    }

    [Fact]
    public async Task UniqueEmailIndex_AllowsMultipleNullEmails()
    {
        await using var db = App.Database.CreateContext();
        var first = new ApplicationUser();
        var second = new ApplicationUser();
        db.Users.AddRange(first, second);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(2, await db.Users.CountAsync(user => user.NormalizedEmail == null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relationships_RejectMissingAssigneeOrCreator(bool missingAssignee)
    {
        var existing = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        db.Tasks.Add(new TaskItem
        {
            Title = "Invalid reference",
            AssignedUserId = missingAssignee ? Guid.NewGuid().ToString() : existing.Id,
            CreatedByUserId = missingAssignee ? existing.Id : Guid.NewGuid().ToString()
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(547, Assert.IsType<SqlException>(error.InnerException).Number);
        await using var verification = App.Database.CreateContext();
        Assert.Empty(await verification.Tasks.ToListAsync());
    }

    [Fact]
    public async Task Relationships_LoadDistinctAssigneeAndCreatorWithoutCascadeDeletion()
    {
        var creator = await CreateUserAsync();
        var assignee = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var task = new TaskItem { Title = "Separate users", AssignedUserId = assignee.Id, CreatedByUserId = creator.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var stored = await db.Tasks.Include(item => item.AssignedUser).Include(item => item.CreatedByUser).SingleAsync();

        Assert.Equal(assignee.Id, stored.AssignedUser?.Id);
        Assert.Equal(creator.Id, stored.CreatedByUser?.Id);
        Assert.All(db.Model.FindEntityType(typeof(TaskItem))!.GetForeignKeys(),
            relationship => Assert.Equal(DeleteBehavior.NoAction, relationship.DeleteBehavior));
    }

    [Fact]
    public async Task RolledBackTransaction_DoesNotLeavePartialRecords()
    {
        await using var db = App.Database.CreateContext();
        var user = new ApplicationUser { UserName = "rollback" };
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
            db.Tasks.Add(new TaskItem { Title = "Rollback", AssignedUserId = user.Id });
            await db.SaveChangesAsync();

            await transaction.RollbackAsync();
        }
        db.ChangeTracker.Clear();

        Assert.False(await db.Users.IgnoreQueryFilters().AnyAsync(item => item.Id == user.Id));
        Assert.Empty(await db.Tasks.IgnoreQueryFilters().ToListAsync());
    }
}
