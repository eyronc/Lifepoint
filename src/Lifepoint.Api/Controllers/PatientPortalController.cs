using Lifepoint.Application.Booking;
using Lifepoint.Application.Clinical;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>The signed-in patient's own profile and visits.</summary>
[ApiController]
[Route("api/patient")]
[Authorize(Roles = Roles.Patient)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class PatientPortalController(ISender sender) : ControllerBase
{
    [HttpGet("profile")]
    public Task<PatientProfileDto> Profile(CancellationToken ct) => sender.Send(new GetMyPatientProfileQuery(), ct);

    [HttpPut("profile")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateProfile(UpdatePatientProfileRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateMyPatientProfileCommand(request), ct);
        return result.Succeeded
            ? Ok(result.Value)
            : ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { [""] = [.. result.Errors] }));
    }

    [HttpGet("appointments")]
    public Task<IReadOnlyList<AppointmentDto>> Appointments(AppointmentScope scope = AppointmentScope.Upcoming, CancellationToken ct = default) =>
        sender.Send(new ListMyAppointmentsQuery(scope), ct);

    [HttpGet("appointments/{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Appointment(Guid id, CancellationToken ct) => sender.Send(new GetMyAppointmentQuery(id), ct);

    /// <summary>Books an open slot. 409 when it was just taken or the patient already has a visit then.</summary>
    [HttpPost("appointments")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var booked = await sender.Send(new BookMyAppointmentCommand(request), ct);
        return CreatedAtAction(nameof(Appointment), new { id = booked.Id }, booked);
    }

    /// <summary>The plan and prescription of a completed visit.</summary>
    [HttpGet("appointments/{id:guid}/summary")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VisitSummaryDto> Summary(Guid id, CancellationToken ct) => sender.Send(new GetMyVisitSummaryQuery(id), ct);

    [HttpGet("appointments/{id:guid}/prescription.pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PrescriptionPdf(Guid id, CancellationToken ct)
    {
        var pdf = await sender.Send(new GetPrescriptionPdfQuery(id), ct);
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }

    [HttpPost("appointments/{id:guid}/cancel")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Cancel(Guid id, CancellationToken ct) => sender.Send(new CancelMyAppointmentCommand(id), ct);

    /// <summary>"I'm ready" for a video visit: checks the patient in online, from 15 minutes before the start.</summary>
    [HttpPost("appointments/{id:guid}/ready")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Ready(Guid id, CancellationToken ct) => sender.Send(new JoinWaitingRoomCommand(id), ct);
}
