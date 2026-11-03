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
            AssigneeName = task.Assignee?.DisplayName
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

    // Bouchons : on les écrira aux prochaines étapes.
    public Task<List<TaskResponse>> ListByProjectAsync(int projectId)
        => throw new NotImplementedException();

    public Task<TaskResponse> UpdateAsync(int id, UpdateTaskRequest request)
        => throw new NotImplementedException();

    public Task DeleteAsync(int id)
        => throw new NotImplementedException();
}