using System.Security.Claims;

namespace CryptoRelayServer.Auth;

public static class ClaimsPrincipalExtensions
{
    public static string GetUsername(this ClaimsPrincipal user)
    {
        return user.Identity?.Name ?? throw new InvalidOperationException("İstek doğrulanmış bir kullanıcıya ait değil.");
    }
}
