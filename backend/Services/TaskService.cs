using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Data;
using TaskManagement.Api.Models;
using TaskStatus = TaskManagement.Api.Models.TaskStatus;

namespace TaskManagement.Api.Services;

public sealed class TaskService(AppDbContext db, ILogger<TaskService> logger)
{
    public async Task<List<TaskItem>> GetTasksAsync(
        string userId, bool isAdmin, TaskStatus? status, TaskPriority? priority)
    {
        var tasks = AccessibleTasks(userId, isAdmin).AsNoTracking();
        if (status.HasValue)
        {
            tasks = tasks.Where(task => task.Status == status.Value);
        }
        if (priority.HasValue)
        {
            tasks = tasks.Where(task => task.Priority == priority.Value);
        }

        return await tasks.ToListAsync();
    }

    public Task<TaskItem?> GetTaskAsync(int id, string userId, bool isAdmin) =>
        AccessibleTasks(userId, isAdmin).SingleOrDefaultAsync(task => task.Id == id);

    public Task<bool> IsActiveUserAsync(string userId) =>
        db.Users.AnyAsync(user => user.Id == userId && !user.IsDeleted);

    public async Task<TaskItem> CreateAsync(TaskRequest request, string creatorId)
    {
        var task = new TaskItem { CreatedByUserId = creatorId };
        ApplyChanges(task, request);
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        logger.LogInformation("Task {TaskId} created by user {CreatorId} and assigned to user {AssignedUserId}",
            task.Id, creatorId, task.AssignedUserId);
        return task;
    }

    public async Task UpdateAsync(TaskItem task, TaskRequest request)
    {
        var previousAssignedUserId = task.AssignedUserId;
        ApplyChanges(task, request);
        await db.SaveChangesAsync();
        logger.LogInformation("Task {TaskId} updated", task.Id);
        if (previousAssignedUserId != task.AssignedUserId)
        {
            logger.LogInformation("Task {TaskId} assigned to user {AssignedUserId}",
                task.Id, task.AssignedUserId);
        }
    }

    public async Task SoftDeleteAsync(TaskItem task)
    {
        task.IsDeleted = true;
        await db.SaveChangesAsync();
        logger.LogInformation("Task {TaskId} soft deleted", task.Id);
    }

    private IQueryable<TaskItem> AccessibleTasks(string userId, bool isAdmin) =>
        isAdmin ? db.Tasks : db.Tasks.Where(task => task.AssignedUserId == userId);

    private static void ApplyChanges(TaskItem task, TaskRequest request)
    {
        task.Title = request.Title.Trim();
        task.Description = request.Description?.Trim();
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.Category = request.Category?.Trim();
        task.DueDate = request.DueDate;
        task.AssignedUserId = request.AssignedUserId;
    }
}
