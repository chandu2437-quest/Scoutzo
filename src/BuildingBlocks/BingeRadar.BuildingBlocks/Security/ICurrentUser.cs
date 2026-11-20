using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace BingeRadar.BuildingBlocks.Security;

/// <summary>The signed-in user making the request (from the authentication cookie or bearer token).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>The user's id, or null when the request is anonymous.</summary>
    Guid? UserId { get; }

    /// <summary>The user's id. Only call from endpoints that require authorization.</summary>
    /// <exception cref="InvalidOperationException">The request is anonymous.</exception>
    Guid RequiredUserId { get; }
}

internal sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated => UserId is not null;

    public Guid? UserId =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user &&
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;

    public Guid RequiredUserId =>
        UserId ?? throw new InvalidOperationException("This endpoint requires an authenticated user. Add RequireAuthorization().");
}
