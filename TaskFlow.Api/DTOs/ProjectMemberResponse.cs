using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class ProjectMemberResponse
{
    public int UserId { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public ProjectRole Role { get; set; }
    public DateTime JoinedAt { get; set; }
}