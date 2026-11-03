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

    public TaskService(AppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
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

    // 1. Crée une tâche dans un projet.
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

    // 2. Recherche une tâche par son identifiant.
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

        return MapToResponse(task);
    }

    // 3. Liste les tâches d'un projet.
    public async Task<List<TaskResponse>> ListByProjectAsync(int projectId)
    {
        bool projectExists = await _db.Projects
            .AnyAsync(p => p.Id == projectId);

        if (!projectExists)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        var tasks = await _db.TaskItems
            .AsNoTracking()
            .Include(t => t.CreatedBy)
            .Include(t => t.Assignee)
            .Where(t => t.ProjectId == projectId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        return tasks
            .Select(task => MapToResponse(task))
            .ToList();
    }

    // 4. Modifie une tâche existante.
    public async Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request)
    {
        var task = await _db.TaskItems
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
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

    // 5. Archive une tâche existante.
    public async Task ArchiveAsync(int id)
    {
        var task = await _db.TaskItems
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            throw new NotFoundException("Tâche introuvable.");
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
            bool isChef = await _db.ProjectMembers.AnyAsync(m =>
                m.ProjectId == task.ProjectId &&
                m.UserId == _currentUser.UserId &&
                m.Role == ProjectRole.ChefDeProjet);

            if (!isChef)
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

            // Un seul enregistrement : la tâche et son historique sont écrits ensemble.
            await _db.SaveChangesAsync();

            return await GetByIdAsync(task.Id);
        }
}