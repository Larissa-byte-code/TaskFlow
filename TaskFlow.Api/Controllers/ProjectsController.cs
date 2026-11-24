using Microsoft.AspNetCore.Mvc;
using TaskFlow.DTOs;
using TaskFlow.Services;

namespace TaskFlow.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly IProjectService _projectService;

    public ProjectsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ProjectResponse>> GetById(int id)
    {
        var project = await _projectService.GetByIdAsync(id);
        return Ok(project);
    }
    [HttpPost]
    public async Task<ActionResult<ProjectResponse>> Create(CreateProjectRequest request)
    {
        var project = await _projectService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = project.Id }, project);
    }
    
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ProjectResponse>>> List(
        [FromQuery] ProjectListQuery query)
    {
        var projects = await _projectService.ListAsync(query);
        return Ok(projects);
    }
    [HttpPut("{id}")]
    public async Task<ActionResult<ProjectResponse>> Update(int id, UpdateProjectRequest request)
    {
        var project = await _projectService.UpdateAsync(id, request);
        return Ok(project);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Archive(int id)
    {
        await _projectService.ArchiveAsync(id);
        return NoContent();
    }
}