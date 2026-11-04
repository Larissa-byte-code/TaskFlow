
namespace TaskFlow.Services;

public class FakeCurrentUser : ICurrentUser
{
    // Sans en-tête, on joue Rasoa (le chef, Id 1).
    private const int DefaultUserId = 1;

    private readonly IHttpContextAccessor _httpContextAccessor;

    public FakeCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int UserId
    {
        get
        {
            var header = _httpContextAccessor.HttpContext?
                .Request.Headers["X-User-Id"].ToString();

            return int.TryParse(header, out var id) ? id : DefaultUserId;
        }
    }
}