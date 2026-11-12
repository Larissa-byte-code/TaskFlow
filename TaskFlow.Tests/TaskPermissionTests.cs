using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using Xunit;

namespace TaskFlow.Tests;

public class TaskPermissionTests : ServiceTestBase
{
    // Crée un utilisateur qui n'appartient à aucun projet.
    private async Task<int> CreateOutsiderAsync(AppDbContext context)
    {
        var user = new User
        {
            Email = "externe@test.com",
            DisplayName = "Externe",
            PasswordHash = "x"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user.Id;
    }

    // TEST 1 : un développeur ne peut pas créer de tâche.
    [Fact]
    public async Task CreateAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, devId).CreateAsync(
                projectId,
                new CreateTaskRequest { Title = "Tâche interdite" }));
    }

    // TEST 2 : quelqu'un qui n'est pas dans le projet ne peut pas créer de tâche.
    [Fact]
    public async Task CreateAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var outsiderId = await CreateOutsiderAsync(context);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, outsiderId).CreateAsync(
                projectId,
                new CreateTaskRequest { Title = "Tâche interdite" }));
    }

    // TEST 3 : même le développeur désigné ne peut pas modifier sa tâche.
    [Fact]
    public async Task UpdateAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, devId).UpdateAsync(
                taskId,
                new UpdateTaskRequest
                {
                    Title = "Titre modifié",
                    Priority = TaskPriority.Faible
                }));
    }

    // TEST 4 : un développeur ne peut pas archiver une tâche.
    [Fact]
    public async Task ArchiveAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, devId).ArchiveAsync(taskId));
    }

    // TEST 5 : un non-membre ne peut pas lire une tâche.
    [Fact]
    public async Task GetByIdAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);
        var outsiderId = await CreateOutsiderAsync(context);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, outsiderId).GetByIdAsync(taskId));
    }

    // TEST 6 : un membre du projet peut lire une tâche, même si elle n'est pas la sienne.
    [Fact]
    public async Task GetByIdAsync_autorise_un_membre_du_projet()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var otherDevId = await AddDeveloperAsync(
            context, projectId, email: "lala@test.com", displayName: "Lala");
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        var task = await CreateTaskService(context, otherDevId).GetByIdAsync(taskId);

        Assert.Equal(taskId, task.Id);
    }

    // TEST 7 : un non-membre ne peut pas lister les tâches d'un projet.
    [Fact]
    public async Task ListByProjectAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var outsiderId = await CreateOutsiderAsync(context);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, outsiderId).ListByProjectAsync(projectId));
    }

    // TEST 8 : un membre du projet peut lister ses tâches.
    [Fact]
    public async Task ListByProjectAsync_autorise_un_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateAssignedTaskAsync(context, projectId, devId);

        var tasks = await CreateTaskService(context, devId).ListByProjectAsync(projectId);

        Assert.Single(tasks.Items);
    }
}