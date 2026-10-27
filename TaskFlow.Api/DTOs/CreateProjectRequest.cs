using System.ComponentModel.DataAnnotations;

namespace TaskFlow.DTOs;

public class CreateProjectRequest
{
    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }

    [Range(1, int.MaxValue)]
    public int TeamId { get; set; }
}