using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Lifepoint.Infrastructure.Identity;

public sealed class JwtTokenIssuer(IOptions<JwtOptions> options, SecurityKey signingKey, TimeProvider clock)
{
    /// <summary>
    /// The account's security stamp when the token was issued. Deactivating an account changes the stamp, and
    /// <see cref="SessionValidator"/> then rejects every token issued before.
    /// </summary>
    public const string SecurityStampClaim = "lp_stamp";

    public (string Token, DateTimeOffset ExpiresAt) Issue(ApplicationUser user, IEnumerable<string> roles)
    {
        var opts = options.Value;
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(opts.LifetimeMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName!),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(SecurityStampClaim, user.SecurityStamp ?? ""),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opts.Issuer,
            Audience = opts.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
        });

        return (token, expires);
    }
}
