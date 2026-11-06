using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class ProjectMemberTests : ServiceTestBase
{
    private ProjectMemberService CreateMemberService(AppDbContext context, int? userId = null)
    {
        return new ProjectMemberService(context, new TestCurrentUser(userId ?? ChefId));
    }

    // Crée un utilisateur, éventuellement simple membre de l'équipe de test.
    private async Task<int> CreateUserAsync(AppDbContext context, string email, bool inTeam)
    {
        var user = new User
        {
            Email = email,
            DisplayName = email,
            PasswordHash = "x"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        if (inTeam)
        {
            context.TeamMembers.Add(new TeamMember
            {
                TeamId = TeamId,
                UserId = user.Id,
                Role = TeamRole.Membre,
                JoinedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        return user.Id;
    }

    // TEST 1 : le chef ajoute un membre de l'équipe par son e-mail.
    [Fact]
    public async Task AddAsync_ajoute_un_membre_de_l_equipe_par_son_email()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var userId = await CreateUserAsync(context, "membre@test.com", inTeam: true);

        var response = await CreateMemberService(context).AddAsync(
            projectId,
            new AddProjectMemberRequest { Email = "  MEMBRE@Test.com " });

        Assert.Equal(userId, response.UserId);
        Assert.Equal("membre@test.com", response.Email);
        Assert.Equal(ProjectRole.Developpeur, response.Role);

        using var verify = NewContext();
        Assert.True(verify.ProjectMembers.Any(pm =>
            pm.ProjectId == projectId && pm.UserId == userId));
    }

    // TEST 2 : quelqu'un qui n'est pas dans l'équipe ne peut pas entrer dans le projet.
    [Fact]
    public async Task AddAsync_refuse_une_personne_hors_de_l_equipe()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        await CreateUserAsync(context, "externe@test.com", inTeam: false);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateMemberService(context).AddAsync(
                projectId,
                new AddProjectMemberRequest { Email = "externe@test.com" }));
    }

    // TEST 3 : un développeur ne peut pas ajouter de membre.
    [Fact]
    public async Task AddAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateUserAsync(context, "membre@test.com", inTeam: true);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateMemberService(context, devId).AddAsync(
                projectId,
                new AddProjectMemberRequest { Email = "membre@test.com" }));
    }

    // TEST 4 : une adresse inconnue est refusée.
    [Fact]
    public async Task AddAsync_refuse_un_email_inconnu()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateMemberService(context).AddAsync(
                projectId,
                new AddProjectMemberRequest { Email = "inconnu@test.com" }));
    }

    // TEST 5 : on n'ajoute pas deux fois la même personne.
    [Fact]
    public async Task AddAsync_refuse_un_doublon()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        await CreateUserAsync(context, "membre@test.com", inTeam: true);
        var service = CreateMemberService(context);

        await service.AddAsync(
            projectId, new AddProjectMemberRequest { Email = "membre@test.com" });

        await Assert.ThrowsAsync<ConflictException>(
            () => service.AddAsync(
                projectId, new AddProjectMemberRequest { Email = "membre@test.com" }));
    }

    // TEST 6 : on ne modifie pas les membres d'un projet archivé.
    [Fact]
    public async Task AddAsync_refuse_un_projet_archive()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        await CreateUserAsync(context, "membre@test.com", inTeam: true);

        await new ProjectService(context, new TestCurrentUser(ChefId))
            .ArchiveAsync(projectId);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateMemberService(context).AddAsync(
                projectId,
                new AddProjectMemberRequest { Email = "membre@test.com" }));
    }

    // TEST 7 : un membre du projet voit la liste des membres.
    [Fact]
    public async Task ListAsync_renvoie_les_membres_a_un_membre_du_projet()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        var members = await CreateMemberService(context, devId).ListAsync(projectId);

        Assert.Equal(2, members.Count);
        Assert.Contains(members, m => m.DisplayName == "Rasoa" && m.Role == ProjectRole.ChefDeProjet);
        Assert.Contains(members, m => m.UserId == devId && m.Role == ProjectRole.Developpeur);
    }

    // TEST 8 : un non-membre ne voit pas la liste.
    [Fact]
    public async Task ListAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var outsiderId = await CreateUserAsync(context, "externe@test.com", inTeam: false);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateMemberService(context, outsiderId).ListAsync(projectId));
    }

    // TEST 9 : le chef retire un membre qui n'a pas de tâche en cours.
    [Fact]
    public async Task RemoveAsync_retire_un_membre()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);

        await CreateMemberService(context).RemoveAsync(projectId, devId);

        using var verify = NewContext();
        Assert.False(verify.ProjectMembers.Any(pm =>
            pm.ProjectId == projectId && pm.UserId == devId));
    }

    // TEST 10 : on ne retire pas le dernier chef.
    [Fact]
    public async Task RemoveAsync_refuse_de_retirer_le_dernier_chef()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateMemberService(context).RemoveAsync(projectId, ChefId));
    }

    // TEST 11 : on ne retire pas quelqu'un qui a des tâches non livrées.
    [Fact]
    public async Task RemoveAsync_refuse_un_membre_qui_a_des_taches_non_livrees()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await CreateAssignedTaskAsync(context, projectId, devId);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateMemberService(context).RemoveAsync(projectId, devId));
    }

    // TEST 12 : une fois sa tâche archivée, le membre peut être retiré.
    [Fact]
    public async Task RemoveAsync_autorise_apres_l_archivage_de_la_tache()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var taskId = await CreateAssignedTaskAsync(context, projectId, devId);

        await CreateTaskService(context).ArchiveAsync(taskId);
        await CreateMemberService(context).RemoveAsync(projectId, devId);

        using var verify = NewContext();
        Assert.False(verify.ProjectMembers.Any(pm =>
            pm.ProjectId == projectId && pm.UserId == devId));
    }

    // TEST 13 : un développeur ne peut pas retirer un membre.
    [Fact]
    public async Task RemoveAsync_refuse_un_developpeur()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        var otherDevId = await AddDeveloperAsync(
            context, projectId, email: "lala@test.com", displayName: "Lala");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateMemberService(context, devId).RemoveAsync(projectId, otherDevId));
    }
}