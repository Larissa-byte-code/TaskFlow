using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class ProjectServiceTests : ServiceTestBase
{
    private ProjectService CreateService(AppDbContext context)
    {
        return new ProjectService(context, new TestCurrentUser(ChefId));
    }
    // TEST 1 : crée un projet et son chef de projet.
    [Fact]
    public async Task CreateAsync_cree_le_projet_et_renvoie_les_noms()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Site vitrine",
            TeamId = TeamId
        };

        var response = await service.CreateAsync(request);

        Assert.Equal("Site vitrine", response.Name);
        Assert.Equal("Équipe Web", response.TeamName);
        Assert.Equal("Rasoa", response.CreatedByName);
        Assert.False(response.IsArchived);

        var project = await context.Projects
            .Include(p => p.Members)
            .FirstAsync(p => p.Id == response.Id);

        Assert.Single(project.Members);

        var member = project.Members.Single();

        Assert.Equal(ChefId, member.UserId);
        Assert.Equal(ProjectRole.ChefDeProjet, member.Role);
    }

    // TEST 2 : refuse une équipe inexistante.
    [Fact]
    public async Task CreateAsync_refuse_une_equipe_inexistante()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Site vitrine",
            TeamId = 9999
        };

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.CreateAsync(request));
    }

    // TEST 3 : archive correctement un projet.
    [Fact]
    public async Task ArchiveAsync_marque_le_projet_comme_archive()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = TeamId
            });

        await service.ArchiveAsync(created.Id);

        var archived = await service.GetByIdAsync(created.Id);

        Assert.True(archived.IsArchived);
    }

    // TEST 4 : refuse des dates invalides.
    [Fact]
    public async Task CreateAsync_refuse_des_dates_invalides()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var request = new CreateProjectRequest
        {
            Name = "Projet avec dates invalides",
            TeamId = TeamId,
            StartDate = new DateTime(2026, 11, 20),
            DueDate = new DateTime(2026, 11, 10)
        };

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.CreateAsync(request));
    }

    // TEST 5 : lève une exception si le projet est absent.
    [Fact]
    public async Task GetByIdAsync_lance_exception_si_projet_absent()
    {
        using var context = NewContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => service.GetByIdAsync(9999));
    }

    // TEST 6 : la liste ignore les projets archivés.
    [Fact]
    public async Task ListAsync_ne_renvoie_pas_les_projets_archives()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var premier = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Premier",
                TeamId = TeamId
            });

        var second = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Second",
                TeamId = TeamId
            });

        await service.ArchiveAsync(premier.Id);

        var liste = await service.ListAsync();

        var seul = Assert.Single(liste.Items);

        Assert.Equal(second.Id, seul.Id);
        Assert.Equal("Second", seul.Name);
    }

    // TEST 7 : refuse de modifier un projet archivé.
    [Fact]
    public async Task UpdateAsync_refuse_un_projet_archive()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = TeamId
            });

        await service.ArchiveAsync(created.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.UpdateAsync(
                created.Id,
                new UpdateProjectRequest
                {
                    Name = "Nouveau nom"
                }));
    }

    // TEST 8 : refuse un second archivage.
    [Fact]
    public async Task ArchiveAsync_refuse_un_second_archivage()
    {
        using var context = NewContext();
        var service = CreateService(context);

        var created = await service.CreateAsync(
            new CreateProjectRequest
            {
                Name = "Site vitrine",
                TeamId = TeamId
            });

        // Premier archivage : il doit réussir.
        await service.ArchiveAsync(created.Id);

        // Second archivage : il doit lever une exception.
        await Assert.ThrowsAsync<BusinessRuleException>(
            () => service.ArchiveAsync(created.Id));
    }
}
