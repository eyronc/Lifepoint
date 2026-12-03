using Lifepoint.Application.Clinical;
using Lifepoint.Application.Scheduling;
using Lifepoint.Shared.Auth;
using Lifepoint.Shared.Booking;
using Lifepoint.Shared.Clinical;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

/// <summary>The signed-in doctor's own schedule and visits. Other doctors' visits return 404.</summary>
[ApiController]
[Route("api/doctor")]
[Authorize(Roles = Roles.Doctor)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DoctorPortalController(ISender sender) : ControllerBase
{
    [HttpGet("schedule")]
    public Task<DoctorScheduleDto> Schedule(CancellationToken ct) => sender.Send(new GetMyScheduleQuery(), ct);

    /// <summary>The doctor's visits for one clinic day (default today).</summary>
    [HttpGet("day")]
    public Task<IReadOnlyList<AppointmentDto>> Day(DateOnly? date, CancellationToken ct) => sender.Send(new GetMyDayQuery(date), ct);

    [HttpGet("appointments/{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ConsultationDto> Consultation(Guid id, CancellationToken ct) => sender.Send(new GetConsultationQuery(id), ct);

    /// <summary>Starts a visit whose patient has checked in (clinic) or joined the waiting room (video).</summary>
    [HttpPost("appointments/{id:guid}/start")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ConsultationDto> Start(Guid id, CancellationToken ct) => sender.Send(new StartVisitCommand(id), ct);

    [HttpPut("appointments/{id:guid}/note")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ConsultationDto> SaveNote(Guid id, SaveSoapNoteRequest request, CancellationToken ct) =>
        sender.Send(new SaveSoapNoteCommand(id, request), ct);

    /// <summary>Replaces the visit's prescription; an empty list removes it.</summary>
    [HttpPut("appointments/{id:guid}/prescription")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ConsultationDto> SavePrescription(Guid id, SavePrescriptionRequest request, CancellationToken ct) =>
        sender.Send(new SavePrescriptionCommand(id, request), ct);

    /// <summary>Completes the visit (needs an assessment and a plan); the prescription becomes official.</summary>
    [HttpPost("appointments/{id:guid}/complete")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ConsultationDto> Complete(Guid id, CancellationToken ct) => sender.Send(new CompleteVisitCommand(id), ct);

    [HttpGet("appointments/{id:guid}/prescription.pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PrescriptionPdf(Guid id, CancellationToken ct)
    {
        var pdf = await sender.Send(new GetPrescriptionPdfQuery(id), ct);
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }
}
