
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

    // 1. Crée un nouveau projet.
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

    // 2. Recherche un projet par son identifiant.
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

        return MapToResponse(project);
    }

    // 3. Récupère les projets actifs.
    public async Task<List<ProjectResponse>> ListAsync()
    {
        // Charge les équipes et les créateurs.
        // Exclut les projets archivés et affiche
        // les plus récents en premier.
        var projects = await _db.Projects
            .AsNoTracking()
            .Include(p => p.Team)
            .Include(p => p.CreatedBy)
            .Where(p => !p.IsArchived)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        // Convertit chaque entité Project en ProjectResponse.
        return projects
            .Select(project => MapToResponse(project))
            .ToList();
    }

    // 4. Modifie un projet existant.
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

    // 5. Archive un projet existant.
    public async Task ArchiveAsync(int id)
    {
        // Recherche le projet à archiver.
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
        {
            throw new NotFoundException("Projet introuvable.");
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
