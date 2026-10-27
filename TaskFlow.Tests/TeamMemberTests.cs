using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Entities;

namespace TaskFlow.Tests;

public class TeamMemberTests
{
    [Fact]
    public void Une_meme_personne_ne_peut_pas_etre_ajoutee_deux_fois_a_la_meme_equipe()
    {
        // ========== 1. PRÉPARER UNE BASE EN MÉMOIRE ==========
        // Une base SQLite qui n'existe que pendant ce test.
        // Elle vit tant que cette connexion est ouverte.
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        // Les "options" disent à EF Core : utilise SQLite, via cette connexion.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        // On déclare ces deux numéros ICI, avant le bloc ci-dessous.
        // Une variable déclarée entre accolades n'existe qu'à l'intérieur de ces accolades :
        // si on les déclarait dans le bloc, on ne pourrait plus les lire après.
        int userId;
        int teamId;

        // ========== 2. PREMIER CONTEXTE : ON CRÉE LES DONNÉES ==========
        // Les accolades du "using" limitent la vie de ce contexte :
        // à la fermeture, il disparaît, et la base en mémoire garde les données.
        using (var context = new AppDbContext(options))
        {
            // Crée les tables à partir de ton modèle (sans passer par les migrations).
            context.Database.EnsureCreated();

            // --- Un utilisateur ---
            var user = new User
            {
                Email = "rasoa@test.com",
                DisplayName = "Rasoa",
                PasswordHash = "azerazerez"
            };
            context.Users.Add(user);
            context.SaveChanges();   // après ça, user.Id est rempli par la base
            userId = user.Id;        // on garde le numéro pour plus tard

            // --- Une équipe, créée par cet utilisateur ---
            // On utilise user.Id et pas "1" : on ne suppose jamais un numéro, on le lit.
            var team = new Team
            {
                Name = "Équipe Web",
                CreatedById = user.Id
            };
            context.Teams.Add(team);
            context.SaveChanges();   // après ça, team.Id est rempli
            teamId = team.Id;

            // --- Une appartenance : cet utilisateur est membre de cette équipe ---
            // Ordre obligatoire : utilisateur, puis équipe, puis appartenance,
            // car l'appartenance pointe vers les deux (clés étrangères).
            var member = new TeamMember
            {
                TeamId = team.Id,
                UserId = user.Id,
                Role = TeamRole.Membre,       // une valeur de l'énumération, pas du texte
                JoinedAt = DateTime.UtcNow    // une vraie date, pas du texte
            };
            context.TeamMembers.Add(member);
            context.SaveChanges();
        }

        // ========== 3. DEUXIÈME CONTEXTE : ON ESSAIE LE DOUBLON ==========
        // Même connexion donc même base, mais ce contexte démarre VIDE :
        // il ne sait rien de l'appartenance déjà enregistrée.
        // Ainsi, si une erreur survient, elle vient forcément de la BASE (la clé composée),
        // et pas de la mémoire d'EF Core.
        using var context2 = new AppDbContext(options);

        // Même équipe, même personne : la même paire (TeamId, UserId).
        var doublon = new TeamMember
        {
            TeamId = teamId,
            UserId = userId,
            Role = TeamRole.Membre,
            JoinedAt = DateTime.UtcNow
        };
        context2.TeamMembers.Add(doublon);

        // ========== 4. VÉRIFIER ==========
        // Assert.Throws dit : "ce code DOIT lever cette exception ;
        // si rien ne se passe, le test échoue".
        // Il n'y a ici quelque chose à enregistrer (le doublon) que parce
        // qu'on l'a ajouté juste au-dessus.
        Assert.Throws<DbUpdateException>(() => context2.SaveChanges());
    }
}