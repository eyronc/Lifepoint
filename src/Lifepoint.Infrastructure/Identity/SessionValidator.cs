using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Lifepoint.Infrastructure.Identity;

/// <summary>
/// Checks, on every API request, that a signed token still belongs to a live session: the account exists, isn't
/// deactivated, and its security stamp hasn't changed since the token was issued. Deactivating a doctor or a staff
/// member therefore cuts them off at once instead of when their token expires.
/// </summary>
/// <remarks>
/// Deliberately uncached: one primary-key lookup per request is cheap, and any cache would let a deactivated
/// account keep working for the cache's lifetime, which is exactly what this class exists to prevent.
/// </remarks>
public sealed class SessionValidator(UserManager<ApplicationUser> users)
{
    public async Task<bool> IsCurrentAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var stamp = principal.FindFirst(JwtTokenIssuer.SecurityStampClaim)?.Value;
        if (string.IsNullOrEmpty(stamp) || !Guid.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
            return false;

        var account = await users.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.SecurityStamp, u.LockoutEnd })
            .FirstOrDefaultAsync(ct);

        return account is not null
            && account.SecurityStamp == stamp
            && account.LockoutEnd != DateTimeOffset.MaxValue; // MaxValue is how IdentityService marks "deactivated"
    }
}
