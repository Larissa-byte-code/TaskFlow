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

        // Rasoa est responsable de l'équipe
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

    private TaskService CreateTaskService(AppDbContext context, int? userId = null)
        {
            return new TaskService(
                context,
                new TestCurrentUser(userId ?? _userId),
                new Notifier(context));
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
    bool addToProject = true,
    string email = "hery@test.com",
    string displayName = "Hery")
        {
            var user = new User
            {
                Email = email,
                DisplayName = displayName,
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
                    // Crée une tâche et l'affecte au développeur (statut Affecte).
            private async Task<int> CreateAssignedTaskAsync(
                TaskService chefService,
                int projectId,
                int devId)
            {
                var created = await chefService.CreateAsync(
                    projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

                await chefService.AssignAsync(
                    created.Id, new AssignTaskRequest { AssigneeId = devId });

                return created.Id;
            }

            // Change le statut d'une tâche.
            private Task<TaskResponse> MoveAsync(
                TaskService service,
                int taskId,
                TaskItemStatus to,
                string? reason = null)
            {
                return service.ChangeStatusAsync(
                    taskId, new ChangeStatusRequest { ToStatus = to, Reason = reason });
            }

            // Amène une tâche affectée jusqu'à Termine.
            private async Task MoveToTermineAsync(TaskService service, int taskId)
            {
                await MoveAsync(service, taskId, TaskItemStatus.PriseEnMain);
                await MoveAsync(service, taskId, TaskItemStatus.TestEnCours);
                await MoveAsync(service, taskId, TaskItemStatus.Termine);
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

        Assert.Equal(2, liste.Items.Count);
        Assert.All(liste.Items, t => Assert.Equal(projetA, t.ProjectId));
        Assert.Equal(seconde.Id, liste.Items[0].Id);
        Assert.Equal(premiere.Id, liste.Items[1].Id);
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
        // TEST 16 : le chef fait avancer la tâche et l'historique est écrit.
[Fact]
public async Task ChangeStatusAsync_le_chef_fait_avancer_la_tache_et_ecrit_l_historique()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    var result = await MoveAsync(service, taskId, TaskItemStatus.PriseEnMain);

    Assert.Equal(TaskItemStatus.PriseEnMain, result.Status);

    var task = await context.TaskItems
        .Include(t => t.History)
        .FirstAsync(t => t.Id == taskId);

    // Une ligne pour l'affectation, une pour ce changement.
    Assert.Equal(2, task.History.Count);

    var last = task.History.OrderBy(h => h.Id).Last();

    Assert.Equal(TaskItemStatus.Affecte, last.FromStatus);
    Assert.Equal(TaskItemStatus.PriseEnMain, last.ToStatus);
    Assert.Equal(_userId, last.ChangedById);
}

// TEST 17 : le développeur désigné peut faire avancer sa tâche.
[Fact]
public async Task ChangeStatusAsync_le_developpeur_designe_peut_faire_avancer_sa_tache()
{
    using var context = new AppDbContext(_options);
    var chefService = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(chefService, projectId, devId);

    var devService = CreateTaskService(context, devId);

    var result = await MoveAsync(devService, taskId, TaskItemStatus.PriseEnMain);

    Assert.Equal(TaskItemStatus.PriseEnMain, result.Status);

    var task = await context.TaskItems
        .Include(t => t.History)
        .FirstAsync(t => t.Id == taskId);

    var last = task.History.OrderBy(h => h.Id).Last();

    Assert.Equal(devId, last.ChangedById);
}

// TEST 18 : un membre qui n'est ni chef ni désigné est refusé.
[Fact]
public async Task ChangeStatusAsync_refuse_un_membre_etranger_a_la_tache()
{
    using var context = new AppDbContext(_options);
    var chefService = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var otherId = await AddDeveloperAsync(
        context, projectId, email: "lala@test.com", displayName: "Lala");
    var taskId = await CreateAssignedTaskAsync(chefService, projectId, devId);

    var otherService = CreateTaskService(context, otherId);

    await Assert.ThrowsAsync<ForbiddenException>(
        () => MoveAsync(otherService, taskId, TaskItemStatus.PriseEnMain));
}

// TEST 19 : refuse une transition qui n'existe pas.
[Fact]
public async Task ChangeStatusAsync_refuse_une_transition_inexistante()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    // Affecte -> Termine saute deux étapes.
    await Assert.ThrowsAsync<BusinessRuleException>(
        () => MoveAsync(service, taskId, TaskItemStatus.Termine));
}

// TEST 20 : seul le chef peut livrer.
[Fact]
public async Task ChangeStatusAsync_reserve_la_livraison_au_chef()
{
    using var context = new AppDbContext(_options);
    var chefService = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(chefService, projectId, devId);

    await MoveToTermineAsync(chefService, taskId);

    var devService = CreateTaskService(context, devId);

    await Assert.ThrowsAsync<ForbiddenException>(
        () => MoveAsync(devService, taskId, TaskItemStatus.Livre));
}

// TEST 21 : le retour d'une tâche terminée exige un motif.
[Fact]
public async Task ChangeStatusAsync_exige_un_motif_pour_le_retour()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    await MoveToTermineAsync(service, taskId);

    await Assert.ThrowsAsync<BusinessRuleException>(
        () => MoveAsync(service, taskId, TaskItemStatus.PriseEnMain));
}

// TEST 22 : le motif du retour est enregistré dans l'historique.
[Fact]
public async Task ChangeStatusAsync_enregistre_le_motif_du_retour()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    await MoveToTermineAsync(service, taskId);

    await MoveAsync(
        service, taskId, TaskItemStatus.PriseEnMain,
        "Le bouton est mal aligné");

    var task = await context.TaskItems
        .Include(t => t.History)
        .FirstAsync(t => t.Id == taskId);

    var last = task.History.OrderBy(h => h.Id).Last();

    Assert.Equal(TaskItemStatus.Termine, last.FromStatus);
    Assert.Equal(TaskItemStatus.PriseEnMain, last.ToStatus);
    Assert.Equal("Le bouton est mal aligné", last.Reason);
}

// TEST 23 : une tâche livrée est figée.
[Fact]
public async Task ChangeStatusAsync_refuse_de_modifier_une_tache_livree()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    await MoveToTermineAsync(service, taskId);
    await MoveAsync(service, taskId, TaskItemStatus.Livre);

    await Assert.ThrowsAsync<BusinessRuleException>(
        () => MoveAsync(
            service, taskId, TaskItemStatus.PriseEnMain, "Test"));
}
// TEST 24 : l'historique est dans l'ordre et contient le motif.
[Fact]
public async Task GetHistoryAsync_renvoie_l_historique_dans_l_ordre_avec_le_motif()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(service, projectId, devId);

    await MoveToTermineAsync(service, taskId);
    await MoveAsync(
        service, taskId, TaskItemStatus.PriseEnMain,
        "Le bouton est mal aligné");

    var history = await service.GetHistoryAsync(taskId);

    // Affectation + 3 avancées + 1 retour.
    Assert.Equal(5, history.Count);

    Assert.Equal(TaskItemStatus.Nouvelle, history[0].FromStatus);
    Assert.Equal(TaskItemStatus.Affecte, history[0].ToStatus);
    Assert.Equal("Rasoa", history[0].ChangedByName);

    var last = history[^1];

    Assert.Equal(TaskItemStatus.Termine, last.FromStatus);
    Assert.Equal(TaskItemStatus.PriseEnMain, last.ToStatus);
    Assert.Equal("Le bouton est mal aligné", last.Reason);
}

// TEST 25 : un utilisateur hors du projet ne peut pas lire l'historique.
[Fact]
public async Task GetHistoryAsync_refuse_un_utilisateur_hors_du_projet()
{
    using var context = new AppDbContext(_options);
    var chefService = CreateTaskService(context);
    var projectId = await CreateProjectAsync(context);
    var devId = await AddDeveloperAsync(context, projectId);
    var taskId = await CreateAssignedTaskAsync(chefService, projectId, devId);

    var outsiderId = await AddDeveloperAsync(
        context, projectId, addToProject: false,
        email: "externe@test.com", displayName: "Externe");

    var outsiderService = CreateTaskService(context, outsiderId);

    await Assert.ThrowsAsync<ForbiddenException>(
        () => outsiderService.GetHistoryAsync(taskId));
}

// TEST 26 : refuse une tâche inexistante.
[Fact]
public async Task GetHistoryAsync_refuse_une_tache_inexistante()
{
    using var context = new AppDbContext(_options);
    var service = CreateTaskService(context);

    await Assert.ThrowsAsync<NotFoundException>(
        () => service.GetHistoryAsync(9999));
}
}