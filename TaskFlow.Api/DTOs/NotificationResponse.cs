using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class NotificationResponse
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public NotificationType Type { get; set; }
    public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}