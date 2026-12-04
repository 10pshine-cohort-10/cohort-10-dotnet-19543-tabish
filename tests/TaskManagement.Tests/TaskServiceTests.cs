using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Api.Models;
using TaskManagement.Api.Services;
using TaskStatus = TaskManagement.Api.Models.TaskStatus;

namespace TaskManagement.Tests;

public class TaskServiceTests : IntegrationTest
{
    [Fact]
    public async Task Create_ValidTask_PersistsFieldsCreatorAndAssignment()
    {
        // Arrange
        var creator = await CreateUserAsync();
        var assignee = await CreateUserAsync();
        var request = new TaskRequest
        {
            Title = "  Prepare report  ", Description = "  Details  ", Category = "  Work  ",
            Status = TaskStatus.InProgress, Priority = TaskPriority.High,
            DueDate = new DateTime(2030, 1, 15), AssignedUserId = assignee.Id
        };
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);

        // Act
        var task = await service.CreateAsync(request, creator.Id);
        db.ChangeTracker.Clear();

        // Assert
        var stored = await db.Tasks.SingleAsync(item => item.Id == task.Id);
        Assert.Equal("Prepare report", stored.Title);
        Assert.Equal("Details", stored.Description);
        Assert.Equal("Work", stored.Category);
        Assert.Equal(request.Status, stored.Status);
        Assert.Equal(request.Priority, stored.Priority);
        Assert.Equal(request.DueDate, stored.DueDate);
        Assert.Equal(creator.Id, stored.CreatedByUserId);
        Assert.Equal(assignee.Id, stored.AssignedUserId);
        Assert.False(stored.IsDeleted);
    }

    [Fact]
    public async Task Get_AssignedTask_ReturnsTask()
    {
        var user = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);
        var created = await service.CreateAsync(new TaskRequest { Title = "Assigned", AssignedUserId = user.Id }, user.Id);

        var task = await service.GetTaskAsync(created.Id, user.Id, false);

        Assert.NotNull(task);
        Assert.Equal(created.Id, task.Id);
    }

    [Fact]
    public async Task Update_ChangesEditableFieldsAndPreservesCreator()
    {
        var creator = await CreateUserAsync();
        var nextAssignee = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);
        var task = await service.CreateAsync(new TaskRequest { Title = "Original", AssignedUserId = creator.Id }, creator.Id);
        var request = new TaskRequest
        {
            Title = "Updated", Description = "Updated details", Category = "Review",
            Status = TaskStatus.Completed, Priority = TaskPriority.Medium,
            DueDate = new DateTime(2030, 2, 20), AssignedUserId = nextAssignee.Id
        };

        await service.UpdateAsync(task, request);
        db.ChangeTracker.Clear();

        var stored = await db.Tasks.SingleAsync(item => item.Id == task.Id);
        Assert.Equal(request.Title, stored.Title);
        Assert.Equal(request.Description, stored.Description);
        Assert.Equal(request.Category, stored.Category);
        Assert.Equal(request.DueDate, stored.DueDate);
        Assert.Equal(request.Status, stored.Status);
        Assert.Equal(request.Priority, stored.Priority);
        Assert.Equal(nextAssignee.Id, stored.AssignedUserId);
        Assert.Equal(creator.Id, stored.CreatedByUserId);
    }

    [Fact]
    public async Task SoftDelete_HidesTaskWithoutRemovingRecord()
    {
        var user = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);
        var task = await service.CreateAsync(new TaskRequest { Title = "To delete", AssignedUserId = user.Id }, user.Id);

        await service.SoftDeleteAsync(task);
        db.ChangeTracker.Clear();

        Assert.Null(await service.GetTaskAsync(task.Id, user.Id, true));
        Assert.Empty(await service.GetTasksAsync(user.Id, true, null, null));
        Assert.True((await db.Tasks.IgnoreQueryFilters().SingleAsync(item => item.Id == task.Id)).IsDeleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Get_MissingTask_ReturnsNull(bool admin)
    {
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);

        var task = await service.GetTaskAsync(int.MaxValue, Guid.NewGuid().ToString(), admin);

        Assert.Null(task);
    }

    [Fact]
    public async Task IsActiveUser_RejectsMissingAndDeletedUsers()
    {
        var active = await CreateUserAsync();
        var deleted = await CreateUserAsync(deleted: true);
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);

        Assert.True(await service.IsActiveUserAsync(active.Id));
        Assert.False(await service.IsActiveUserAsync(deleted.Id));
        Assert.False(await service.IsActiveUserAsync(Guid.NewGuid().ToString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task List_AdminSeesAllActiveTasks_UserSeesOnlyOwnAssignments(bool admin)
    {
        var first = await CreateUserAsync();
        var second = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var own = new TaskItem { Title = "Own", AssignedUserId = first.Id, CreatedByUserId = second.Id };
        var other = new TaskItem { Title = "Other", AssignedUserId = second.Id };
        db.Tasks.AddRange(own, other, new TaskItem { Title = "Deleted", AssignedUserId = first.Id, IsDeleted = true });
        await db.SaveChangesAsync();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);

        var tasks = await service.GetTasksAsync(first.Id, admin, null, null);

        Assert.Equal(admin ? 2 : 1, tasks.Count);
        Assert.Contains(tasks, task => task.Id == own.Id);
        Assert.Equal(admin, tasks.Any(task => task.Id == other.Id));
    }

    [Fact]
    public async Task Get_OtherUsersTask_ReturnsNullForUserAndTaskForAdmin()
    {
        var assignee = await CreateUserAsync();
        var other = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);
        var task = await service.CreateAsync(new TaskRequest { Title = "Private", AssignedUserId = assignee.Id }, other.Id);

        Assert.Null(await service.GetTaskAsync(task.Id, other.Id, false));
        Assert.NotNull(await service.GetTaskAsync(task.Id, other.Id, true));
    }

    [Theory]
    [InlineData(TaskStatus.Pending, null, 2)]
    [InlineData(null, TaskPriority.High, 2)]
    [InlineData(TaskStatus.Pending, TaskPriority.High, 1)]
    [InlineData(TaskStatus.Completed, TaskPriority.Low, 0)]
    public async Task List_StatusAndPriorityFilters_ReturnOnlyMatchingTasks(TaskStatus? status, TaskPriority? priority, int count)
    {
        var user = await CreateUserAsync();
        await using var db = App.Database.CreateContext();
        db.Tasks.AddRange(
            new TaskItem { Title = "Pending high", AssignedUserId = user.Id, Status = TaskStatus.Pending, Priority = TaskPriority.High },
            new TaskItem { Title = "Pending low", AssignedUserId = user.Id, Status = TaskStatus.Pending, Priority = TaskPriority.Low },
            new TaskItem { Title = "Completed high", AssignedUserId = user.Id, Status = TaskStatus.Completed, Priority = TaskPriority.High });
        await db.SaveChangesAsync();
        var service = new TaskService(db, NullLogger<TaskService>.Instance);

        var tasks = await service.GetTasksAsync(user.Id, false, status, priority);

        Assert.Equal(count, tasks.Count);
        Assert.All(tasks, task =>
        {
            if (status.HasValue) Assert.Equal(status.Value, task.Status);
            if (priority.HasValue) Assert.Equal(priority.Value, task.Priority);
        });
    }
}
