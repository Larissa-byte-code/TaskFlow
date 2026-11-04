using Microsoft.AspNetCore.Mvc;
using TaskFlow.DTOs;
using TaskFlow.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Route("api")]
public class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;

    public CommentsController(ICommentService commentService)
    {
        _commentService = commentService;
    }

    [HttpPost("tasks/{taskId}/comments")]
    public async Task<ActionResult<CommentResponse>> Add(
        int taskId,
        CreateCommentRequest request)
    {
        var comment = await _commentService.AddAsync(taskId, request);
        return Created($"/api/tasks/{taskId}/comments", comment);
    }

    [HttpGet("tasks/{taskId}/comments")]
    public async Task<ActionResult<List<CommentResponse>>> ListByTask(int taskId)
    {
        var comments = await _commentService.ListByTaskAsync(taskId);
        return Ok(comments);
    }
}