using Microsoft.AspNetCore.Mvc;
using TaskFlow.DTOs;
using TaskFlow.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Route("api")]
public class TasksController : ControllerBase
{
    private readonly ITaskService _taskService;

    public TasksController(ITaskService taskService)
    {
        _taskService = taskService;
    }

    [HttpPost("projects/{projectId}/tasks")]
    public async Task<ActionResult<TaskResponse>> Create(
        int projectId,
        CreateTaskRequest request)
    {
        var task = await _taskService.CreateAsync(projectId, request);
        return CreatedAtAction(nameof(GetById), new { id = task.Id }, task);
    }

  
    [HttpGet("projects/{projectId}/tasks")]
    public async Task<ActionResult<PagedResponse<TaskResponse>>> ListByProject(
        int projectId,
        [FromQuery] TaskListQuery query)
    {
        var tasks = await _taskService.ListByProjectAsync(projectId, query);
        return Ok(tasks);
    }

    [HttpGet("tasks/{id}")]
    public async Task<ActionResult<TaskResponse>> GetById(int id)
    {
        var task = await _taskService.GetByIdAsync(id);
        return Ok(task);
    }

    [HttpPut("tasks/{id}")]
    public async Task<ActionResult<TaskResponse>> Update(int id, UpdateTaskRequest request)
    {
        var task = await _taskService.UpdateAsync(id, request);
        return Ok(task);
    }

    [HttpDelete("tasks/{id}")]
    public async Task<IActionResult> Archive(int id)
    {
        await _taskService.ArchiveAsync(id);
        return NoContent();
    }
    [HttpPut("tasks/{id}/assign")]
    public async Task<ActionResult<TaskResponse>> Assign(int id, AssignTaskRequest request)
    {
        var task = await _taskService.AssignAsync(id, request);
        return Ok(task);
    }
    [HttpPut("tasks/{id}/status")]
    public async Task<ActionResult<TaskResponse>> ChangeStatus(int id, ChangeStatusRequest request)
    {
        var task = await _taskService.ChangeStatusAsync(id, request);
        return Ok(task);
    }
    [HttpGet("tasks/{id}/history")]
    public async Task<ActionResult<List<TaskHistoryResponse>>> GetHistory(int id)
    {
        var history = await _taskService.GetHistoryAsync(id);
        return Ok(history);
    }
}