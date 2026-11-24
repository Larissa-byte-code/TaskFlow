using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Services;

namespace TaskFlow.Tests;

// Classe de base commune aux tests de services.
// Chaque test reçoit sa propre base SQLite en mémoire, avec un chef (Rasoa) et une équipe.
public abstract class ServiceTestBase : IDisposable
{
    private readonly SqliteConnection _connection;

    protected readonly DbContextOptions<AppDbContext> Options;
    protected readonly int ChefId;
    protected readonly int TeamId;

    protected ServiceTestBase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        Options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new AppDbContext(Options);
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

        ChefId = user.Id;
        TeamId = team.Id;
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    // ---------- SERVICES ----------

    protected AppDbContext NewContext()
    {
        return new AppDbContext(Options);
    }

    protected TaskService CreateTaskService(AppDbContext context, int? userId = null)
    {
        return new TaskService(
            context,
            new TestCurrentUser(userId ?? ChefId),
            new Notifier(context));
    }

    protected CommentService CreateCommentService(AppDbContext context, int? userId = null)
    {
        return new CommentService(
            context,
            new TestCurrentUser(userId ?? ChefId),
            new Notifier(context));
    }

    protected NotificationService CreateNotificationService(AppDbContext context, int userId)
    {
        return new NotificationService(context, new TestCurrentUser(userId));
    }

    protected ProjectService CreateProjectService(AppDbContext context)
    {
        return new ProjectService(context, new TestCurrentUser(ChefId));
    }

    // ---------- DONNÉES DE TEST ----------

    protected async Task<int> CreateProjectAsync(
        AppDbContext context,
        string name = "Site vitrine")
    {
        var project = await CreateProjectService(context).CreateAsync(
            new CreateProjectRequest
            {
                Name = name,
                TeamId = TeamId
            });

        return project.Id;
    }

    // Crée un développeur et l'ajoute au projet.
    protected async Task<int> AddDeveloperAsync(
        AppDbContext context,
        int projectId,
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

        context.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = projectId,
            UserId = user.Id,
            Role = ProjectRole.Developpeur,
            JoinedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        return user.Id;
    }

    protected async Task<int> CreateTaskAsync(
        AppDbContext context,
        int projectId,
        string title = "Préparer la maquette")
    {
        var created = await CreateTaskService(context).CreateAsync(
            projectId, new CreateTaskRequest { Title = title });

        return created.Id;
    }

    // Crée une tâche et l'affecte au développeur (par le chef).
    protected async Task<int> CreateAssignedTaskAsync(
        AppDbContext context,
        int projectId,
        int devId,
        string title = "Préparer la maquette")
    {
        var taskId = await CreateTaskAsync(context, projectId, title);

        await CreateTaskService(context).AssignAsync(
            taskId, new AssignTaskRequest { AssigneeId = devId });

        return taskId;
    }

    protected Task<TaskResponse> MoveAsync(
        TaskService service,
        int taskId,
        TaskItemStatus to,
        string? reason = null)
    {
        return service.ChangeStatusAsync(
            taskId, new ChangeStatusRequest { ToStatus = to, Reason = reason });
    }

    // Vide la table des notifications : le test repart de zéro après sa préparation.
    protected async Task ClearNotificationsAsync(AppDbContext context)
    {
        await context.Notifications.ExecuteDeleteAsync();
    }

    // Relit les notifications d'une personne avec un contexte neuf :
    // on vérifie ce qui est vraiment en base, pas ce que le contexte du test a en mémoire.
    protected async Task<List<Notification>> GetNotificationsAsync(int userId)
    {
        using var context = NewContext();

        return await context.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientId == userId)
            .OrderBy(n => n.Id)
            .ToListAsync();
    }
}