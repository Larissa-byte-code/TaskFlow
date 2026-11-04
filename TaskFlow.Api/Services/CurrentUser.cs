namespace TaskFlow.Services;
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int UserId
    {
        get
        {
            // « sub » est l'identifiant de l'utilisateur, écrit dans le jeton à la connexion.
            var sub = _httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value;

            if (!int.TryParse(sub, out var id))
            {
                throw new TaskFlow.Exceptions.UnauthorizedException(
                    "Utilisateur non authentifié.");
            }

            return id;
        }
    }
}