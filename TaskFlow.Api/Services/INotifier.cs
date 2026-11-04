using TaskFlow.Entities;

namespace TaskFlow.Services;

public interface INotifier
{
    // Prépare une notification pour une personne.
    // N'enregistre rien : c'est l'appelant qui fait SaveChangesAsync.
    void Notify(int recipientId, int taskId, NotificationType type, string message);

    // Prépare une notification pour les autres participants de la tâche :
    // les chefs du projet et le développeur désigné, sauf l'auteur de l'action.
    Task NotifyParticipantsAsync(
        TaskItem task,
        int actorId,
        NotificationType type,
        string message);
}