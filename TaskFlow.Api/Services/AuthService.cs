using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.DTOs;
using TaskFlow.Entities;
using TaskFlow.Exceptions;

namespace TaskFlow.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _hasher;

    public AuthService(AppDbContext db, IPasswordHasher<User> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    // 1. Crée un compte.
    public async Task<UserResponse> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);

        bool exists = await _db.Users.AnyAsync(u => u.Email == email);

        if (exists)
        {
            throw new ConflictException("Cette adresse e-mail est déjà utilisée.");
        }

        var user = new User
        {
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = "",
            CreatedAt = DateTime.UtcNow
        };

        // Le mot de passe n'est jamais stocké : on garde seulement son empreinte.
        user.PasswordHash = _hasher.HashPassword(user, request.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return new UserResponse
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName
        };
    }

    // 2. Vérifie un e-mail et un mot de passe.
    public async Task<UserResponse> LoginAsync(LoginRequest request)
    {
        var email = NormalizeEmail(request.Email);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        // Même message pour « e-mail inconnu » et « mot de passe faux » :
        // on ne dit pas à un inconnu quelles adresses existent.
        if (user is null)
        {
            throw new UnauthorizedException("E-mail ou mot de passe incorrect.");
        }

        PasswordVerificationResult result;

        try
        {
            result = _hasher.VerifyHashedPassword(
                user, user.PasswordHash, request.Password);
        }
        catch (FormatException)
        {
            // Empreinte invalide (par exemple le « x » des comptes de test).
            result = PasswordVerificationResult.Failed;
        }

        if (result == PasswordVerificationResult.Failed)
        {
            throw new UnauthorizedException("E-mail ou mot de passe incorrect.");
        }

        return new UserResponse
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName
        };
    }
}