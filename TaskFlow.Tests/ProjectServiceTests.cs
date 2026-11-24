
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

// Faux utilisateur courant utilisé pour les tests.
public class TestCurrentUser : ICurrentUser
{
    public TestCurrentUser(int userId) => UserId = userId;

    public int UserId { get; }
}

public class ProjectServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly int _userId;
    private readonly int _teamId;

    public ProjectServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new AppDbContext(_options);
        context.Database.EnsureCreated();

        var user = new User
        {
            Email = "rasoa@test.com",
            DisplayName = "Rasoa",
            PasswordHash = "x"
        };

        context.Users.Add(user);
        context.SaveChanges();

                var team = new Team
        {
            Name = "Équipe Web",
            CreatedById = user.Id
        };

        context.Teams.Add(team);
        context.SaveChanges();

        // NOUVEAU : Rasoa devient responsable de l'équipe
        context.TeamMembers.Add(new TeamMember
        {
            TeamId = team.Id,
            UserId = user.Id,
            Role = TeamRole.Responsable,
            JoinedAt = DateTime.UtcNow
        });
        context.SaveChanges();

        _userId = user.Id;
        _teamId = team.Id;
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    private ProjectService CreateService(AppDbContext context)
    {
        return new ProjectService(
            context,
            new TestCurrentUser(_userId));
    }

    // TEST 1 : crée un projet et son chef de projet.
    [Fact]
    public async Task CreateAsync_cree_le_projet_et_renvoie_les_noms()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Site vitrine",
            TeamId = _teamId
        };

        var response = await service.CreateAsync(request);

        Assert.Equal("Site vitrine", response.Name);
        Assert.Equal("Équipe Web", response.TeamName);
        Assert.Equal("Rasoa", response.CreatedByName);
        Assert.False(response.IsArchived);

        var project = await context.Projects
            .Include(p => p.Members)
            .FirstAsync(p => p.Id == response.Id);

        Assert.Single(project.Members);

        var member = project.Members.Single();

        Assert.Equal(_userId, member.UserId);
        Assert.Equal(ProjectRole.ChefDeProjet, member.Role);
    }

    // TEST 2 : refuse une équipe inexistante.
    [Fact]
    public async Task CreateAsync_refuse_une_equipe_inexistante()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Site vitrine",
            TeamId = 9999
        };

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CreateAsync(request));
    }

    // TEST 3 : archive correctement un projet.
    [Fact]
    public async Task ArchiveAsync_marque_le_projet_comme_archive()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = _teamId
            });

        await service.ArchiveAsync(created.Id);

        var archived = await service.GetByIdAsync(created.Id);

        Assert.True(archived.IsArchived);
    }

    // TEST 4 : refuse des dates invalides.
    [Fact]
    public async Task CreateAsync_refuse_des_dates_invalides()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Projet avec dates invalides",
            TeamId = _teamId,
            StartDate = new DateTime(2026, 11, 20),
            DueDate = new DateTime(2026, 11, 10)
        };

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.CreateAsync(request));
    }

    // TEST 5 : lève une exception si le projet est absent.
    [Fact]
    public async Task GetByIdAsync_lance_exception_si_projet_absent()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.GetByIdAsync(9999));
    }

    // TEST 6 : la liste ignore les projets archivés.
    [Fact]
    public async Task ListAsync_ne_renvoie_pas_les_projets_archives()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var premier = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Premier",
                TeamId = _teamId
            });

        var second = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Second",
                TeamId = _teamId
            });

        await service.ArchiveAsync(premier.Id);

        var liste = await service.ListAsync();

        var seul = Assert.Single(liste.Items);

        Assert.Equal(second.Id, seul.Id);
        Assert.Equal("Second", seul.Name);
    }

    // TEST 7 : refuse de modifier un projet archivé.
    [Fact]
    public async Task UpdateAsync_refuse_un_projet_archive()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = _teamId
            });

        await service.ArchiveAsync(created.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.UpdateAsync(
                created.Id,
                new UpdateProjectRequest
                {
                    Name = "Nouveau nom"
                }));
    }

    // TEST 8 : refuse un second archivage.
    [Fact]
    public async Task ArchiveAsync_refuse_un_second_archivage()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = _teamId
            });

        // Premier archivage : il doit réussir.
        await service.ArchiveAsync(created.Id);

        // Second archivage : il doit lever une exception.
        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.ArchiveAsync(created.Id));
    }
}
