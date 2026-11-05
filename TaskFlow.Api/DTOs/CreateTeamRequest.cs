using System.ComponentModel.DataAnnotations;

namespace TaskFlow.DTOs;

public class CreateTeamRequest
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string? Description { get; set; }
}