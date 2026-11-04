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

    // 2. Mes notifications, les plus récentes d'abord.
    public async Task<List<NotificationResponse>> ListAsync(bool unreadOnly)
    {
        var query = _db.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientId == _currentUser.UserId);

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        return await query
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
            .ToListAsync();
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