using TaskFlow.DTOs;
using Xunit;

namespace TaskFlow.Tests;

public class TaskPaginationTests : ServiceTestBase
{
    // TEST 1 : les pages couvrent toutes les tâches, sans doublon ni oubli.
    [Fact]
    public async Task ListByProjectAsync_decoupe_en_pages_sans_doublon_ni_oubli()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        for (var i = 1; i <= 5; i++)
        {
            await CreateTaskAsync(context, projectId, $"Tâche {i}");
        }

        var service = CreateTaskService(context);

        var page1 = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Page = 1, PageSize = 2 });
        var page2 = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Page = 2, PageSize = 2 });
        var page3 = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Page = 3, PageSize = 2 });

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Single(page3.Items);

        var ids = page1.Items
            .Concat(page2.Items)
            .Concat(page3.Items)
            .Select(t => t.Id)
            .ToList();

        // Cinq identifiants différents : aucune tâche répétée, aucune oubliée.
        Assert.Equal(5, ids.Distinct().Count());
    }

    // TEST 2 : une page au-delà de la fin est vide, mais le total reste exact.
    [Fact]
    public async Task ListByProjectAsync_renvoie_une_page_vide_au_dela_de_la_fin()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        for (var i = 1; i <= 3; i++)
        {
            await CreateTaskAsync(context, projectId, $"Tâche {i}");
        }

        var beyond = await CreateTaskService(context).ListByProjectAsync(
            projectId, new TaskListQuery { Page = 4, PageSize = 2 });

        Assert.Empty(beyond.Items);
        Assert.Equal(3, beyond.TotalCount);
        Assert.Equal(2, beyond.TotalPages);
        Assert.Equal(4, beyond.Page);
    }

    // TEST 3 : les valeurs aberrantes de page sont corrigées.
    [Fact]
    public void PageQuery_corrige_les_valeurs_aberrantes()
    {
        var byDefault = new PageQuery();
        var zero = new PageQuery { Page = 0, PageSize = 0 };
        var negative = new PageQuery { Page = -3, PageSize = -5 };
        var tooBig = new PageQuery { Page = 2, PageSize = 1000 };
        var normal = new PageQuery { Page = 3, PageSize = 10 };

        Assert.Equal(1, byDefault.Page);
        Assert.Equal(20, byDefault.PageSize);

        Assert.Equal(1, zero.Page);
        Assert.Equal(20, zero.PageSize);

        Assert.Equal(1, negative.Page);
        Assert.Equal(20, negative.PageSize);

        Assert.Equal(2, tooBig.Page);
        Assert.Equal(50, tooBig.PageSize);

        Assert.Equal(3, normal.Page);
        Assert.Equal(10, normal.PageSize);
    }

    // TEST 4 : sans paramètres, on obtient la page 1 avec 20 tâches.
    [Fact]
    public async Task ListByProjectAsync_sert_20_taches_par_defaut()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        for (var i = 1; i <= 25; i++)
        {
            await CreateTaskAsync(context, projectId, $"Tâche {i}");
        }

        var result = await CreateTaskService(context).ListByProjectAsync(projectId);

        Assert.Equal(1, result.Page);
        Assert.Equal(20, result.PageSize);
        Assert.Equal(20, result.Items.Count);
        Assert.Equal(25, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
    }

    // TEST 5 : la première page contient les tâches les plus récentes.
    [Fact]
    public async Task ListByProjectAsync_met_les_plus_recentes_en_premiere_page()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await CreateTaskAsync(context, projectId, "Tâche 1");
        await Task.Delay(20);
        await CreateTaskAsync(context, projectId, "Tâche 2");
        await Task.Delay(20);
        await CreateTaskAsync(context, projectId, "Tâche 3");

        var service = CreateTaskService(context);

        var page1 = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Page = 1, PageSize = 2 });
        var page2 = await service.ListByProjectAsync(
            projectId, new TaskListQuery { Page = 2, PageSize = 2 });

        Assert.Equal(
            new[] { "Tâche 3", "Tâche 2" },
            page1.Items.Select(t => t.Title).ToArray());

        Assert.Equal(
            new[] { "Tâche 1" },
            page2.Items.Select(t => t.Title).ToArray());
    }

    // TEST 6 : un projet sans tâche renvoie une page vide, pas une erreur.
    [Fact]
    public async Task ListByProjectAsync_renvoie_une_page_vide_pour_un_projet_sans_tache()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        var result = await CreateTaskService(context).ListByProjectAsync(projectId);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }
}