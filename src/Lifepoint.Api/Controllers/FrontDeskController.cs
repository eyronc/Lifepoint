using Lifepoint.Application.FrontDesk;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.FrontDesk;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>The hospital front desk: shared calendar, walk-ins, check-in and patient records. Staff and Admins.</summary>
[ApiController]
[Route("api/frontdesk")]
[Authorize(Roles = Roles.FrontDesk)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class FrontDeskController(ISender sender) : ControllerBase
{
    /// <summary>Every active doctor's visits, open slots and leave for one clinic day (default today).</summary>
    [HttpGet("calendar")]
    public Task<DayCalendarDto> Calendar(DateOnly? date, CancellationToken ct) => sender.Send(new GetDayCalendarQuery(date), ct);

    [HttpGet("patients")]
    public Task<PagedResult<PatientSummaryDto>> Patients(string? search, int page = 1, int pageSize = AdminPaging.DefaultPageSize, CancellationToken ct = default) =>
        sender.Send(new SearchPatientsQuery(search, page, pageSize), ct);

    [HttpGet("patients/{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PatientRecordDto> Patient(Guid id, CancellationToken ct) => sender.Send(new GetPatientRecordQuery(id), ct);

    /// <summary>Registers a walk-in with no online account.</summary>
    [HttpPost("patients")]
    [ProducesResponseType<PatientSummaryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterWalkIn(SavePatientRequest request, CancellationToken ct)
    {
        var patient = await sender.Send(new RegisterWalkInCommand(request), ct);
        return CreatedAtAction(nameof(Patient), new { id = patient.Id }, patient);
    }

    [HttpPut("patients/{id:guid}")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PatientRecordDto> UpdatePatient(Guid id, SavePatientRequest request, CancellationToken ct) =>
        sender.Send(new UpdatePatientCommand(id, request), ct);

    /// <summary>Books an open slot for a patient. 409 when the slot was just taken or the patient is busy then.</summary>
    [HttpPost("appointments")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(DeskBookingRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new DeskBookCommand(request), ct));

    /// <summary>Urgent walk-in: earliest open slot today, checked in straight away.</summary>
    [HttpPost("appointments/urgent")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Urgent(UrgentWalkInRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new UrgentWalkInCommand(request), ct));

    [HttpPost("appointments/{id:guid}/check-in")]
    public Task<AppointmentDto> CheckIn(Guid id, CancellationToken ct) => sender.Send(new DeskAppointmentActionCommand(id, DeskAction.CheckIn), ct);

    [HttpPost("appointments/{id:guid}/cancel")]
    public Task<AppointmentDto> Cancel(Guid id, CancellationToken ct) => sender.Send(new DeskAppointmentActionCommand(id, DeskAction.Cancel), ct);

    [HttpPost("appointments/{id:guid}/no-show")]
    public Task<AppointmentDto> NoShow(Guid id, CancellationToken ct) => sender.Send(new DeskAppointmentActionCommand(id, DeskAction.NoShow), ct);
}
