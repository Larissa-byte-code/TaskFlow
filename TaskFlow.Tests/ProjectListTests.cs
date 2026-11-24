using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class ProjectListTests : ServiceTestBase
{
    private ProjectService CreateProjectServiceFor(AppDbContext context, int userId)
    {
        return new ProjectService(context, new TestCurrentUser(userId));
    }

    // Crée un projet (par le chef) avec un nom et une date limite facultative.
    private async Task<int> AddProjectAsync(
        AppDbContext context,
        string name,
        DateTime? dueDate = null)
    {
        var project = await CreateProjectServiceFor(context, ChefId).CreateAsync(
            new CreateProjectRequest { Name = name, TeamId = TeamId, DueDate = dueDate });

        return project.Id;
    }

    // Les noms d'une page, dans l'ordre où ils sont renvoyés.
    private static string[] Names(PagedResponse<ProjectResponse> page)
    {
        return page.Items.Select(p => p.Name).ToArray();
    }

    // TEST 1 : les pages couvrent tous les projets, sans doublon ni oubli.
    [Fact]
    public async Task ListAsync_decoupe_en_pages_sans_doublon_ni_oubli()
    {
        using var context = NewContext();

        for (var i = 1; i <= 5; i++)
        {
            await AddProjectAsync(context, $"Projet {i}");
        }

        var service = CreateProjectServiceFor(context, ChefId);

        var page1 = await service.ListAsync(new ProjectListQuery { Page = 1, PageSize = 2 });
        var page2 = await service.ListAsync(new ProjectListQuery { Page = 2, PageSize = 2 });
        var page3 = await service.ListAsync(new ProjectListQuery { Page = 3, PageSize = 2 });

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Single(page3.Items);

        var ids = page1.Items.Concat(page2.Items).Concat(page3.Items)
            .Select(p => p.Id)
            .ToList();

        Assert.Equal(5, ids.Distinct().Count());
    }

    // TEST 2 : les projets archivés sont exclus par défaut, et peuvent être inclus.
    [Fact]
    public async Task ListAsync_exclut_les_projets_archives_sauf_si_on_les_demande()
    {
        using var context = NewContext();

        await AddProjectAsync(context, "Actif");
        var archivedId = await AddProjectAsync(context, "Archive");

        var service = CreateProjectServiceFor(context, ChefId);
        await service.ArchiveAsync(archivedId);

        var byDefault = await service.ListAsync();
        var withArchived = await service.ListAsync(
            new ProjectListQuery { IncludeArchived = true });

        var active = Assert.Single(byDefault.Items);
        Assert.Equal("Actif", active.Name);

        Assert.Equal(2, withArchived.TotalCount);
    }

    // TEST 3 : recherche dans le nom, sans tenir compte des majuscules.
    [Fact]
    public async Task ListAsync_cherche_dans_le_nom()
    {
        using var context = NewContext();

        await AddProjectAsync(context, "Site vitrine");
        await AddProjectAsync(context, "Application mobile");

        var service = CreateProjectServiceFor(context, ChefId);

        var found = await service.ListAsync(new ProjectListQuery { Search = "VITRINE" });
        var none = await service.ListAsync(new ProjectListQuery { Search = "zzz" });

        var project = Assert.Single(found.Items);
        Assert.Equal("Site vitrine", project.Name);

        Assert.Empty(none.Items);
        Assert.Equal(0, none.TotalCount);
    }

    // TEST 4 : tri par nom, dans les deux sens.
    [Fact]
    public async Task ListAsync_trie_par_nom()
    {
        using var context = NewContext();

        await AddProjectAsync(context, "Charlie");
        await AddProjectAsync(context, "Alpha");
        await AddProjectAsync(context, "Bravo");

        var service = CreateProjectServiceFor(context, ChefId);

        var asc = await service.ListAsync(
            new ProjectListQuery { SortBy = "name", Desc = false });
        var desc = await service.ListAsync(
            new ProjectListQuery { SortBy = "name", Desc = true });

        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie" }, Names(asc));
        Assert.Equal(new[] { "Charlie", "Bravo", "Alpha" }, Names(desc));
    }

    // TEST 5 : tri par date limite, les projets sans date limite toujours en dernier.
    [Fact]
    public async Task ListAsync_trie_par_date_limite_avec_les_projets_sans_date_en_dernier()
    {
        using var context = NewContext();

        await AddProjectAsync(context, "Sans echeance");
        await AddProjectAsync(context, "Decembre", new DateTime(2026, 12, 1));
        await AddProjectAsync(context, "Novembre", new DateTime(2026, 11, 20));

        var service = CreateProjectServiceFor(context, ChefId);

        var nearestFirst = await service.ListAsync(
            new ProjectListQuery { SortBy = "dueDate", Desc = false });
        var farthestFirst = await service.ListAsync(
            new ProjectListQuery { SortBy = "dueDate", Desc = true });

        Assert.Equal(
            new[] { "Novembre", "Decembre", "Sans echeance" }, Names(nearestFirst));
        Assert.Equal(
            new[] { "Decembre", "Novembre", "Sans echeance" }, Names(farthestFirst));
    }

    // TEST 6 : tri par date de création (par défaut : les plus récents d'abord).
    [Fact]
    public async Task ListAsync_trie_par_date_de_creation()
    {
        using var context = NewContext();

        // L'ordre de création (Charlie, Alpha, Bravo) diffère de l'ordre alphabétique.
        await AddProjectAsync(context, "Charlie");
        await Task.Delay(20);
        await AddProjectAsync(context, "Alpha");
        await Task.Delay(20);
        await AddProjectAsync(context, "Bravo");

        var service = CreateProjectServiceFor(context, ChefId);

        var byDefault = await service.ListAsync();
        var oldestFirst = await service.ListAsync(
            new ProjectListQuery { SortBy = "createdAt", Desc = false });

        Assert.Equal(new[] { "Bravo", "Alpha", "Charlie" }, Names(byDefault));
        Assert.Equal(new[] { "Charlie", "Alpha", "Bravo" }, Names(oldestFirst));
    }

    // TEST 7 : la recherche ne dévoile jamais un projet dont on n'est pas membre.
    [Fact]
    public async Task ListAsync_la_recherche_reste_limitee_aux_projets_dont_on_est_membre()
    {
        using var context = NewContext();

        var alphaId = await AddProjectAsync(context, "Alpha site");
        await AddProjectAsync(context, "Beta site");

        // Le développeur n'est membre que du projet Alpha.
        var devId = await AddDeveloperAsync(context, alphaId);

        var service = CreateProjectServiceFor(context, devId);

        var withSite = await service.ListAsync(new ProjectListQuery { Search = "site" });
        var withBeta = await service.ListAsync(new ProjectListQuery { Search = "beta" });

        var visible = Assert.Single(withSite.Items);
        Assert.Equal("Alpha site", visible.Name);

        Assert.Empty(withBeta.Items);
    }

    // TEST 8 : un critère de tri inconnu retombe sur l'ordre par défaut, sans erreur.
    [Fact]
    public async Task ListAsync_ignore_un_critere_de_tri_inconnu()
    {
        using var context = NewContext();

        await AddProjectAsync(context, "Charlie");
        await Task.Delay(20);
        await AddProjectAsync(context, "Alpha");

        var service = CreateProjectServiceFor(context, ChefId);

        var unknown = await service.ListAsync(new ProjectListQuery { SortBy = "nimporte" });
        var byDefault = await service.ListAsync();

        Assert.Equal(Names(byDefault), Names(unknown));
    }
}