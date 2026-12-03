using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace TaskManagement.Api.Models;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class TaskRequest
{
    [Required, StringLength(200)]
    public string Title { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [EnumDataType(typeof(TaskStatus))]
    public TaskStatus Status { get; init; } = TaskStatus.Pending;

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; init; } = TaskPriority.Low;

    [StringLength(100)]
    public string? Category { get; init; }

    public DateTime? DueDate { get; init; }

    [Required, StringLength(450)]
    public string AssignedUserId { get; init; } = string.Empty;
}
