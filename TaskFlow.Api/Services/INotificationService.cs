using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface INotificationService
{
    Task<int> CountUnreadAsync();

    Task<PagedResponse<NotificationResponse>> ListAsync(NotificationListQuery? query = null);

    Task MarkAsReadAsync(int id);

    Task MarkAllAsReadAsync();
}