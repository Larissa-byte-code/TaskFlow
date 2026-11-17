using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using Xunit;

namespace TaskFlow.Tests;

public class TaskSortTests : ServiceTestBase
{
    // Crée une tâche avec un titre, une priorité et une échéance facultative.
    private async Task<int> AddTaskAsync(
        AppDbContext context,
        int projectId,
        string title,
        TaskPriority priority = TaskPriority.Moyenne,
        DateTime? dueDate = null)
    {
        var created = await CreateTaskService(context).CreateAsync(
            projectId,
            new CreateTaskRequest { Title = title, Priority = priority, DueDate = dueDate });

        return created.Id;
    }

    // Les titres d'une page, dans l'ordre où ils sont renvoyés.
    private static string[] Titles(PagedResponse<TaskResponse> page)
    {
        return page.Items.Select(t => t.Title).ToArray();
    }

    // TEST 1 : tri par date de création, dans les deux sens.
    [Fact]
    public async Task ListByProjectAsync_trie_par_date_de_creation()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        // L'ordre de création (Charlie, Alpha, Bravo) diffère de l'ordre alphabétique.
        await AddTaskAsync(context, projectId, "Charlie");
        await Task.Delay(20);
        await AddTaskAsync(context, projectId, "Alpha");
        await Task.Delay(20);
        await AddTaskAsync(context, projectId, "Bravo");

        var service = CreateTaskService(context);

        var byDefault = await service.ListByProjectAsync(projectId);
        var oldestFirst = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "createdAt", Desc = false });

        Assert.Equal(new[] { "Bravo", "Alpha", "Charlie" }, Titles(byDefault));
        Assert.Equal(new[] { "Charlie", "Alpha", "Bravo" }, Titles(oldestFirst));
    }

    // TEST 2 : tri par priorité, dans les deux sens.
    [Fact]
    public async Task ListByProjectAsync_trie_par_priorite()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Moyenne", TaskPriority.Moyenne);
        await AddTaskAsync(context, projectId, "Critique", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "Faible", TaskPriority.Faible);
        await AddTaskAsync(context, projectId, "Haute", TaskPriority.Haute);

        var service = CreateTaskService(context);

        var desc = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "priority", Desc = true });
        var asc = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "priority", Desc = false });

        Assert.Equal(
            new[] { "Critique", "Haute", "Moyenne", "Faible" }, Titles(desc));
        Assert.Equal(
            new[] { "Faible", "Moyenne", "Haute", "Critique" }, Titles(asc));
    }

    // TEST 3 : tri alphabétique du titre, dans les deux sens.
    [Fact]
    public async Task ListByProjectAsync_trie_par_titre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Charlie");
        await AddTaskAsync(context, projectId, "Alpha");
        await AddTaskAsync(context, projectId, "Bravo");

        var service = CreateTaskService(context);

        var asc = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "title", Desc = false });
        var desc = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "title", Desc = true });

        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie" }, Titles(asc));
        Assert.Equal(new[] { "Charlie", "Bravo", "Alpha" }, Titles(desc));
    }

    // TEST 4 : tri par échéance, les tâches sans échéance toujours en dernier.
    [Fact]
    public async Task ListByProjectAsync_trie_par_echeance_avec_les_taches_sans_echeance_en_dernier()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Sans echeance");
        await AddTaskAsync(context, projectId, "Decembre", dueDate: new DateTime(2026, 12, 1));
        await AddTaskAsync(context, projectId, "Novembre", dueDate: new DateTime(2026, 11, 20));
        await AddTaskAsync(context, projectId, "Janvier", dueDate: new DateTime(2027, 1, 15));

        var service = CreateTaskService(context);

        var nearestFirst = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "dueDate", Desc = false });
        var farthestFirst = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "dueDate", Desc = true });

        Assert.Equal(
            new[] { "Novembre", "Decembre", "Janvier", "Sans echeance" },
            Titles(nearestFirst));

        Assert.Equal(
            new[] { "Janvier", "Decembre", "Novembre", "Sans echeance" },
            Titles(farthestFirst));
    }

    // TEST 5 : un critère inconnu retombe sur la date de création, sans erreur.
    [Fact]
    public async Task ListByProjectAsync_ignore_un_critere_de_tri_inconnu()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Charlie");
        await Task.Delay(20);
        await AddTaskAsync(context, projectId, "Alpha");
        await Task.Delay(20);
        await AddTaskAsync(context, projectId, "Bravo");

        var service = CreateTaskService(context);

        var unknown = await service.ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "nimporte" });
        var byDefault = await service.ListByProjectAsync(projectId);

        Assert.Equal(Titles(byDefault), Titles(unknown));
    }

    // TEST 6 : le nom du critère ne tient pas compte des majuscules.
    [Fact]
    public async Task ListByProjectAsync_accepte_le_critere_quelle_que_soit_la_casse()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Faible", TaskPriority.Faible);
        await AddTaskAsync(context, projectId, "Critique", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "Moyenne", TaskPriority.Moyenne);

        var result = await CreateTaskService(context).ListByProjectAsync(
            projectId, new TaskListQuery { SortBy = "PRIORITY", Desc = true });

        Assert.Equal(new[] { "Critique", "Moyenne", "Faible" }, Titles(result));
    }

    // TEST 7 : le tri reste stable d'une page à l'autre, même à valeurs égales.
    [Fact]
    public async Task ListByProjectAsync_garde_un_ordre_stable_entre_les_pages()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        // Cinq tâches de même priorité : seul l'identifiant peut les départager.
        for (var i = 1; i <= 5; i++)
        {
            await AddTaskAsync(context, projectId, $"Tache {i}", TaskPriority.Moyenne);
        }

        var service = CreateTaskService(context);

        TaskListQuery PageOf(int page) =>
            new() { SortBy = "priority", Page = page, PageSize = 2 };

        var page1 = await service.ListByProjectAsync(projectId, PageOf(1));
        var page2 = await service.ListByProjectAsync(projectId, PageOf(2));
        var page3 = await service.ListByProjectAsync(projectId, PageOf(3));
        var page1Again = await service.ListByProjectAsync(projectId, PageOf(1));

        var ids = page1.Items.Concat(page2.Items).Concat(page3.Items)
            .Select(t => t.Id)
            .ToList();

        // Cinq identifiants distincts : aucune tâche répétée, aucune oubliée.
        Assert.Equal(5, ids.Distinct().Count());

        // Redemander la même page donne exactement le même résultat.
        Assert.Equal(
            page1.Items.Select(t => t.Id).ToArray(),
            page1Again.Items.Select(t => t.Id).ToArray());
    }

    // TEST 8 : le tri se combine avec un filtre.
    [Fact]
    public async Task ListByProjectAsync_trie_les_resultats_filtres()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await AddTaskAsync(context, projectId, "Bravo", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "Alpha", TaskPriority.Critique);
        await AddTaskAsync(context, projectId, "Charlie", TaskPriority.Faible);

        var result = await CreateTaskService(context).ListByProjectAsync(
            projectId,
            new TaskListQuery
            {
                Priority = TaskPriority.Critique,
                SortBy = "title",
                Desc = false
            });

        Assert.Equal(new[] { "Alpha", "Bravo" }, Titles(result));
        Assert.Equal(2, result.TotalCount);
    }
}