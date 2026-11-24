using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class ProjectService : IProjectService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public ProjectService(AppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // Vérifie que les dates du projet sont cohérentes.
    private void ValidateDates(DateTime? startDate, DateTime? dueDate)
    {
        if (startDate.HasValue &&
            dueDate.HasValue &&
            startDate.Value > dueDate.Value)
        {
            throw new BusinessRuleException(
                "La date de début ne peut pas être postérieure à la date limite.");
        }
    }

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

    // Convertit une entité Project en DTO ProjectResponse.
    // Le DTO contient les informations à renvoyer au client.
    private ProjectResponse MapToResponse(Project project)
    {
        return new ProjectResponse
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            StartDate = project.StartDate,
            DueDate = project.DueDate,
            IsArchived = project.IsArchived,
            CreatedAt = project.CreatedAt,
            TeamId = project.TeamId,
            TeamName = project.Team.Name,
            CreatedByName = project.CreatedBy.DisplayName
        };
    }

    // 1. Crée un nouveau projet (réservé à un responsable de l'équipe).
    public async Task<ProjectResponse> CreateAsync(
        CreateProjectRequest request)
    {
        // Vérifie les dates avant de créer le projet.
        ValidateDates(request.StartDate, request.DueDate);

        // Vérifie que l'équipe sélectionnée existe.
        bool teamExists = await _db.Teams
            .AnyAsync(t => t.Id == request.TeamId);

        if (!teamExists)
        {
            throw new NotFoundException("Équipe introuvable.");
        }

        // Seul un responsable de cette équipe peut y créer un projet.
        bool isTeamLead = await _db.TeamMembers.AnyAsync(tm =>
            tm.TeamId == request.TeamId &&
            tm.UserId == _currentUser.UserId &&
            tm.Role == TeamRole.Responsable);

        if (!isTeamLead)
        {
            throw new ForbiddenException(
                "Seul un responsable de l'équipe peut y créer un projet.");
        }

        // Construit le projet et ajoute son créateur
        // comme chef de projet.
        var now = DateTime.UtcNow;
        var project = new Project
        {
            Name = request.Name,
            Description = request.Description,
            StartDate = request.StartDate,
            DueDate = request.DueDate,
            TeamId = request.TeamId,
            IsArchived = false,
            CreatedAt = now,
            CreatedById = _currentUser.UserId,

            Members = new List<ProjectMember>
            {
                new ProjectMember
                {
                    UserId = _currentUser.UserId,
                    Role = ProjectRole.ChefDeProjet,
                    JoinedAt = now
                }
            }
        };

        // Ajoute le projet et son membre au contexte EF Core.
        _db.Projects.Add(project);

        // Enregistre le projet et son membre.
        await _db.SaveChangesAsync();

        // Recharge le projet avec son équipe et son créateur
        // pour construire le DTO de réponse.
        return await GetByIdAsync(project.Id);
    }

    // 2. Recherche un projet par son identifiant (réservé aux membres).
    public async Task<ProjectResponse> GetByIdAsync(int id)
    {
        // Charge les données nécessaires à la réponse
        // sans activer le suivi des modifications.
        var project = await _db.Projects
            .AsNoTracking()
            .Include(p => p.Team)
            .Include(p => p.CreatedBy)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsMemberAsync(id))
        {
            throw new ForbiddenException(
                "Seuls les membres du projet peuvent le consulter.");
        }

        return MapToResponse(project);
    }

    // Trie les projets selon le critère demandé.
    // Un second critère (l'identifiant) garde l'ordre stable d'une page à l'autre.
    private static IOrderedQueryable<Project> ApplySort(
        IQueryable<Project> projects,
        string? sortBy,
        bool desc)
    {
        var ordered = sortBy?.ToLowerInvariant() switch
        {
            "name" => desc
                ? projects.OrderByDescending(p => p.Name)
                : projects.OrderBy(p => p.Name),

            // Les projets sans date limite sont toujours placés en dernier.
            "duedate" => desc
                ? projects.OrderBy(p => p.DueDate == null).ThenByDescending(p => p.DueDate)
                : projects.OrderBy(p => p.DueDate == null).ThenBy(p => p.DueDate),

            // Par défaut, ou si le critère est inconnu : date de création.
            _ => desc
                ? projects.OrderByDescending(p => p.CreatedAt)
                : projects.OrderBy(p => p.CreatedAt)
        };

        return ordered.ThenBy(p => p.Id);
    }

    // 3. Liste les projets dont l'utilisateur est membre, avec recherche,
    //    tri et pagination.
    public async Task<PagedResponse<ProjectResponse>> ListAsync(
        ProjectListQuery? query = null)
    {
        query ??= new ProjectListQuery();

        var me = _currentUser.UserId;

        // 1. Point de départ : les projets dont je fais partie.
        var projects = _db.Projects
            .AsNoTracking()
            .Include(p => p.Team)
            .Include(p => p.CreatedBy)
            .Where(p => p.Members.Any(m => m.UserId == me));

        // 2. Chaque filtre fourni ajoute une condition.
        if (!query.IncludeArchived)
        {
            projects = projects.Where(p => !p.IsArchived);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Comparaison en minuscules : indépendante du réglage de casse de la base.
            var text = query.Search.Trim().ToLowerInvariant();
            projects = projects.Where(p => p.Name.ToLower().Contains(text));
        }

        // 3. Tri, puis découpage en pages.
        var page = await ApplySort(projects, query.SortBy, query.Desc)
            .ToPagedAsync(query.Page, query.PageSize);

        return page.Map(project => MapToResponse(project));
    }

    // 4. Modifie un projet existant (réservé au chef de projet).
    public async Task<ProjectResponse> UpdateAsync(
        int id,
        UpdateProjectRequest request)
    {
        // Recherche le projet à modifier.
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsChefAsync(id))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut modifier le projet.");
        }

        // Interdit la modification d'un projet archivé.
        if (project.IsArchived)
        {
            throw new BusinessRuleException(
                "Impossible de modifier un projet archivé.");
        }

        // Vérifie la cohérence des nouvelles dates.
        ValidateDates(request.StartDate, request.DueDate);

        // Met à jour les propriétés autorisées.
        project.Name = request.Name;
        project.Description = request.Description;
        project.StartDate = request.StartDate;
        project.DueDate = request.DueDate;

        // Enregistre les modifications.
        await _db.SaveChangesAsync();

        // Récupère la réponse avec les noms de l'équipe
        // et du créateur.
        return await GetByIdAsync(project.Id);
    }

    // 5. Archive un projet existant (réservé au chef de projet).
    public async Task ArchiveAsync(int id)
    {
        // Recherche le projet à archiver.
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            throw new NotFoundException("Projet introuvable.");
        }

        if (!await IsChefAsync(id))
        {
            throw new ForbiddenException(
                "Seul le chef de projet peut archiver le projet.");
        }

        // Empêche d'archiver deux fois le même projet.
        if (project.IsArchived)
        {
            throw new BusinessRuleException(
                "Ce projet est déjà archivé.");
        }

        // Marque le projet comme archivé.
        project.IsArchived = true;

        // Enregistre le changement dans la base.
        await _db.SaveChangesAsync();
    }
}