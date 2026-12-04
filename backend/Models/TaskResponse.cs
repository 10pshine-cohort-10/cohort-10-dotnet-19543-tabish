namespace TaskManagement.Api.Models;

public sealed record TaskResponse(
    int Id,
    string Title,
    string? Description,
    TaskStatus Status,
    TaskPriority Priority,
    string? Category,
    DateTime? DueDate,
    string? AssignedUserId,
    string? CreatedByUserId)
{
    public static TaskResponse FromTask(TaskItem task) => new(
        task.Id, task.Title, task.Description, task.Status, task.Priority,
        task.Category, task.DueDate, task.AssignedUserId, task.CreatedByUserId);
}
