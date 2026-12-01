using Lifepoint.Application.Common;
using Lifepoint.Shared.Auth;

namespace Lifepoint.Application.Abstractions;

public interface IIdentityService
{
    Task<Result<LoginResponse>> LoginAsync(string username, string password, CancellationToken ct);

    Task<Result<Guid>> RegisterPatientAsync(RegisterPatientRequest request, CancellationToken ct);
}
