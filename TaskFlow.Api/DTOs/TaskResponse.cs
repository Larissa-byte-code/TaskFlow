using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class TaskResponse
{
    public int Id { get; set; }
    public int ProjectId { get; set; }

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public TaskItemStatus Status { get; set; }
    public TaskPriority Priority { get; set; }

    public DateTime? DueDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public string CreatedByName { get; set; } = "";

    public int? AssigneeId { get; set; }
    public string? AssigneeName { get; set; }
    public bool IsArchived { get; set; }
}