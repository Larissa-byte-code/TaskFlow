using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Entities;

namespace TaskFlow.Services;

public class Notifier : INotifier
{
    private const int MaxMessageLength = 500;

    private readonly AppDbContext _db;

    public Notifier(AppDbContext db)
    {
        _db = db;
    }

    public void Notify(int recipientId, int taskId, NotificationType type, string message)
    {
        // Le message ne doit jamais dépasser la limite de la colonne.
        var text = message.Length > MaxMessageLength
            ? message[..MaxMessageLength]
            : message;

        _db.Notifications.Add(new Notification
        {
            RecipientId = recipientId,
            TaskItemId = taskId,
            Type = type,
            Message = text,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
    }

    public async Task NotifyParticipantsAsync(
        TaskItem task,
        int actorId,
        NotificationType type,
        string message)
    {
        // Les chefs du projet...
        var recipients = await _db.ProjectMembers
            .Where(m => m.ProjectId == task.ProjectId
                        && m.Role == ProjectRole.ChefDeProjet)
            .Select(m => m.UserId)
            .ToListAsync();

        // ... et le développeur désigné, s'il y en a un.
        if (task.AssigneeId is int assigneeId)
        {
            recipients.Add(assigneeId);
        }

        // Jamais de notification à soi-même, ni de doublon.
        foreach (var recipientId in recipients.Distinct().Where(id => id != actorId))
        {
            Notify(recipientId, task.Id, type, message);
        }
    }
}