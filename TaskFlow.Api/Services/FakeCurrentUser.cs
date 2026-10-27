
namespace TaskFlow.Services;

public class FakeCurrentUser : ICurrentUser
{
    public int UserId => 1;
}
