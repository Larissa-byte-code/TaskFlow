using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class TaskServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly int _userId;
    private readonly int _teamId;

    public TaskServiceTests()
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

    public void Dispose()
    {
        _connection.Dispose();
    }

    private TaskService CreateTaskService(AppDbContext context, int? userId = null)
    {
        return new TaskService(context, new TestCurrentUser(userId ?? _userId));
    }

    private ProjectService CreateProjectService(AppDbContext context)
    {
        return new ProjectService(context, new TestCurrentUser(_userId));
    }

    // Crée un projet actif et renvoie son identifiant.
    private async Task<int> CreateProjectAsync(
        AppDbContext context,
        string name = "Site vitrine")
    {
        var project = await CreateProjectService(context).CreateAsync(
            new CreateProjectRequest
            {
                Name = name,
                TeamId = _teamId
            });

        return project.Id;
    }

    // Crée un utilisateur développeur et, si demandé, l'ajoute au projet.
    private async Task<int> AddDeveloperAsync(
        AppDbContext context,
        int projectId,
        bool addToProject = true)
    {
        var user = new User
        {
            Email = "hery@test.com",
            DisplayName = "Hery",
            PasswordHash = "x"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        if (addToProject)
        {
            context.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = projectId,
                UserId = user.Id,
                Role = ProjectRole.Developpeur,
                JoinedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        return user.Id;
    }
    // TEST 1 : crée une tâche avec les valeurs par défaut.
    [Fact]
    public async Task CreateAsync_cree_la_tache_avec_les_valeurs_par_defaut()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        var response = await service.CreateAsync(
            projectId,
            new CreateTaskRequest { Title = "Préparer la maquette" });

        Assert.Equal("Préparer la maquette", response.Title);
        Assert.Equal(projectId, response.ProjectId);
        Assert.Equal(TaskItemStatus.Nouvelle, response.Status);
        Assert.Equal(TaskPriority.Moyenne, response.Priority);
        Assert.Equal("Rasoa", response.CreatedByName);
        Assert.Null(response.AssigneeId);
        Assert.Null(response.UpdatedAt);
        Assert.False(response.IsArchived);
    }

    // TEST 2 : refuse un projet inexistant.
    [Fact]
    public async Task CreateAsync_refuse_un_projet_inexistant()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CreateAsync(
                9999,
                new CreateTaskRequest { Title = "Tâche orpheline" }));
    }

    // TEST 3 : refuse un projet archivé.
    [Fact]
    public async Task CreateAsync_refuse_un_projet_archive()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        await CreateProjectService(context).ArchiveAsync(projectId);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.CreateAsync(
                projectId,
                new CreateTaskRequest { Title = "Tâche refusée" }));
    }

    // TEST 4 : lève une exception si la tâche est absente.
    [Fact]
    public async Task GetByIdAsync_lance_exception_si_tache_absente()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.GetByIdAsync(9999));
    }

    // TEST 5 : la liste ne contient que les tâches du projet demandé,
    // la plus récente en premier.
    [Fact]
    public async Task ListByProjectAsync_renvoie_les_taches_du_projet_les_plus_recentes_d_abord()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projetA = await CreateProjectAsync(context, "Projet A");
        var projetB = await CreateProjectAsync(context, "Projet B");

        var premiere = await service.CreateAsync(
            projetA, new CreateTaskRequest { Title = "Première" });

        // Petite pause pour garantir deux dates de création différentes.
        await Task.Delay(20);

        var seconde = await service.CreateAsync(
            projetA, new CreateTaskRequest { Title = "Seconde" });

        await service.CreateAsync(
            projetB, new CreateTaskRequest { Title = "Autre projet" });

        var liste = await service.ListByProjectAsync(projetA);

        Assert.Equal(2, liste.Count);
        Assert.All(liste, t => Assert.Equal(projetA, t.ProjectId));
        Assert.Equal(seconde.Id, liste[0].Id);
        Assert.Equal(premiere.Id, liste[1].Id);
    }

    // TEST 6 : modifie une tâche et remplit UpdatedAt.
    [Fact]
    public async Task UpdateAsync_modifie_la_tache_et_remplit_UpdatedAt()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        var created = await service.CreateAsync(
            projectId, new CreateTaskRequest { Title = "Titre initial" });

        var updated = await service.UpdateAsync(
            created.Id,
            new UpdateTaskRequest
            {
                Title = "Titre modifié",
                Priority = TaskPriority.Critique
            });

        Assert.Equal("Titre modifié", updated.Title);
        Assert.Equal(TaskPriority.Critique, updated.Priority);
        Assert.NotNull(updated.UpdatedAt);
        Assert.Equal(created.CreatedAt, updated.CreatedAt);
    }

    // TEST 7 : refuse de modifier une tâche archivée.
    [Fact]
    public async Task UpdateAsync_refuse_une_tache_archivee()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        var created = await service.CreateAsync(
            projectId, new CreateTaskRequest { Title = "Titre initial" });

        await service.ArchiveAsync(created.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.UpdateAsync(
                created.Id,
                new UpdateTaskRequest
                {
                    Title = "Nouveau titre",
                    Priority = TaskPriority.Faible
                }));
    }

    // TEST 8 : archive correctement une tâche.
    [Fact]
    public async Task ArchiveAsync_marque_la_tache_comme_archivee()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        var created = await service.CreateAsync(
            projectId, new CreateTaskRequest { Title = "À archiver" });

        await service.ArchiveAsync(created.Id);

        var archived = await service.GetByIdAsync(created.Id);

        Assert.True(archived.IsArchived);
    }

    // TEST 9 : refuse un second archivage.
    [Fact]
    public async Task ArchiveAsync_refuse_un_second_archivage()
    {
        using var context = new AppDbContext(_options);
        var service = CreateTaskService(context);
        var projectId = await CreateProjectAsync(context);

        var created = await service.CreateAsync(
            projectId, new CreateTaskRequest { Title = "À archiver" });

        await service.ArchiveAsync(created.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.ArchiveAsync(created.Id));
    }
    // TEST 10 : le chef affecte la tâche et l'historique est écrit.
[Fact]
public async Task AssignAsync_affecte_la_tache_et_ecrit_l_historique()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);

    var created = await service.CreateAsync(
        projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

    var assigned = await service.AssignAsync(
        created.Id, new AssignTaskRequest { AssigneeId = devId });

    Assert.Equal(TaskItemStatus.Affecte, assigned.Status);
    Assert.Equal(devId, assigned.AssigneeId);
    Assert.Equal("Hery", assigned.AssigneeName);

    var task = await context.TaskItems
        .Include(t => t.History)
        .FirstAsync(t => t.Id == created.Id);

    var entry = Assert.Single(task.History);

    Assert.Equal(TaskItemStatus.Nouvelle, entry.FromStatus);
    Assert.Equal(TaskItemStatus.Affecte, entry.ToStatus);
    Assert.Equal(_userId, entry.ChangedById);
}

// TEST 11 : un développeur ne peut pas affecter une tâche.
[Fact]
public async Task AssignAsync_refuse_un_utilisateur_qui_n_est_pas_chef()
{
    using var context = new AppDbContext(_options);
    var chefService = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);

    var created = await chefService.CreateAsync(
        projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

    // Cette fois, l'utilisateur connecté est le développeur.
    var devService = CreateTaskService(context, devId);

    await Assert.ThrowsAsync<ForbiddenException>(
        () => devService.AssignAsync(
            created.Id, new AssignTaskRequest { AssigneeId = devId }));
}

        // TEST 12 : refuse un développeur qui n'est pas membre du projet.
        [Fact]
        public async Task AssignAsync_refuse_un_developpeur_hors_du_projet()
        {
            using var context = new AppDbContext(_options);
            var service = CreateTaskService(context);
            var projectId = await CreateProjectAsync(context);
            var outsiderId = await AddDeveloperAsync(context, projectId, addToProject: false);

            var created = await service.CreateAsync(
                projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.AssignAsync(
                    created.Id, new AssignTaskRequest { AssigneeId = outsiderId }));
        }

        // TEST 13 : refuse d'affecter une tâche déjà affectée.
        [Fact]
        public async Task AssignAsync_refuse_une_tache_deja_affectee()
        {
            using var context = new AppDbContext(_options);
            var service = CreateTaskService(context);
            var projectId = await CreateProjectAsync(context);
            var devId = await AddDeveloperAsync(context, projectId);

            var created = await service.CreateAsync(
                projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

            await service.AssignAsync(
                created.Id, new AssignTaskRequest { AssigneeId = devId });

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.AssignAsync(
                    created.Id, new AssignTaskRequest { AssigneeId = devId }));
        }

        // TEST 14 : refuse d'affecter une tâche archivée.
        [Fact]
        public async Task AssignAsync_refuse_une_tache_archivee()
        {
            using var context = new AppDbContext(_options);
            var service = CreateTaskService(context);
            var projectId = await CreateProjectAsync(context);
            var devId = await AddDeveloperAsync(context, projectId);

            var created = await service.CreateAsync(
                projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

            await service.ArchiveAsync(created.Id);

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.AssignAsync(
                    created.Id, new AssignTaskRequest { AssigneeId = devId }));
        }

        // TEST 15 : refuse une tâche inexistante.
        [Fact]
        public async Task AssignAsync_refuse_une_tache_inexistante()
        {
            using var context = new AppDbContext(_options);
            var service = CreateTaskService(context);

            await Assert.ThrowsAsync<NotFoundException>(
                () => service.AssignAsync(
                    9999, new AssignTaskRequest { AssigneeId = 1 }));
        }
}