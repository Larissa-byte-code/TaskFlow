using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class TeamResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedByName { get; set; } = "";

    // Mon rôle dans cette équipe.
    public TeamRole MyRole { get; set; }
}