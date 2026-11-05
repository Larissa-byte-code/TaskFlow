using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class CommentServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly int _userId;
    private readonly int _teamId;

    public CommentServiceTests()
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

    // ---------- AIDES ----------

    private CommentService CreateCommentService(AppDbContext context, int? userId = null)
        {
            return new CommentService(
                context,
                new TestCurrentUser(userId ?? _userId),
                new Notifier(context));
        }

        private TaskService CreateTaskService(AppDbContext context)
        {
            return new TaskService(
                context,
                new TestCurrentUser(_userId),
                new Notifier(context));
        }

    private ProjectService CreateProjectService(AppDbContext context)
    {
        return new ProjectService(context, new TestCurrentUser(_userId));
    }

    private async Task<int> CreateProjectAsync(AppDbContext context)
    {
        var project = await CreateProjectService(context).CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = _teamId
            });

        return project.Id;
    }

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

    // Crée une tâche et l'affecte au développeur.
    private async Task<int> CreateAssignedTaskAsync(
        AppDbContext context,
        int projectId,
        int devId)
    {
        var taskService = CreateTaskService(context);

        var created = await taskService.CreateAsync(
            projectId, new CreateTaskRequest { Title = "Préparer la maquette" });

        await taskService.AssignAsync(
            created.Id, new AssignTaskRequest { AssigneeId = devId });

        return created.Id;
    }

    // ---------- TESTS : AddAsync ----------

    // TEST 1 : le chef lance un commentaire.
    [Fact]
    public async Task AddAsync_le_chef_lance_un_commentaire()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var service = CreateCommentService(context);

        var response = await service.AddAsync(
            taskId,
            new CreateCommentRequest { Content = "  Pense au bleu de la charte.  " });

        Assert.Equal(taskId, response.TaskId);
        Assert.Null(response.ParentCommentId);
        Assert.Equal("Pense au bleu de la charte.", response.Content);
        Assert.Equal(_userId, response.AuthorId);
        Assert.Equal("Rasoa", response.AuthorName);
    }

    // TEST 2 : un développeur ne peut pas lancer un commentaire.
    [Fact]
    public async Task AddAsync_refuse_qu_un_developpeur_lance_un_commentaire()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var devService = CreateCommentService(context, devId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => devService.AddAsync(
                taskId,
                new CreateCommentRequest { Content = "Je lance un sujet." }));
    }

    // TEST 3 : le développeur désigné peut répondre.
    [Fact]
    public async Task AddAsync_le_developpeur_designe_peut_repondre()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        var first = await CreateCommentService(context).AddAsync(
            taskId,
            new CreateCommentRequest { Content = "Utilise le bleu de la charte." });

        var reply = await CreateCommentService(context, devId).AddAsync(
            taskId,
            new CreateCommentRequest
            {
                Content = "Quel bleu exactement ?",
                ParentCommentId = first.Id
            });

        Assert.Equal(first.Id, reply.ParentCommentId);
        Assert.Equal(devId, reply.AuthorId);
        Assert.Equal("Hery", reply.AuthorName);
    }

    // TEST 4 : un membre étranger à la tâche est refusé, même pour répondre.
    [Fact]
    public async Task AddAsync_refuse_un_membre_etranger_a_la_tache()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var otherId = await AddDeveloperAsync(
            context, projectId, email: "lala@test.com", displayName: "Lala");
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        var first = await CreateCommentService(context).AddAsync(
            taskId,
            new CreateCommentRequest { Content = "Utilise le bleu de la charte." });

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateCommentService(context, otherId).AddAsync(
                taskId,
                new CreateCommentRequest
                {
                    Content = "Je me mêle de la discussion.",
                    ParentCommentId = first.Id
                }));
    }

    // TEST 5 : on ne peut pas répondre à un commentaire d'une autre tâche.
    [Fact]
    public async Task AddAsync_refuse_un_commentaire_parent_d_une_autre_tache()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskA = await CreateAssignedTaskAsync(context, projectId, devId);
        var taskB = await CreateAssignedTaskAsync(context, projectId, devId);
        var service = CreateCommentService(context);

        var commentOnA = await service.AddAsync(
            taskA,
            new CreateCommentRequest { Content = "Commentaire sur la tâche A." });

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.AddAsync(
                taskB,
                new CreateCommentRequest
                {
                    Content = "Réponse mal placée.",
                    ParentCommentId = commentOnA.Id
                }));
    }

    // TEST 6 : on ne commente pas une tâche archivée.
    [Fact]
    public async Task AddAsync_refuse_une_tache_archivee()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        await CreateTaskService(context).ArchiveAsync(taskId);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateCommentService(context).AddAsync(
                taskId,
                new CreateCommentRequest { Content = "Trop tard." }));
    }

    // TEST 7 : refuse une tâche inexistante.
    [Fact]
    public async Task AddAsync_refuse_une_tache_inexistante()
    {
        using var context = new AppDbContext(_options);
        var service = CreateCommentService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.AddAsync(
                9999,
                new CreateCommentRequest { Content = "Test" }));
    }

    // ---------- TESTS : ListByTaskAsync ----------

    // TEST 8 : la liste est dans l'ordre et ne contient que les commentaires de la tâche.
    [Fact]
    public async Task ListByTaskAsync_renvoie_les_commentaires_de_la_tache_dans_l_ordre()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskA = await CreateAssignedTaskAsync(context, projectId, devId);
        var taskB = await CreateAssignedTaskAsync(context, projectId, devId);
        var chef = CreateCommentService(context);

        var first = await chef.AddAsync(
            taskA, new CreateCommentRequest { Content = "Premier." });

        var reply = await CreateCommentService(context, devId).AddAsync(
            taskA,
            new CreateCommentRequest
            {
                Content = "Réponse.",
                ParentCommentId = first.Id
            });

        // Un commentaire sur une autre tâche, qui ne doit pas apparaître.
        await chef.AddAsync(
            taskB, new CreateCommentRequest { Content = "Autre tâche." });

        var list = await chef.ListByTaskAsync(taskA);

        Assert.Equal(2, list.Count);
        Assert.All(list, c => Assert.Equal(taskA, c.TaskId));
        Assert.Equal(first.Id, list[0].Id);
        Assert.Equal(reply.Id, list[1].Id);
        Assert.Equal(first.Id, list[1].ParentCommentId);
    }

    // TEST 9 : un utilisateur hors du projet ne peut pas lire.
    [Fact]
    public async Task ListByTaskAsync_refuse_un_utilisateur_hors_du_projet()
    {
        using var context = new AppDbContext(_options);
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var outsiderId = await AddDeveloperAsync(
            context, projectId, addToProject: false,
            email: "externe@test.com", displayName: "Externe");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateCommentService(context, outsiderId).ListByTaskAsync(taskId));
    }

    // TEST 10 : refuse une tâche inexistante.
    [Fact]
    public async Task ListByTaskAsync_refuse_une_tache_inexistante()
    {
        using var context = new AppDbContext(_options);
        var service = CreateCommentService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.ListByTaskAsync(9999));
    }
}