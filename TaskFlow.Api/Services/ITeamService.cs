using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface ITeamService
{
    Task<TeamResponse> CreateAsync(CreateTeamRequest request);

    Task<List<TeamResponse>> ListMineAsync();

    Task<TeamDetailResponse> GetByIdAsync(int id);

    Task<TeamMemberResponse> AddMemberAsync(int teamId, AddTeamMemberRequest request);

    Task RemoveMemberAsync(int teamId, int userId);
}