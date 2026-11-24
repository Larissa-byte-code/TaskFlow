using TaskFlow.Services;

namespace TaskFlow.Tests;

// Faux utilisateur courant utilisé pour les tests.
public class TestCurrentUser : ICurrentUser
{
    public TestCurrentUser(int userId) => UserId = userId;

    public int UserId { get; }
}