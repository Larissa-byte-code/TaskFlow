namespace TaskFlow.DTOs;

// Une équipe avec la liste de ses membres.
public class TeamDetailResponse : TeamResponse
{
    public List<TeamMemberResponse> Members { get; set; } = new();
}