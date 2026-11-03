using System.ComponentModel.DataAnnotations;

namespace TaskFlow.DTOs;

public class AssignTaskRequest
{
    [Range(1, int.MaxValue)]
    public int AssigneeId { get; set; }
}