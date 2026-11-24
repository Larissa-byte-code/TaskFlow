using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class ProjectPermissionTests : ServiceTestBase
{
    private ProjectService CreateProjectServiceFor(AppDbContext context, int userId)
    {
        return new ProjectService(context, new TestCurrentUser(userId));
    }

    // Crée un utilisateur, éventuellement membre de l'équipe avec le rôle donné.
    private async Task<int> CreateUserAsync(
        AppDbContext context,
        string email,
        TeamRole? teamRole = null)
    {
        var user = new User
        {
            Email = email,
            DisplayName = email,
            PasswordHash = "x"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        if (teamRole is not null)
        {
            context.TeamMembers.Add(new TeamMember
            {
                TeamId = TeamId,
                UserId = user.Id,
                Role = teamRole.Value,
                JoinedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        return user.Id;
    }

    private CreateProjectRequest NewProject(string name = "Site vitrine")
    {
        return new CreateProjectRequest { Name = name, TeamId = TeamId };
    }

    // TEST 1 : quelqu'un qui n'est pas dans l'équipe ne peut pas y créer de projet.
    [Fact]
    public async Task CreateAsync_refuse_un_utilisateur_hors_de_l_equipe()
    {
        using var context = NewContext();
        var outsiderId = await CreateUserAsync(context, "externe@test.com");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateProjectServiceFor(context, outsiderId)
                .CreateAsync(NewProject()));
    }

    // TEST 2 : un simple membre de l'équipe ne peut pas créer de projet.
    [Fact]
    public async Task CreateAsync_refuse_un_simple_membre_de_l_equipe()
    {
        using var context = NewContext();
        var memberId = await CreateUserAsync(context, "membre@test.com", TeamRole.Membre);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateProjectServiceFor(context, memberId)
                .CreateAsync(NewProject()));
    }

    // TEST 3 : un non-membre du projet ne peut pas le lire.
    [Fact]
    public async Task GetByIdAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var outsiderId = await CreateUserAsync(context, "externe@test.com");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateProjectServiceFor(context, outsiderId).GetByIdAsync(projectId));
    }

    // TEST 4 : un développeur membre du projet peut le lire.
    [Fact]
    public async Task GetByIdAsync_autorise_un_developpeur_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        var project = await CreateProjectServiceFor(context, devId).GetByIdAsync(projectId);

        Assert.Equal(projectId, project.Id);
    }

    // TEST 5 : la liste ne contient que les projets dont on est membre.
    [Fact]
    public async Task ListAsync_ne_renvoie_que_les_projets_dont_on_est_membre()
    {
        using var context = NewContext();
        var chefService = CreateProjectServiceFor(context, ChefId);

        var projectA = await chefService.CreateAsync(NewProject("Projet A"));
        await chefService.CreateAsync(NewProject("Projet B"));

        // Le développeur n'est ajouté qu'au projet A.
        var devId = await AddDeveloperAsync(context, projectA.Id);
        var outsiderId = await CreateUserAsync(context, "externe@test.com");

       var devList = await CreateProjectServiceFor(context, devId).ListAsync();

        var visible = Assert.Single(devList.Items);
        Assert.Equal(projectA.Id, visible.Id);

        Assert.Empty((await CreateProjectServiceFor(context, outsiderId).ListAsync()).Items);
        Assert.Equal(2, (await chefService.ListAsync()).TotalCount);
    }

    // TEST 6 : un développeur ne peut pas modifier le projet.
    [Fact]
    public async Task UpdateAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateProjectServiceFor(context, devId).UpdateAsync(
                projectId,
                new UpdateProjectRequest { Name = "Nouveau nom" }));
    }

    // TEST 7 : un développeur ne peut pas archiver le projet.
    [Fact]
    public async Task ArchiveAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateProjectServiceFor(context, devId).ArchiveAsync(projectId));
    }
}