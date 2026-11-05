using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;
using TaskFlow.Services;
using Xunit;
using TaskFlow.Data;

namespace TaskFlow.Tests;

public class AuthTests : ServiceTestBase
{
    // ---------- AIDES ----------

    private static JwtSettings DefaultSettings()
    {
        return new JwtSettings
        {
            Issuer = "TaskFlow.Tests",
            Audience = "TaskFlow.Tests.Client",
            SecretKey = new string('k', 48),
            ExpirationMinutes = 60
        };
    }

    // On écrit le nom complet : la classe de base a déjà un champ nommé « Options ».
    private static TokenService CreateTokenService(JwtSettings? settings = null)
    {
        return new TokenService(
            Microsoft.Extensions.Options.Options.Create(settings ?? DefaultSettings()));
    }

    private AuthService CreateAuthService(AppDbContext context)
    {
        return new AuthService(
            context,
            new PasswordHasher<User>(),
            CreateTokenService());
    }

    private static RegisterRequest NewAccount(
        string email = "nadia@test.com",
        string password = "MotDePasse123")
    {
        return new RegisterRequest
        {
            Email = email,
            DisplayName = "Nadia",
            Password = password
        };
    }

    // ---------- AuthService ----------

    // TEST 1 : le compte est créé, l'e-mail normalisé, le mot de passe haché.
    [Fact]
    public async Task RegisterAsync_cree_le_compte_et_hache_le_mot_de_passe()
    {
        using var context = NewContext();
        var service = CreateAuthService(context);

        var response = await service.RegisterAsync(
            NewAccount(email: "  Nadia@Test.COM  "));

        Assert.Equal("nadia@test.com", response.Email);
        Assert.Equal("Nadia", response.DisplayName);

        using var verify = NewContext();
        var user = await verify.Users.FirstAsync(u => u.Id == response.Id);

        // Le mot de passe n'est stocké nulle part en clair...
        Assert.DoesNotContain("MotDePasse123", user.PasswordHash);

        // ... mais son empreinte permet de le vérifier.
        var check = new PasswordHasher<User>()
            .VerifyHashedPassword(user, user.PasswordHash, "MotDePasse123");

        Assert.NotEqual(PasswordVerificationResult.Failed, check);
    }

    // TEST 2 : une adresse déjà utilisée est refusée, quelle que soit la casse.
    [Fact]
    public async Task RegisterAsync_refuse_une_adresse_deja_utilisee()
    {
        using var context = NewContext();
        var service = CreateAuthService(context);

        await service.RegisterAsync(NewAccount(email: "nadia@test.com"));

        await Assert.ThrowsAsync<ConflictException>(
            () => service.RegisterAsync(NewAccount(email: "  NADIA@test.com ")));
    }

    // TEST 3 : la connexion renvoie un jeton qui contient l'identité de l'utilisateur.
    [Fact]
    public async Task LoginAsync_renvoie_un_jeton_qui_identifie_l_utilisateur()
    {
        using var context = NewContext();
        var service = CreateAuthService(context);

        var account = await service.RegisterAsync(NewAccount());

        var login = await service.LoginAsync(new LoginRequest
        {
            Email = "NADIA@test.com",
            Password = "MotDePasse123"
        });

        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        Assert.Equal(account.Id, login.User.Id);

        var token = new JsonWebTokenHandler().ReadJsonWebToken(login.Token);

        Assert.Equal(account.Id.ToString(), token.Subject);
        Assert.Equal("nadia@test.com", token.GetClaim("email").Value);
        Assert.Equal("Nadia", token.GetClaim("name").Value);
    }

    // TEST 4 et 5 : mauvais mot de passe et e-mail inconnu donnent le même message.
    [Fact]
    public async Task LoginAsync_ne_distingue_pas_un_mauvais_mot_de_passe_d_un_email_inconnu()
    {
        using var context = NewContext();
        var service = CreateAuthService(context);

        await service.RegisterAsync(NewAccount());

        var wrongPassword = await Assert.ThrowsAsync<UnauthorizedException>(
            () => service.LoginAsync(new LoginRequest
            {
                Email = "nadia@test.com",
                Password = "mauvais"
            }));

        var unknownEmail = await Assert.ThrowsAsync<UnauthorizedException>(
            () => service.LoginAsync(new LoginRequest
            {
                Email = "inconnu@test.com",
                Password = "MotDePasse123"
            }));

        Assert.Equal(wrongPassword.Message, unknownEmail.Message);
    }

    // TEST 6 : une empreinte invalide (comptes de test anciens) est refusée sans planter.
    [Fact]
    public async Task LoginAsync_refuse_une_empreinte_invalide_sans_planter()
    {
        using var context = NewContext();
        var service = CreateAuthService(context);

        // Rasoa, créée par la classe de base, a une empreinte bidon (« x »).
        await Assert.ThrowsAsync<UnauthorizedException>(
            () => service.LoginAsync(new LoginRequest
            {
                Email = "rasoa@test.com",
                Password = "n'importe quoi"
            }));
    }

    // ---------- TokenService ----------

    // TEST 7 : le jeton contient l'identité, l'émetteur, le destinataire et une expiration.
    [Fact]
    public void CreateToken_contient_l_identite_et_l_expiration()
    {
        var service = CreateTokenService();

        var user = new User
        {
            Id = 7,
            Email = "hery@test.com",
            DisplayName = "Hery",
            PasswordHash = "x"
        };

        var (token, expiresAt) = service.CreateToken(user);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);

        Assert.Equal("7", jwt.Subject);
        Assert.Equal("hery@test.com", jwt.GetClaim("email").Value);
        Assert.Equal("Hery", jwt.GetClaim("name").Value);
        Assert.Equal("TaskFlow.Tests", jwt.Issuer);
        Assert.Contains("TaskFlow.Tests.Client", jwt.Audiences);

        // Valable environ 60 minutes.
        var expected = DateTime.UtcNow.AddMinutes(60);
        Assert.InRange(expiresAt, expected.AddMinutes(-1), expected.AddMinutes(1));
    }

    // TEST 8 : seule la bonne clé valide la signature.
    [Fact]
    public async Task CreateToken_est_signe_avec_la_cle_secrete()
    {
        var settings = DefaultSettings();
        var service = CreateTokenService(settings);

        var user = new User
        {
            Id = 7,
            Email = "hery@test.com",
            DisplayName = "Hery",
            PasswordHash = "x"
        };

        var (token, _) = service.CreateToken(user);

        TokenValidationParameters ParametersFor(string secret) => new()
        {
            ValidIssuer = settings.Issuer,
            ValidAudience = settings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret))
        };

        var handler = new JsonWebTokenHandler();

        var withGoodKey = await handler.ValidateTokenAsync(
            token, ParametersFor(settings.SecretKey));

        var withWrongKey = await handler.ValidateTokenAsync(
            token, ParametersFor(new string('z', 48)));

        Assert.True(withGoodKey.IsValid);
        Assert.False(withWrongKey.IsValid);
    }

    // TEST 9 : une clé trop courte est refusée dès la construction.
    [Fact]
    public void Le_constructeur_refuse_une_cle_trop_courte()
    {
        var settings = DefaultSettings();
        settings.SecretKey = "trop-courte";

        Assert.Throws<InvalidOperationException>(() => CreateTokenService(settings));
    }
}