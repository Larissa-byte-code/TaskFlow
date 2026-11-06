using Microsoft.AspNetCore.Mvc;
using TaskFlow.DTOs;
using TaskFlow.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId}/members")]
public class ProjectMembersController : ControllerBase
{
    private readonly IProjectMemberService _memberService;

    public ProjectMembersController(IProjectMemberService memberService)
    {
        _memberService = memberService;
    }

    [HttpPost]
    public async Task<ActionResult<ProjectMemberResponse>> Add(
        int projectId,
        AddProjectMemberRequest request)
    {
        var member = await _memberService.AddAsync(projectId, request);
        return Created($"/api/projects/{projectId}/members", member);
    }

    [HttpGet]
    public async Task<ActionResult<List<ProjectMemberResponse>>> List(int projectId)
    {
        var members = await _memberService.ListAsync(projectId);
        return Ok(members);
    }

    [HttpDelete("{userId}")]
    public async Task<IActionResult> Remove(int projectId, int userId)
    {
        await _memberService.RemoveAsync(projectId, userId);
        return NoContent();
    }
}