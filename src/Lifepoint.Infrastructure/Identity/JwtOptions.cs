namespace Lifepoint.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "lifepoint-api";
    public string Audience { get; set; } = "lifepoint-web";

    /// <summary>Base64 key, at least 32 bytes. Supply via user-secrets or environment, never appsettings.</summary>
    public string? SigningKey { get; set; }
    public int LifetimeMinutes { get; set; } = 60;
}
