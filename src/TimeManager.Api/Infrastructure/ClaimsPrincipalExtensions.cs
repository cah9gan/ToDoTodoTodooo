using System.Security.Claims;
using TimeManager.Domain.Exceptions;

namespace TimeManager.Api.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        if (!Guid.TryParse(raw, out var userId))
        {
            throw new UnauthorizedAppException("Invalid user identity claim.");
        }

        return userId;
    }
}
