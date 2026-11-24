using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public NotificationService(AppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // 1. Le chiffre de la pastille rouge.
    public async Task<int> CountUnreadAsync()
    {
        return await _db.Notifications
            .CountAsync(n => n.RecipientId == _currentUser.UserId && !n.IsRead);
    }

    // 2. Mes notifications, les plus récentes d'abord, page par page.
    public async Task<PagedResponse<NotificationResponse>> ListAsync(
        NotificationListQuery? query = null)
    {
        query ??= new NotificationListQuery();

        var me = _currentUser.UserId;

        var notifications = _db.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientId == me);

        if (query.UnreadOnly)
        {
            notifications = notifications.Where(n => !n.IsRead);
        }

        // On convertit directement en NotificationResponse dans la requête :
        // la base ne lit que les colonnes utiles, et il n'y a plus rien à convertir ensuite.
        return await notifications
            .OrderByDescending(n => n.Id)
            .Select(n => new NotificationResponse
            {
                Id = n.Id,
                TaskId = n.TaskItemId,
                Type = n.Type,
                Message = n.Message,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToPagedAsync(query.Page, query.PageSize);
    }

    // 3. Marque une de mes notifications comme lue.
    public async Task MarkAsReadAsync(int id)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id
                                      && n.RecipientId == _currentUser.UserId);

        if (notification is null)
        {
            throw new NotFoundException("Notification introuvable.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _db.SaveChangesAsync();
        }
    }

    // 4. Marque toutes mes notifications comme lues.
    public async Task MarkAllAsReadAsync()
    {
        await _db.Notifications
            .Where(n => n.RecipientId == _currentUser.UserId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
    }
}