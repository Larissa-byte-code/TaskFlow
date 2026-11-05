using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class TeamService : ITeamService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public TeamService(AppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // Mon rôle dans une équipe, ou rien si je n'en fais pas partie.
    private async Task<TeamRole?> GetMyRoleAsync(int teamId)
    {
        return await _db.TeamMembers
            .Where(tm => tm.TeamId == teamId && tm.UserId == _currentUser.UserId)
            .Select(tm => (TeamRole?)tm.Role)
            .FirstOrDefaultAsync();
    }

    // Les équipes dont je fais partie, avec mon rôle dans chacune.
    private IQueryable<TeamResponse> MyTeams()
    {
        return _db.TeamMembers
            .AsNoTracking()
            .Where(tm => tm.UserId == _currentUser.UserId)
            .Select(tm => new TeamResponse
            {
                Id = tm.TeamId,
                Name = tm.Team.Name,
                Description = tm.Team.Description,
                CreatedAt = tm.Team.CreatedAt,
                CreatedByName = tm.Team.CreatedBy.DisplayName,
                MyRole = tm.Role
            });
    }

    // 1. Crée une équipe : le créateur en devient responsable.
    public async Task<TeamResponse> CreateAsync(CreateTeamRequest request)
    {
        var now = DateTime.UtcNow;

        var team = new Team
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim(),
            CreatedAt = now,
            CreatedById = _currentUser.UserId,
            Members = new List<TeamMember>
            {
                new TeamMember
                {
                    UserId = _currentUser.UserId,
                    Role = TeamRole.Responsable,
                    JoinedAt = now
                }
            }
        };

        _db.Teams.Add(team);
        await _db.SaveChangesAsync();

        return await MyTeams().FirstAsync(t => t.Id == team.Id);
    }

    // 2. Liste mes équipes.
    public async Task<List<TeamResponse>> ListMineAsync()
    {
        return await MyTeams()
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    // 3. Détail d'une équipe avec ses membres (réservé aux membres).
    public async Task<TeamDetailResponse> GetByIdAsync(int id)
    {
        bool exists = await _db.Teams.AnyAsync(t => t.Id == id);

        if (!exists)
        {
            throw new NotFoundException("Équipe introuvable.");
        }

        var mine = await MyTeams().FirstOrDefaultAsync(t => t.Id == id);

        if (mine is null)
        {
            throw new ForbiddenException(
                "Seuls les membres de l'équipe peuvent la consulter.");
        }

        var members = await _db.TeamMembers
            .AsNoTracking()
            .Where(tm => tm.TeamId == id)
            .OrderBy(tm => tm.JoinedAt)
            .Select(tm => new TeamMemberResponse
            {
                UserId = tm.UserId,
                Email = tm.User.Email,
                DisplayName = tm.User.DisplayName,
                Role = tm.Role,
                JoinedAt = tm.JoinedAt
            })
            .ToListAsync();

        return new TeamDetailResponse
        {
            Id = mine.Id,
            Name = mine.Name,
            Description = mine.Description,
            CreatedAt = mine.CreatedAt,
            CreatedByName = mine.CreatedByName,
            MyRole = mine.MyRole,
            Members = members
        };
    }

    // 4. Ajoute une personne à l'équipe, par son e-mail (réservé aux responsables).
    public async Task<TeamMemberResponse> AddMemberAsync(
        int teamId,
        AddTeamMemberRequest request)
    {
        bool teamExists = await _db.Teams.AnyAsync(t => t.Id == teamId);

        if (!teamExists)
        {
            throw new NotFoundException("Équipe introuvable.");
        }

        if (await GetMyRoleAsync(teamId) != TeamRole.Responsable)
        {
            throw new ForbiddenException(
                "Seul un responsable de l'équipe peut y ajouter un membre.");
        }

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null)
        {
            throw new NotFoundException(
                "Aucun compte ne correspond à cette adresse e-mail.");
        }

        bool alreadyMember = await _db.TeamMembers.AnyAsync(tm =>
            tm.TeamId == teamId && tm.UserId == user.Id);

        if (alreadyMember)
        {
            throw new ConflictException("Cette personne fait déjà partie de l'équipe.");
        }

        var member = new TeamMember
        {
            TeamId = teamId,
            UserId = user.Id,
            Role = request.Role,
            JoinedAt = DateTime.UtcNow
        };

        _db.TeamMembers.Add(member);
        await _db.SaveChangesAsync();

        return new TeamMemberResponse
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            Role = member.Role,
            JoinedAt = member.JoinedAt
        };
    }

    // 5. Retire une personne de l'équipe (réservé aux responsables).
    public async Task RemoveMemberAsync(int teamId, int userId)
    {
        bool teamExists = await _db.Teams.AnyAsync(t => t.Id == teamId);

        if (!teamExists)
        {
            throw new NotFoundException("Équipe introuvable.");
        }

        if (await GetMyRoleAsync(teamId) != TeamRole.Responsable)
        {
            throw new ForbiddenException(
                "Seul un responsable de l'équipe peut en retirer un membre.");
        }

        var member = await _db.TeamMembers
            .FirstOrDefaultAsync(tm => tm.TeamId == teamId && tm.UserId == userId);

        if (member is null)
        {
            throw new NotFoundException("Cette personne ne fait pas partie de l'équipe.");
        }

        // Une équipe doit toujours garder au moins un responsable.
        if (member.Role == TeamRole.Responsable)
        {
            int leads = await _db.TeamMembers.CountAsync(tm =>
                tm.TeamId == teamId && tm.Role == TeamRole.Responsable);

            if (leads <= 1)
            {
                throw new BusinessRuleException(
                    "Impossible de retirer le dernier responsable de l'équipe.");
            }
        }

        // On ne retire pas quelqu'un qui travaille encore sur un projet actif de l'équipe.
        bool inActiveProject = await _db.ProjectMembers.AnyAsync(pm =>
            pm.UserId == userId &&
            pm.Project.TeamId == teamId &&
            !pm.Project.IsArchived);

        if (inActiveProject)
        {
            throw new BusinessRuleException(
                "Cette personne participe encore à un projet actif de l'équipe : " +
                "retirez-la d'abord de ce projet.");
        }

        _db.TeamMembers.Remove(member);
        await _db.SaveChangesAsync();
    }
}