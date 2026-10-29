
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

// Un faux utilisateur courant pour les tests.
// Il renvoie l'identifiant qu'on lui donne.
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

    // Exécuté avant chaque test :
    // crée une base de données en mémoire avec un utilisateur et une équipe.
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

        _userId = user.Id;
        _teamId = team.Id;
    }

    // Exécuté après chaque test :
    // ferme la connexion et libère la base en mémoire.
    public void Dispose()
    {
        _connection.Dispose();
    }

    // Construit le service à tester avec le contexte
    // et l'utilisateur courant de test.
    private ProjectService CreateService(AppDbContext context)
    {
        return new ProjectService(
            context,
            new TestCurrentUser(_userId));
    }

    // TEST 1 :
    // Vérifie la création du projet et les informations renvoyées.
    [Fact]
    public async Task CreateAsync_cree_le_projet_et_renvoie_les_noms()
    {
        // ARRANGE : préparer les données.
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Site vitrine",
            TeamId = _teamId
        };

        // ACT : créer le projet.
        var response = await service.CreateAsync(request);

        // ASSERT : vérifier la réponse.
        Assert.Equal("Site vitrine", response.Name);
        Assert.Equal("Équipe Web", response.TeamName);
        Assert.Equal("Rasoa", response.CreatedByName);
        Assert.False(response.IsArchived);

        // Vérifier que le projet possède bien son membre initial.
        var project = await context.Projects
            .Include(p => p.Members)
            .FirstAsync(p => p.Id == response.Id);

        Assert.Single(project.Members);

        var member = project.Members.Single();

        Assert.Equal(_userId, member.UserId);
        Assert.Equal(ProjectRole.ChefDeProjet, member.Role);
    }

    // TEST 2 :
    // Vérifie qu'on ne peut pas créer un projet
    // avec une équipe qui n'existe pas.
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

    // TEST 3 :
    // Vérifie que l'archivage marque le projet comme archivé.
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

    // TEST 4 :
    // Vérifie qu'une date de début postérieure à la date de fin
    // provoque une BusinessRuleException.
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

    // TEST 5 :
    // Vérifie qu'une recherche d'un projet inexistant
    // provoque une NotFoundException.
    [Fact]
    public async Task GetByIdAsync_lance_exception_si_projet_absent()
    {
        using var context = new AppDbContext(_options);
        var service = CreateService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.GetByIdAsync(9999));
    }
}
