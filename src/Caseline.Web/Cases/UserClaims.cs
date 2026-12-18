using System.Security.Claims;

namespace Caseline.Web.Cases;

/// <summary>Small helpers for reading the signed-in user's id and roles.</summary>
public static class UserClaims
{
    public static string Id(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The user is not signed in.");

    public static IReadOnlyCollection<string> Roles(this ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToHashSet();
}
