using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManagement.Api.Auth;
using TaskManagement.Api.Models;
using TaskManagement.Api.Services;
using TaskStatus = TaskManagement.Api.Models.TaskStatus;

namespace TaskManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin + "," + AppRoles.User)]
[Route("api/tasks")]
public class TasksController(TaskService tasks) : ControllerBase
{
    private string CurrentUserId => User.FindFirstValue("sub") ?? string.Empty;
    private bool IsAdmin => User.IsInRole(AppRoles.Admin);

    [HttpGet]
    public async Task<IActionResult> GetTasks(
        [FromQuery, EnumDataType(typeof(TaskStatus))] TaskStatus? status,
        [FromQuery, EnumDataType(typeof(TaskPriority))] TaskPriority? priority)
    {
        var results = await tasks.GetTasksAsync(CurrentUserId, IsAdmin, status, priority);
        return Ok(results.Select(TaskResponse.FromTask));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetTask(int id)
    {
        var task = await tasks.GetTaskAsync(id, CurrentUserId, IsAdmin);
        return task is null ? NotFound(new { message = "Task not found." }) : Ok(TaskResponse.FromTask(task));
    }

    [HttpPost]
    public async Task<IActionResult> Create(TaskRequest request)
    {
        var assignmentError = await ValidateAssignmentAsync(request.AssignedUserId);
        if (assignmentError is not null)
        {
            return assignmentError;
        }

        var task = await tasks.CreateAsync(request, CurrentUserId);
        return CreatedAtAction(nameof(GetTask), new { id = task.Id }, TaskResponse.FromTask(task));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TaskRequest request)
    {
        var task = await tasks.GetTaskAsync(id, CurrentUserId, IsAdmin);
        if (task is null)
        {
            return NotFound(new { message = "Task not found." });
        }

        var assignmentError = await ValidateAssignmentAsync(request.AssignedUserId);
        if (assignmentError is not null)
        {
            return assignmentError;
        }

        await tasks.UpdateAsync(task, request);
        return Ok(TaskResponse.FromTask(task));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var task = await tasks.GetTaskAsync(id, CurrentUserId, IsAdmin);
        if (task is null)
        {
            return NotFound(new { message = "Task not found." });
        }

        await tasks.SoftDeleteAsync(task);
        return NoContent();
    }

    private async Task<IActionResult?> ValidateAssignmentAsync(string assignedUserId)
    {
        if (!IsAdmin && assignedUserId != CurrentUserId)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "You can only assign tasks to yourself." });
        }
        if (!await tasks.IsActiveUserAsync(assignedUserId))
        {
            return BadRequest(new { message = "Assigned user must exist and be active." });
        }

        return null;
    }
}
