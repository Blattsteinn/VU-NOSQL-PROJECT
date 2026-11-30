using System.Security.Claims;

namespace Chess.Api.Common;

public static class CurrentUser
{
    // call only on [Authrorize] endpoints
    public static string GetUserId(this ClaimsPrincipal user)
    {
        string? userId;

        try
        {
            userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException("Failed to read the user id claim", e);
        }

        if (string.IsNullOrEmpty(userId))
        {
            throw new InvalidOperationException("No authenticated user on this request");
        }

        return userId;
    }
}
