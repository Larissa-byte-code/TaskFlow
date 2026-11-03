using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class TaskHistoryResponse
{
    public int Id { get; set; }
    public TaskItemStatus FromStatus { get; set; }
    public TaskItemStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAt { get; set; }
    public string ChangedByName { get; set; } = "";
}