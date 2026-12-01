using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Auth;
using MediatR;

namespace Lifepoint.Application.Auth;

public sealed record RegisterPatientCommand(RegisterPatientRequest Request) : IRequest<Result<Guid>>;

internal sealed class RegisterPatientCommandHandler(IIdentityService identity)
    : IRequestHandler<RegisterPatientCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(RegisterPatientCommand command, CancellationToken ct) =>
        identity.RegisterPatientAsync(command.Request, ct);
}
