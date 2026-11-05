using Microsoft.AspNetCore.Mvc;
using TaskFlow.DTOs;
using TaskFlow.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Route("api/teams")]
public class TeamsController : ControllerBase
{
    private readonly ITeamService _teamService;

    public TeamsController(ITeamService teamService)
    {
        _teamService = teamService;
    }

    [HttpPost]
    public async Task<ActionResult<TeamResponse>> Create(CreateTeamRequest request)
    {
        var team = await _teamService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = team.Id }, team);
    }

    [HttpGet]
    public async Task<ActionResult<List<TeamResponse>>> ListMine()
    {
        var teams = await _teamService.ListMineAsync();
        return Ok(teams);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TeamDetailResponse>> GetById(int id)
    {
        var team = await _teamService.GetByIdAsync(id);
        return Ok(team);
    }

    [HttpPost("{id}/members")]
    public async Task<ActionResult<TeamMemberResponse>> AddMember(
        int id,
        AddTeamMemberRequest request)
    {
        var member = await _teamService.AddMemberAsync(id, request);
        return Created($"/api/teams/{id}", member);
    }

    [HttpDelete("{id}/members/{userId}")]
    public async Task<IActionResult> RemoveMember(int id, int userId)
    {
        await _teamService.RemoveMemberAsync(id, userId);
        return NoContent();
    }
}