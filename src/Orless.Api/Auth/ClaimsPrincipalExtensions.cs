using System.Security.Claims;

namespace Orless.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id do usuário autenticado, lido do token JWT (claim "sub").</summary>
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new InvalidOperationException("Token sem identificação de usuário válida.");
    }
}
