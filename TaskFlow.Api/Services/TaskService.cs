using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class TaskService : ITaskService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly INotifier _notifier;

    public TaskService(AppDbContext db, ICurrentUser currentUser, INotifier notifier)
    {
        _db = db;
        _currentUser = currentUser;
        _notifier = notifier;
    }

    // Transitions autorisées : (statut de départ, statut d'arrivée) -> réservé au chef ?
    // true  = seul le chef de projet peut le faire
    // false = le développeur désigné peut le faire aussi
    private static readonly Dictionary<(TaskItemStatus From, TaskItemStatus To), bool> Transitions = new()
    {
        [(TaskItemStatus.Affecte, TaskItemStatus.PriseEnMain)] = false,
        [(TaskItemStatus.PriseEnMain, TaskItemStatus.TestEnCours)] = false,
        [(TaskItemStatus.TestEnCours, TaskItemStatus.Termine)] = false,
        [(TaskItemStatus.Termine, TaskItemStatus.PriseEnMain)] = true,
        [(TaskItemStatus.Termine, TaskItemStatus.Livre)] = true,
    };

    // L'utilisateur connecté fait-il partie de ce projet ?
    private Task<bool> IsMemberAsync(int projectId)
    {
        return _db.ProjectMembers.AnyAsync(m =>
            m.ProjectId == projectId &&
            m.UserId == _currentUser.UserId);
    }

    // L'utilisateur connecté est-il chef de ce projet ?
    private Task<bool> IsChefAsync(int projectId)
    {
        return _db.ProjectMembers.AnyAsync(m =>
            m.ProjectId == projectId &&
            m.UserId == _currentUser.UserId &&
            m.Role == ProjectRole.ChefDeProjet);
    }

    // Nom affiché de l'utilisateur connecté, pour écrire les messages de notification.
    private async Task<string> GetCurrentUserNameAsync()
    {
        return await _db.Users
            .Where(u => u.Id == _currentUser.UserId)
            .Select(u => u.DisplayName)
            .FirstAsync();
    }

    // Convertit une entité TaskItem en DTO TaskResponse.
    private TaskResponse MapToResponse(TaskItem task)
    {
        return new TaskResponse
        {
            Id = task.Id,
            ProjectId = task.ProjectId,
            Title = task.Title,
            Description = task.Description,
            Status = task.Status,
            Priority = task.Priority,
            DueDate = task.DueDate,
            CreatedAt = task.CreatedAt,
            UpdatedAt = task.UpdatedAt,
            CreatedByName = task.CreatedBy.DisplayName,
            AssigneeId = task.AssigneeId,
            AssigneeName = task.Assignee?.DisplayName,
            IsArchived = task.IsArchived
        };
    }

    // 1. Crée une tâche dans un projet (réservé au chef de projet).
    public async Task<TaskResponse> CreateAsync(
        int projectId,
        CreateTaskRequest request)
    {
        var project = await _db.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project is null)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsChefAsync(projectId))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut créer une tâche.");
        }

        if (project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible d'ajouter une tâche à un projet archivé.");
        }

        var task = new TaskItem
        {
            ProjectId = projectId,
            Title = request.Title,
            Description = request.Description,
            Status = TaskItemStatus.Nouvelle,
            Priority = request.Priority,
            DueDate = request.DueDate,
            CreatedById = _currentUser.UserId,
            CreatedAt = DateTime.UtcNow
        };

        _db.TaskItems.Add(task);
        await _db.SaveChangesAsync();

        return await GetByIdAsync(task.Id);
    }

    // 2. Recherche une tâche par son identifiant (réservé aux membres du projet).
    public async Task<TaskResponse> GetByIdAsync(int id)
    {
        var task = await _db.TaskItems
            .AsNoTracking()
            .Include(t => t.CreatedBy)
            .Include(t => t.Assignee)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        if (!await IsMemberAsync(task.ProjectId))
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent consulter cette tâche.");
        }

        return MapToResponse(task);
    }

    // Trie les tâches selon le critère demandé.
    // Un second critère (l'identifiant) garde l'ordre stable d'une page à l'autre.
    private static IOrderedQueryable<TaskItem> ApplySort(
        IQueryable<TaskItem> tasks,
        string? sortBy,
        bool desc)
    {
        var ordered = sortBy?.ToLowerInvariant() switch
        {
            // Les tâches sans échéance sont toujours placées en dernier.
            "duedate" => desc
                ? tasks.OrderBy(t => t.DueDate == null).ThenByDescending(t => t.DueDate)
                : tasks.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate),

            "priority" => desc
                ? tasks.OrderByDescending(t => t.Priority)
                : tasks.OrderBy(t => t.Priority),

            "title" => desc
                ? tasks.OrderByDescending(t => t.Title)
                : tasks.OrderBy(t => t.Title),

            // Par défaut, ou si le critère est inconnu : date de création.
            _ => desc
                ? tasks.OrderByDescending(t => t.CreatedAt)
                : tasks.OrderBy(t => t.CreatedAt)
        };

        return ordered.ThenBy(t => t.Id);
    }

    // 3. Liste les tâches d'un projet, avec filtres, tri et pagination
    //    (réservé aux membres du projet).
    public async Task<PagedResponse<TaskResponse>> ListByProjectAsync(
        int projectId,
        TaskListQuery? query = null)
    {
        query ??= new TaskListQuery();

        bool projectExists = await _db.Projects
            .AnyAsync(p => p.Id == projectId);

        if (!projectExists)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsMemberAsync(projectId))
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent consulter ses tâches.");
        }

        // 1. Point de départ : toutes les tâches du projet.
        var tasks = _db.TaskItems
            .AsNoTracking()
            .Include(t => t.CreatedBy)
            .Include(t => t.Assignee)
            .Where(t => t.ProjectId == projectId);

        // 2. Chaque filtre fourni ajoute une condition.
        if (!query.IncludeArchived)
        {
            tasks = tasks.Where(t => !t.IsArchived);
        }

        if (query.Status is TaskItemStatus status)
        {
            tasks = tasks.Where(t => t.Status == status);
        }

        if (query.Priority is TaskPriority priority)
        {
            tasks = tasks.Where(t => t.Priority == priority);
        }

        if (query.Mine)
        {
            var me = _currentUser.UserId;
            tasks = tasks.Where(t => t.AssigneeId == me);
        }
        else if (query.AssigneeId is int assigneeId)
        {
            tasks = tasks.Where(t => t.AssigneeId == assigneeId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // On compare en minuscules des deux côtés : la recherche ne dépend plus
            // du réglage de casse de la base de données.
            var text = query.Search.Trim().ToLowerInvariant();
            tasks = tasks.Where(t => t.Title.ToLower().Contains(text));
        }

        // 3. Tri, puis découpage en pages.
        var page = await ApplySort(tasks, query.SortBy, query.Desc)
            .ToPagedAsync(query.Page, query.PageSize);

        return page.Map(task => MapToResponse(task));
    }

    // 4. Modifie une tâche existante (réservé au chef de projet).
    public async Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request)
    {
        var task = await _db.TaskItems
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        if (!await IsChefAsync(task.ProjectId))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut modifier une tâche.");
        }

        if (task.Project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de modifier une tâche d'un projet archivé.");
        }

        if (task.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de modifier une tâche archivée.");
        }

        task.Title = request.Title;
        task.Description = request.Description;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return await GetByIdAsync(task.Id);
    }

    // 5. Archive une tâche existante (réservé au chef de projet).
    public async Task ArchiveAsync(int id)
    {
        var task = await _db.TaskItems
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        if (!await IsChefAsync(task.ProjectId))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut archiver une tâche.");
        }

        if (task.IsArchived)
        {
            throw new BusinessRuleException("Cette tâche est déjà archivée.");
        }

        task.IsArchived = true;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
    }

    // 6. Affecte une tâche à un développeur (réservé au chef de projet).
    public async Task<TaskResponse> AssignAsync(int id, AssignTaskRequest request)
    {
        var task = await _db.TaskItems
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        // Seul le chef de ce projet peut affecter une tâche.
        if (!await IsChefAsync(task.ProjectId))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut affecter une tâche.");
        }

        if (task.Project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible d'affecter une tâche d'un projet archivé.");
        }

        if (task.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible d'affecter une tâche archivée.");
        }

        if (task.Status != TaskItemStatus.Nouvelle)
        {
            throw new BusinessRuleException(
                "Seule une tâche nouvelle peut être affectée.");
        }

        // Le développeur désigné doit faire partie du projet.
        bool isMember = await _db.ProjectMembers.AnyAsync(m =>
            m.ProjectId == task.ProjectId &&
            m.UserId == request.AssigneeId);

        if (!isMember)
        {
            throw new BusinessRuleException(
                "Le développeur désigné n'est pas membre du projet.");
        }

        var now = DateTime.UtcNow;

        task.AssigneeId = request.AssigneeId;
        task.Status = TaskItemStatus.Affecte;
        task.UpdatedAt = now;

        // Trace du changement de statut.
        task.History.Add(new TaskHistory
        {
            ChangedById = _currentUser.UserId,
            FromStatus = TaskItemStatus.Nouvelle,
            ToStatus = TaskItemStatus.Affecte,
            ChangedAt = now
        });

        // Le développeur désigné est prévenu (sauf si le chef s'est affecté la tâche).
        if (request.AssigneeId != _currentUser.UserId)
        {
            var actorName = await GetCurrentUserNameAsync();

            _notifier.Notify(
                request.AssigneeId,
                task.Id,
                NotificationType.TacheAffectee,
                $"{actorName} vous a affecté la tâche « {task.Title} ».");
        }

        // Un seul enregistrement : la tâche, son historique et la notification.
        await _db.SaveChangesAsync();

        return await GetByIdAsync(task.Id);
    }

    // 7. Fait avancer une tâche dans le workflow.
    public async Task<TaskResponse> ChangeStatusAsync(int id, ChangeStatusRequest request)
    {
        var task = await _db.TaskItems
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        bool isChef = await IsChefAsync(task.ProjectId);
        bool isAssignee = task.AssigneeId == _currentUser.UserId;

        // Ni chef, ni développeur désigné : aucun droit sur cette tâche.
        if (!isChef && !isAssignee)
        {
            throw new ForbiddenException(
                "Vous n'avez pas le droit de changer le statut de cette tâche.");
        }

        if (task.Project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de changer le statut d'une tâche d'un projet archivé.");
        }

        if (task.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de changer le statut d'une tâche archivée.");
        }

        // Cette transition existe-t-elle dans la table ?
        if (!Transitions.TryGetValue((task.Status, request.ToStatus), out bool chefOnly))
        {
            throw new BusinessRuleException(
                $"Transition impossible : {task.Status} vers {request.ToStatus}.");
        }

        // Certaines transitions sont réservées au chef.
        if (chefOnly && !isChef)
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut effectuer cette transition.");
        }

        // Le retour d'une tâche terminée doit être expliqué.
        bool isReturn = task.Status == TaskItemStatus.Termine
                        && request.ToStatus == TaskItemStatus.PriseEnMain;

        if (isReturn && string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new BusinessRuleException(
                "Un motif est obligatoire pour renvoyer une tâche terminée.");
        }

        var from = task.Status;
        var now = DateTime.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        task.Status = request.ToStatus;
        task.UpdatedAt = now;

        task.History.Add(new TaskHistory
        {
            ChangedById = _currentUser.UserId,
            FromStatus = from,
            ToStatus = request.ToStatus,
            Reason = reason,
            ChangedAt = now
        });

        // Les autres participants de la tâche sont prévenus.
        var actorName = await GetCurrentUserNameAsync();

        if (isReturn)
        {
            await _notifier.NotifyParticipantsAsync(
                task,
                _currentUser.UserId,
                NotificationType.TacheRenvoyee,
                $"{actorName} a renvoyé la tâche « {task.Title} » : {reason}");
        }
        else
        {
            await _notifier.NotifyParticipantsAsync(
                task,
                _currentUser.UserId,
                NotificationType.StatutModifie,
                $"{actorName} a fait passer la tâche « {task.Title} » de {from} à {request.ToStatus}.");
        }

        // Un seul enregistrement : le statut, l'historique et les notifications.
        await _db.SaveChangesAsync();

        return await GetByIdAsync(task.Id);
    }

    // 8. Renvoie l'historique d'une tâche (réservé aux membres du projet).
    public async Task<List<TaskHistoryResponse>> GetHistoryAsync(int id)
    {
        var task = await _db.TaskItems
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
        }

        if (!await IsMemberAsync(task.ProjectId))
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent consulter l'historique.");
        }

        return await _db.TaskItems
            .AsNoTracking()
            .Where(t => t.Id == id)
            .SelectMany(t => t.History)
            .OrderBy(h => h.Id)
            .Select(h => new TaskHistoryResponse
            {
                Id = h.Id,
                FromStatus = h.FromStatus,
                ToStatus = h.ToStatus,
                Reason = h.Reason,
                ChangedAt = h.ChangedAt,
                ChangedByName = h.ChangedBy.DisplayName
            })
            .ToListAsync();
    }
}