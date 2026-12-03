using Lifepoint.Application.Scheduling;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>Endpoints for the signed-in doctor's own data.</summary>
[ApiController]
[Route("api/doctor")]
[Authorize(Roles = Roles.Doctor)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DoctorPortalController(ISender sender) : ControllerBase
{
    [HttpGet("schedule")]
    public Task<DoctorScheduleDto> Schedule(CancellationToken ct) => sender.Send(new GetMyScheduleQuery(), ct);
}
