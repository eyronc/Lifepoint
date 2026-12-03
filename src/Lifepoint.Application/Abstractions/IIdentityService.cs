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

    /// <summary>Ids of accounts whose username or email contains <paramref name="term"/>, ignoring case (at most 200).</summary>
    Task<IReadOnlyList<Guid>> FindUserIdsAsync(string term, CancellationToken ct);

    /// <summary>Staff accounts ordered by name. <paramref name="search"/> matches name, username or email, ignoring case.</summary>
    Task<PagedResult<StaffDto>> ListStaffAsync(string? search, bool includeInactive, int page, int pageSize, CancellationToken ct);

    /// <summary>The account, or null when it doesn't exist or isn't in the Staff role.</summary>
    Task<StaffDto?> GetStaffAsync(Guid userId, CancellationToken ct);

    Task<Result<StaffDto>> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct);
}
