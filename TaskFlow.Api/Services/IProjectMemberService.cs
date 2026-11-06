using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface IProjectMemberService
{
    Task<ProjectMemberResponse> AddAsync(int projectId, AddProjectMemberRequest request);

    Task<List<ProjectMemberResponse>> ListAsync(int projectId);

    Task RemoveAsync(int projectId, int userId);
}