using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Auth;
using MediatR;

namespace Lifepoint.Application.Auth;

public sealed record LoginCommand(LoginRequest Request) : IRequest<Result<LoginResponse>>;

internal sealed class LoginCommandHandler(IIdentityService identity) : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    public Task<Result<LoginResponse>> Handle(LoginCommand command, CancellationToken ct) =>
        identity.LoginAsync(command.Request.Username.Trim(), command.Request.Password, ct);
}
