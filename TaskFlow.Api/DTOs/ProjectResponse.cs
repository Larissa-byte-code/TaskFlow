using System.ComponentModel.DataAnnotations;



public class ProjectResponse
{
    public int Id { get; set; }

    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; }

    public int TeamId { get; set; }
    public string TeamName { get; set; } = "";
    public string CreatedByName { get; set; } = "";

}