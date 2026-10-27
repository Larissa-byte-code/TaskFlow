using System.ComponentModel.DataAnnotations;

namespace TaskFlow.DTOs;

public class UpdateProjectRequest
{
    [Required, MaxLength(150)]
    public string Name { get; set; } = "";
    [MaxLength(2000)]
    public string? Description { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }

    
}