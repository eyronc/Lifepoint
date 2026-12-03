using Lifepoint.Application.Scheduling;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>Doctor information any signed-in user may see, for booking.</summary>
[ApiController]
[Route("api/doctors")]
[Authorize]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class DoctorsController(ISender sender) : ControllerBase
{
    /// <summary>Open slots per clinic-local day. <paramref name="days"/> is 1 to 31 (default 7).</summary>
    [HttpGet("{id:guid}/availability")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AvailabilityDto> Availability(Guid id, DateOnly? from, int days = 7, CancellationToken ct = default) =>
        sender.Send(new GetAvailabilityQuery(id, from, days), ct);
}
