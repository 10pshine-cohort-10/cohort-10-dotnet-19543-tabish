using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Api.Models;

public class TaskItem
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    [EnumDataType(typeof(TaskStatus))]
    public TaskStatus Status { get; set; } = TaskStatus.Pending;

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Low;

    [StringLength(100)]
    public string? Category { get; set; }

    public DateTime? DueDate { get; set; }

    [StringLength(450)]
    public string? AssignedUserId { get; set; }
    public ApplicationUser? AssignedUser { get; set; }

    [StringLength(450)]
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }

    public bool IsDeleted { get; set; } = false;
}
