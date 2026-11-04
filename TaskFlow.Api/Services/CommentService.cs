using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class CommentService : ICommentService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly INotifier _notifier;

    public CommentService(AppDbContext db, ICurrentUser currentUser, INotifier notifier)
    {
        _db = db;
        _currentUser = currentUser;
        _notifier = notifier;
    }

    // Nom affiché de l'utilisateur connecté, pour écrire les messages de notification.
    private async Task<string> GetCurrentUserNameAsync()
    {
        return await _db.Users
            .Where(u => u.Id == _currentUser.UserId)
            .Select(u => u.DisplayName)
            .FirstAsync();
    }

    // Transforme une requête sur des Comment en requête sur des CommentResponse.
    // EF Core ne lit en base que les colonnes dont le DTO a besoin.
    private static IQueryable<CommentResponse> ToResponses(IQueryable<Comment> query)
    {
        return query.Select(c => new CommentResponse
        {
            Id = c.Id,
            TaskId = c.TaskItemId,
            ParentCommentId = c.ParentCommentId,
            Content = c.Content,
            AuthorId = c.AuthorId,
            AuthorName = c.Author.DisplayName,
            CreatedAt = c.CreatedAt
        });
    }

    // 1. Ajoute un commentaire (départ ou réponse) à une tâche.
    public async Task<CommentResponse> AddAsync(int taskId, CreateCommentRequest request)
    {
        var task = await _db.TaskItems
            .AsNoTracking()
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        bool isChef = await _db.ProjectMembers.AnyAsync(m =>
            m.ProjectId == task.ProjectId &&
            m.UserId == _currentUser.UserId &&
            m.Role == ProjectRole.ChefDeProjet);

        bool isAssignee = task.AssigneeId == _currentUser.UserId;

        // Seuls le chef et le développeur désigné peuvent écrire sur cette tâche.
        if (!isChef && !isAssignee)
        {
            throw new ForbiddenException(
                "Seuls le chef de projet et le développeur désigné peuvent commenter cette tâche.");
        }

        if (task.Project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de commenter une tâche d'un projet archivé.");
        }

        if (task.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de commenter une tâche archivée.");
        }

        if (request.ParentCommentId is null)
        {
            // Commentaire de départ : réservé au chef.
            if (!isChef)
            {
                throw new ForbiddenException(
                    "Seul le chef de projet peut lancer un commentaire. " +
                    "Vous pouvez répondre à un commentaire existant.");
            }
        }
        else
        {
            // Réponse : le commentaire visé doit appartenir à CETTE tâche.
            bool parentExists = await _db.Comments.AnyAsync(c =>
                c.Id == request.ParentCommentId &&
                c.TaskItemId == taskId);

            if (!parentExists)
            {
                throw new NotFoundException("Commentaire introuvable sur cette tâche.");
            }
        }

        var comment = new Comment
        {
            TaskItemId = taskId,
            AuthorId = _currentUser.UserId,
            ParentCommentId = request.ParentCommentId,
            Content = request.Content.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.Comments.Add(comment);

        // Les autres participants de la tâche sont prévenus.
        var actorName = await GetCurrentUserNameAsync();
        var action = request.ParentCommentId is null
            ? "a commenté"
            : "a répondu sur";

        await _notifier.NotifyParticipantsAsync(
            task,
            _currentUser.UserId,
            NotificationType.NouveauCommentaire,
            $"{actorName} {action} la tâche « {task.Title} ».");

        // Un seul enregistrement : le commentaire et les notifications.
        await _db.SaveChangesAsync();

        return await ToResponses(
                _db.Comments.AsNoTracking().Where(c => c.Id == comment.Id))
            .FirstAsync();
    }

    // 2. Liste les commentaires d'une tâche (réservé aux membres du projet).
    public async Task<List<CommentResponse>> ListByTaskAsync(int taskId)
    {
        var task = await _db.TaskItems
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        bool isMember = await _db.ProjectMembers.AnyAsync(m =>
            m.ProjectId == task.ProjectId &&
            m.UserId == _currentUser.UserId);

        if (!isMember)
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent lire les commentaires.");
        }

        return await ToResponses(
                _db.Comments
                    .AsNoTracking()
                    .Where(c => c.TaskItemId == taskId)
                    .OrderBy(c => c.Id))
            .ToListAsync();
    }
}