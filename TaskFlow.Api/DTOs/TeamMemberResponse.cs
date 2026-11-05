using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class TeamMemberResponse
{
    public int UserId { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public TeamRole Role { get; set; }
    public DateTime JoinedAt { get; set; }
}