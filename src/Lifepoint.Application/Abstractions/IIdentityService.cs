using Lifepoint.Application.Common;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;

namespace Lifepoint.Application.Abstractions;

public sealed record UserAccount(Guid UserId, string Username, string Email);

public interface IIdentityService
{
    Task<Result<LoginResponse>> LoginAsync(string username, string password, CancellationToken ct);

    Task<Result<Guid>> RegisterPatientAsync(RegisterPatientRequest request, CancellationToken ct);

    /// <summary>Creates a Doctor sign-in account and its doctor profile in one transaction. Returns the profile id.</summary>
    Task<Result<Guid>> CreateDoctorAsync(CreateDoctorRequest request, CancellationToken ct);

    /// <summary>Updates the account's display name and email. Doesn't save other tracked changes on failure.</summary>
    Task<Result<bool>> UpdateAccountAsync(Guid userId, string fullName, string email, CancellationToken ct);

    /// <summary>A disabled account is locked out indefinitely and can't sign in.</summary>
    Task SetAccountEnabledAsync(Guid userId, bool enabled, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, UserAccount>> GetAccountsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);
}
