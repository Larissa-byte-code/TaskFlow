using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Entities;

namespace TaskFlow.Tests;

public class UserEmailTests
{
    [Fact]
    public void Deux_utilisateurs_avec_le_meme_email_sont_refuses()
    {
        // PRÉPARER : une base SQLite en mémoire
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();   // la base vit tant que cette connexion est ouverte

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        using var context = new AppDbContext(options);
        context.Database.EnsureCreated();   // crée les tables d'après ton modèle
        // Ajouter le premier utilisateur
        var firstUser = new User
        {
            PasswordHash = "azerazerez",
            Email = "rasoa@test.com",
            DisplayName = "Rasoa"
        };
        context.Users.Add(firstUser);
        context.SaveChanges();

        // Ajouter un second utilisateur avec le même e-mail
        var secondUser = new User
        {
            PasswordHash = "autremotdepasse",
            Email = "rasoa@test.com",
            DisplayName = "Autre utilisateur"
        };

        context.Users.Add(secondUser);

        // Vérifier que la contrainte d'unicité refuse le doublon
        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
        
    }
}