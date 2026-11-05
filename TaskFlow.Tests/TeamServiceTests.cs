using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;

namespace TaskFlow.Tests;

public class TeamServiceTests : ServiceTestBase
{
    private TeamService CreateTeamService(AppDbContext context, int? userId = null)
    {
        return new TeamService(context, new TestCurrentUser(userId ?? ChefId));
    }

    private async Task<int> CreateUserAsync(AppDbContext context, string email)
    {
        var user = new User
        {
            Email = email,
            DisplayName = email,
            PasswordHash = "x"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user.Id;
    }

    // Ajoute directement quelqu'un à l'équipe de test.
    private async Task AddTeamMemberAsync(AppDbContext context, int userId, TeamRole role)
    {
        context.TeamMembers.Add(new TeamMember
        {
            TeamId = TeamId,
            UserId = userId,
            Role = role,
            JoinedAt = DateTime.UtcNow
        });

        await context.SaveChangesAsync();
    }

    // TEST 1 : le créateur d'une équipe en devient responsable.
    [Fact]
    public async Task CreateAsync_cree_l_equipe_et_en_fait_le_createur_responsable()
    {
        using var context = NewContext();

        var response = await CreateTeamService(context).CreateAsync(
            new CreateTeamRequest { Name = "  Équipe Mobile  " });

        Assert.Equal("Équipe Mobile", response.Name);
        Assert.Equal(TeamRole.Responsable, response.MyRole);
        Assert.Equal("Rasoa", response.CreatedByName);

        using var verify = NewContext();
        var member = verify.TeamMembers
            .Single(tm => tm.TeamId == response.Id);

        Assert.Equal(ChefId, member.UserId);
        Assert.Equal(TeamRole.Responsable, member.Role);
    }

    // TEST 2 : chacun ne voit que ses équipes.
    [Fact]
    public async Task ListMineAsync_ne_renvoie_que_mes_equipes()
    {
        using var context = NewContext();
        var otherId = await CreateUserAsync(context, "autre@test.com");

        await CreateTeamService(context, otherId).CreateAsync(
            new CreateTeamRequest { Name = "Équipe de l'autre" });

        await CreateTeamService(context).CreateAsync(
            new CreateTeamRequest { Name = "Équipe Mobile" });

        var mine = await CreateTeamService(context).ListMineAsync();
        var hers = await CreateTeamService(context, otherId).ListMineAsync();

        // Rasoa : l'équipe de départ et « Équipe Mobile ».
        Assert.Equal(2, mine.Count);
        Assert.DoesNotContain(mine, t => t.Name == "Équipe de l'autre");

        var theirs = Assert.Single(hers);
        Assert.Equal("Équipe de l'autre", theirs.Name);
    }

    // TEST 3 : un membre voit l'équipe et ses membres.
    [Fact]
    public async Task GetByIdAsync_renvoie_les_membres_a_un_membre_de_l_equipe()
    {
        using var context = NewContext();
        var memberId = await CreateUserAsync(context, "membre@test.com");
        await AddTeamMemberAsync(context, memberId, TeamRole.Membre);

        var team = await CreateTeamService(context, memberId).GetByIdAsync(TeamId);

        Assert.Equal(TeamRole.Membre, team.MyRole);
        Assert.Equal(2, team.Members.Count);
        Assert.Contains(team.Members, m => m.DisplayName == "Rasoa" && m.Role == TeamRole.Responsable);
    }

    // TEST 4 : un non-membre ne peut pas voir l'équipe.
    [Fact]
    public async Task GetByIdAsync_refuse_un_non_membre()
    {
        using var context = NewContext();
        var outsiderId = await CreateUserAsync(context, "externe@test.com");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTeamService(context, outsiderId).GetByIdAsync(TeamId));
    }

    // TEST 5 : un responsable ajoute quelqu'un par son e-mail.
    [Fact]
    public async Task AddMemberAsync_ajoute_une_personne_par_son_email()
    {
        using var context = NewContext();
        await CreateUserAsync(context, "membre@test.com");

        var response = await CreateTeamService(context).AddMemberAsync(
            TeamId,
            new AddTeamMemberRequest { Email = "  MEMBRE@Test.com " });

        Assert.Equal("membre@test.com", response.Email);
        Assert.Equal(TeamRole.Membre, response.Role);

        using var verify = NewContext();
        Assert.True(verify.TeamMembers.Any(tm =>
            tm.TeamId == TeamId && tm.UserId == response.UserId));
    }

    // TEST 6 : un simple membre ne peut pas ajouter quelqu'un.
    [Fact]
    public async Task AddMemberAsync_refuse_un_simple_membre()
    {
        using var context = NewContext();
        var memberId = await CreateUserAsync(context, "membre@test.com");
        await AddTeamMemberAsync(context, memberId, TeamRole.Membre);
        await CreateUserAsync(context, "nouveau@test.com");

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTeamService(context, memberId).AddMemberAsync(
                TeamId,
                new AddTeamMemberRequest { Email = "nouveau@test.com" }));
    }

    // TEST 7 : une adresse inconnue est refusée.
    [Fact]
    public async Task AddMemberAsync_refuse_un_email_inconnu()
    {
        using var context = NewContext();

        await Assert.ThrowsAsync<NotFoundException>(
            () => CreateTeamService(context).AddMemberAsync(
                TeamId,
                new AddTeamMemberRequest { Email = "inconnu@test.com" }));
    }

    // TEST 8 : on n'ajoute pas deux fois la même personne.
    [Fact]
    public async Task AddMemberAsync_refuse_un_doublon()
    {
        using var context = NewContext();
        await CreateUserAsync(context, "membre@test.com");
        var service = CreateTeamService(context);

        await service.AddMemberAsync(
            TeamId, new AddTeamMemberRequest { Email = "membre@test.com" });

        await Assert.ThrowsAsync<ConflictException>(
            () => service.AddMemberAsync(
                TeamId, new AddTeamMemberRequest { Email = "membre@test.com" }));
    }

    // TEST 9 : un responsable retire un membre.
    [Fact]
    public async Task RemoveMemberAsync_retire_un_membre()
    {
        using var context = NewContext();
        var memberId = await CreateUserAsync(context, "membre@test.com");
        await AddTeamMemberAsync(context, memberId, TeamRole.Membre);

        await CreateTeamService(context).RemoveMemberAsync(TeamId, memberId);

        using var verify = NewContext();
        Assert.False(verify.TeamMembers.Any(tm =>
            tm.TeamId == TeamId && tm.UserId == memberId));
    }

    // TEST 10 : on ne retire pas le dernier responsable.
    [Fact]
    public async Task RemoveMemberAsync_refuse_de_retirer_le_dernier_responsable()
    {
        using var context = NewContext();

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateTeamService(context).RemoveMemberAsync(TeamId, ChefId));
    }

    // TEST 11 : on ne retire pas quelqu'un qui est encore dans un projet actif.
    [Fact]
    public async Task RemoveMemberAsync_refuse_un_membre_encore_dans_un_projet_actif()
    {
        using var context = NewContext();
        var projectId = await CreateProjectAsync(context);
        var devId = await AddDeveloperAsync(context, projectId);
        await AddTeamMemberAsync(context, devId, TeamRole.Membre);

        await Assert.ThrowsAsync<BusinessRuleException>(
            () => CreateTeamService(context).RemoveMemberAsync(TeamId, devId));
    }

    // TEST 12 : un simple membre ne peut pas retirer quelqu'un.
    [Fact]
    public async Task RemoveMemberAsync_refuse_un_simple_membre()
    {
        using var context = NewContext();
        var memberId = await CreateUserAsync(context, "membre@test.com");
        var otherId = await CreateUserAsync(context, "autre@test.com");
        await AddTeamMemberAsync(context, memberId, TeamRole.Membre);
        await AddTeamMemberAsync(context, otherId, TeamRole.Membre);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateTeamService(context, memberId).RemoveMemberAsync(TeamId, otherId));
    }
}