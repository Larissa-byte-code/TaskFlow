using System.ComponentModel.DataAnnotations;
using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class CreateTaskRequest
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(4000)]
    public string? Description { get; set; }

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; } = TaskPriority.Moyenne;

    public DateTime? DueDate { get; set; }
}