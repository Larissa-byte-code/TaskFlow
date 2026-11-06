using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class ProjectMemberService : IProjectMemberService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public ProjectMemberService(AppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // L'utilisateur connecté fait-il partie de ce projet ?
    private Task<bool> IsMemberAsync(int projectId)
    {
        return _db.ProjectMembers.AnyAsync(pm =>
            pm.ProjectId == projectId &&
            pm.UserId == _currentUser.UserId);
    }

    // L'utilisateur connecté est-il chef de ce projet ?
    private Task<bool> IsChefAsync(int projectId)
    {
        return _db.ProjectMembers.AnyAsync(pm =>
            pm.ProjectId == projectId &&
            pm.UserId == _currentUser.UserId &&
            pm.Role == ProjectRole.ChefDeProjet);
    }

    // 1. Ajoute une personne au projet, par son e-mail (réservé au chef).
    public async Task<ProjectMemberResponse> AddAsync(
        int projectId,
        AddProjectMemberRequest request)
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
                "Seul le chef de projet peut ajouter un membre.");
        }

        if (project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de modifier les membres d'un projet archivé.");
        }

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null)
        {
            throw new NotFoundException(
                "Aucun compte ne correspond à cette adresse e-mail.");
        }

        // Pour entrer dans un projet, il faut déjà faire partie de son équipe.
        bool inTeam = await _db.TeamMembers.AnyAsync(tm =>
            tm.TeamId == project.TeamId && tm.UserId == user.Id);

        if (!inTeam)
        {
            throw new BusinessRuleException(
                "Cette personne ne fait pas partie de l'équipe du projet : " +
                "ajoutez-la d'abord à l'équipe.");
        }

        bool alreadyMember = await _db.ProjectMembers.AnyAsync(pm =>
            pm.ProjectId == projectId && pm.UserId == user.Id);

        if (alreadyMember)
        {
            throw new ConflictException("Cette personne fait déjà partie du projet.");
        }

        var member = new ProjectMember
        {
            ProjectId = projectId,
            UserId = user.Id,
            Role = request.Role,
            JoinedAt = DateTime.UtcNow
        };

        _db.ProjectMembers.Add(member);
        await _db.SaveChangesAsync();

        return new ProjectMemberResponse
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            Role = member.Role,
            JoinedAt = member.JoinedAt
        };
    }

    // 2. Liste les membres d'un projet (réservé aux membres).
    public async Task<List<ProjectMemberResponse>> ListAsync(int projectId)
    {
        bool projectExists = await _db.Projects.AnyAsync(p => p.Id == projectId);

        if (!projectExists)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsMemberAsync(projectId))
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent consulter sa liste de membres.");
        }

        return await _db.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.ProjectId == projectId)
            .OrderBy(pm => pm.JoinedAt)
            .Select(pm => new ProjectMemberResponse
            {
                UserId = pm.UserId,
                Email = pm.User.Email,
                DisplayName = pm.User.DisplayName,
                Role = pm.Role,
                JoinedAt = pm.JoinedAt
            })
            .ToListAsync();
    }

    // 3. Retire une personne du projet (réservé au chef).
    public async Task RemoveAsync(int projectId, int userId)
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
                "Seul le chef de projet peut retirer un membre.");
        }

        if (project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de modifier les membres d'un projet archivé.");
        }

        var member = await _db.ProjectMembers
            .FirstOrDefaultAsync(pm => pm.ProjectId == projectId && pm.UserId == userId);

        if (member is null)
        {
            throw new NotFoundException("Cette personne ne fait pas partie du projet.");
        }

        // Un projet doit toujours garder au moins un chef.
        if (member.Role == ProjectRole.ChefDeProjet)
        {
            int chefs = await _db.ProjectMembers.CountAsync(pm =>
                pm.ProjectId == projectId && pm.Role == ProjectRole.ChefDeProjet);

            if (chefs <= 1)
            {
                throw new BusinessRuleException(
                    "Impossible de retirer le dernier chef du projet.");
            }
        }

        // On ne retire pas quelqu'un qui a encore du travail non livré dans ce projet.
        bool hasOpenTasks = await _db.TaskItems.AnyAsync(t =>
            t.ProjectId == projectId &&
            t.AssigneeId == userId &&
            !t.IsArchived &&
            t.Status != TaskItemStatus.Livre);

        if (hasOpenTasks)
        {
            throw new BusinessRuleException(
                "Cette personne a encore des tâches non livrées dans ce projet : " +
                "livrez-les ou archivez-les d'abord.");
        }

        _db.ProjectMembers.Remove(member);
        await _db.SaveChangesAsync();
    }
}