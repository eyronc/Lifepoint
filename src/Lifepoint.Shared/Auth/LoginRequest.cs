namespace Lifepoint.Shared.Auth;

/// <summary>Mutable so it can bind directly to a Blazor EditForm.</summary>
public sealed class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Username, string FullName, IReadOnlyList<string> Roles);
