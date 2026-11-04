using TaskFlow.DTOs;

namespace TaskFlow.Services;

public interface IAuthService
{
    Task<UserResponse> RegisterAsync(RegisterRequest request);

    // Provisoire : renvoie l'utilisateur. À l'étape suivante, elle renverra un jeton.
    Task<UserResponse> LoginAsync(LoginRequest request);
}