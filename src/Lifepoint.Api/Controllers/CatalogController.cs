using Lifepoint.Application.Booking;
using Lifepoint.Shared.Booking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>What can be booked: specialties and doctors. Any signed-in user.</summary>
[ApiController]
[Route("api/catalog")]
[Authorize]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class CatalogController(ISender sender) : ControllerBase
{
    [HttpGet("specialties")]
    public Task<IReadOnlyList<SpecialtyOption>> Specialties(CancellationToken ct) => sender.Send(new ListBookableSpecialtiesQuery(), ct);

    [HttpGet("doctors")]
    public Task<IReadOnlyList<DoctorOption>> Doctors(Guid? specialtyId, string? search, CancellationToken ct) =>
        sender.Send(new ListBookableDoctorsQuery(specialtyId, search), ct);
}
