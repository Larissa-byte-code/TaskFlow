using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using Xunit;

namespace TaskFlow.Tests;

public class TaskFilterTests : ServiceTestBase
{
    // Crée une tâche avec un titre et une priorité, et renvoie son identifiant.
    private async Task<int> AddTaskAsync(
        AppDbContext context,
        int projectId,
        string title,
        TaskPriority priority = TaskPriority.Moyenne)
    {
        var created = await CreateTaskService(context).CreateAsync(
            projectId,
            new CreateTaskRequest { Title = title, Priority = priority });

        return created.Id;
    }

    // TEST 1 : filtre par statut.
    [Fact]
    public async Task ListByProjectAsync_filtre_par_statut()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        var assignedId = await AddTaskAsync(context, projectId, "Affectée");
        await AddTaskAsync(context, projectId, "Nouvelle 1");
        await AddTaskAsync(context, projectId, "Nouvelle 2");

        await CreateTaskService(context).AssignAsync(
            assignedId, new AssignTaskRequest { AssigneeId = devId });

        var service = CreateTaskService(context);

        var affectees = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Status = TaskItemStatus.Affecte });
        var nouvelles = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Status = TaskItemStatus.Nouvelle });

        var affectee = Assert.Single(affectees.Items);
        Assert.Equal("Affectée", affectee.Title);
        Assert.Equal(2, nouvelles.TotalCount);
    }

    // TEST 2 : filtre par priorité.
    [Fact]
    public async Task ListByProjectAsync_filtre_par_priorite()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "A", TaskPriority.Faible);
        await AddTaskAsync(context, projectId, "B", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "C", TaskPriority.Critique);

        var result = await CreateTaskService(context).ListByProjectAsync(
            projectId, new TaskListQuery { Priority = TaskPriority.Critique });

        Assert.Equal(2, result.TotalCount);
        Assert.All(result.Items, t => Assert.Equal(TaskPriority.Critique, t.Priority));
    }

    // TEST 3 : recherche dans le titre, sans tenir compte des majuscules.
    [Fact]
    public async Task ListByProjectAsync_cherche_dans_le_titre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Préparer la maquette");
        await AddTaskAsync(context, projectId, "Rédiger les textes");

        var service = CreateTaskService(context);

        var found = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Search = "MAQUETTE" });
        var none = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Search = "introuvable" });

        var task = Assert.Single(found.Items);
        Assert.Equal("Préparer la maquette", task.Title);

        Assert.Empty(none.Items);
        Assert.Equal(0, none.TotalCount);
    }

    // TEST 4 : « mes tâches » ne renvoie que celles qui me sont affectées.
    [Fact]
    public async Task ListByProjectAsync_filtre_mes_taches()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        var mine = await AddTaskAsync(context, projectId, "Pour Hery");
        await AddTaskAsync(context, projectId, "Pour personne");

        await CreateTaskService(context).AssignAsync(
            mine, new AssignTaskRequest { AssigneeId = devId });

        var devTasks = await CreateTaskService(context, devId).ListByProjectAsync(
            projectId, new TaskListQuery { Mine = true });

        var chefTasks = await CreateTaskService(context).ListByProjectAsync(
            projectId, new TaskListQuery { Mine = true });

        var task = Assert.Single(devTasks.Items);
        Assert.Equal(devId, task.AssigneeId);
        Assert.Empty(chefTasks.Items);
    }

    // TEST 5 : filtre par personne affectée.
    [Fact]
    public async Task ListByProjectAsync_filtre_par_personne_affectee()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var heryId = await AddDeveloperAsync(context, projectId);
        var lalaId = await AddDeveloperAsync(
            context, projectId, email: "lala@test.com", displayName: "Lala");

        var forHery = await AddTaskAsync(context, projectId, "Pour Hery");
        var forLala = await AddTaskAsync(context, projectId, "Pour Lala");

        var chef = CreateTaskService(context);
        await chef.AssignAsync(forHery, new AssignTaskRequest { AssigneeId = heryId });
        await chef.AssignAsync(forLala, new AssignTaskRequest { AssigneeId = lalaId });

        var result = await chef.ListByProjectAsync(
            projectId, new TaskListQuery { AssigneeId = heryId });

        var task = Assert.Single(result.Items);
        Assert.Equal("Pour Hery", task.Title);
    }

    // TEST 6 : « mes tâches » l'emporte sur le filtre par personne.
    [Fact]
    public async Task ListByProjectAsync_mes_taches_l_emporte_sur_la_personne_affectee()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var heryId = await AddDeveloperAsync(context, projectId);
        var lalaId = await AddDeveloperAsync(
            context, projectId, email: "lala@test.com", displayName: "Lala");

        var forHery = await AddTaskAsync(context, projectId, "Pour Hery");
        var forLala = await AddTaskAsync(context, projectId, "Pour Lala");

        var chef = CreateTaskService(context);
        await chef.AssignAsync(forHery, new AssignTaskRequest { AssigneeId = heryId });
        await chef.AssignAsync(forLala, new AssignTaskRequest { AssigneeId = lalaId });

        // Hery demande ses tâches ET celles de Lala : « mes tâches » gagne.
        var result = await CreateTaskService(context, heryId).ListByProjectAsync(
            projectId, new TaskListQuery { Mine = true, AssigneeId = lalaId });

        var task = Assert.Single(result.Items);
        Assert.Equal("Pour Hery", task.Title);
    }

    // TEST 7 : les tâches archivées sont incluses par défaut, et peuvent être exclues.
    [Fact]
    public async Task ListByProjectAsync_peut_exclure_les_taches_archivees()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Active");
        var archivedId = await AddTaskAsync(context, projectId, "Archivée");

        await CreateTaskService(context).ArchiveAsync(archivedId);

        var service = CreateTaskService(context);

        var all = await service.ListByProjectAsync(projectId, new TaskListQuery());
        var activeOnly = await service.ListByProjectAsync(
            projectId, new TaskListQuery { IncludeArchived = false });

        Assert.Equal(2, all.TotalCount);
        Assert.Equal(1, activeOnly.TotalCount);
        Assert.False(activeOnly.Items.Single().IsArchived);
    }

    // TEST 8 : les filtres se combinent (ils doivent tous être respectés).
    [Fact]
    public async Task ListByProjectAsync_combine_plusieurs_filtres()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Maquette A", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "Maquette B", TaskPriority.Faible);
        await AddTaskAsync(context, projectId, "Textes", TaskPriority.Critique);

        var result = await CreateTaskService(context).ListByProjectAsync(
            projectId,
            new TaskListQuery { Priority = TaskPriority.Critique, Search = "maquette" });

        var task = Assert.Single(result.Items);
        Assert.Equal("Maquette A", task.Title);
    }

    // TEST 9 : le total et la pagination portent sur les tâches filtrées.
    [Fact]
    public async Task ListByProjectAsync_pagine_les_resultats_filtres()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        for (var i = 1; i <= 5; i++)
        {
            await AddTaskAsync(context, projectId, $"Critique {i}", TaskPriority.Critique);
        }

        await AddTaskAsync(context, projectId, "Faible 1", TaskPriority.Faible);
        await AddTaskAsync(context, projectId, "Faible 2", TaskPriority.Faible);

        var result = await CreateTaskService(context).ListByProjectAsync(
            projectId,
            new TaskListQuery { Priority = TaskPriority.Critique, Page = 3, PageSize = 2 });

        // 5 tâches critiques sur 7 au total : 3 pages de 2, et la dernière n'en a qu'une.
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.Single(result.Items);
    }

    // TEST 10 : les filtres ne contournent pas les droits d'accès.
    [Fact]
    public async Task ListByProjectAsync_refuse_un_non_membre_meme_avec_un_filtre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        var outsider = new User
        {
            Email = "externe@test.com",
            DisplayName = "Externe",
            PasswordHash = "x"
        };

        context.Users.Add(outsider);
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTaskService(context, outsider.Id).ListByProjectAsync(
                projectId,
                new TaskListQuery { Status = TaskItemStatus.Nouvelle }));
    }
}