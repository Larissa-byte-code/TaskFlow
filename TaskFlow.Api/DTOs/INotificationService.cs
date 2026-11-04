using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface INotificationService
{
    Task<int> CountUnreadAsync();

    Task<List<NotificationResponse>> ListAsync(bool unreadOnly);

    Task MarkAsReadAsync(int id);

    Task MarkAllAsReadAsync();
}