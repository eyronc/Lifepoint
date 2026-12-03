using Lifepoint.Application.Auth;
using Lifepoint.Shared.Auth;
using MediatR;
using Lifepoint.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lifepoint.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting(ApiSecurity.AuthPolicy)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new LoginCommand(request), ct);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(title: "Sign-in failed", detail: result.Errors[0], statusCode: StatusCodes.Status401Unauthorized);
    }

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterPatientRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new RegisterPatientCommand(request), ct);
        if (!result.Succeeded)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { [""] = [.. result.Errors] }));
        return StatusCode(StatusCodes.Status201Created, new { userId = result.Value });
    }
}
