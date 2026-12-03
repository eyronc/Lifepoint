using Lifepoint.Application.Admin;
using Lifepoint.Application.Scheduling;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Scheduling;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

[Route("api/admin/doctors")]
public sealed class AdminDoctorsController(ISender sender) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<DoctorDto>> List(
        string? search, Guid? specialtyId, bool includeInactive = false,
        int page = 1, int pageSize = AdminPaging.DefaultPageSize, CancellationToken ct = default) =>
        sender.Send(new ListDoctorsQuery(search, specialtyId, includeInactive, page, pageSize), ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorDto> Get(Guid id, CancellationToken ct) => sender.Send(new GetDoctorQuery(id), ct);

    [HttpPost]
    [ProducesResponseType<DoctorDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateDoctorRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateDoctorCommand(request), ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : Rejected(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<DoctorDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, UpdateDoctorRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateDoctorCommand(id, request), ct);
        return result.Succeeded ? Ok(result.Value) : Rejected(result);
    }

    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorDto> Deactivate(Guid id, CancellationToken ct) => sender.Send(new SetDoctorActiveCommand(id, false), ct);

    [HttpPost("{id:guid}/reactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorDto> Reactivate(Guid id, CancellationToken ct) => sender.Send(new SetDoctorActiveCommand(id, true), ct);

    [HttpGet("{id:guid}/schedule")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorScheduleDto> Schedule(Guid id, CancellationToken ct) => sender.Send(new GetDoctorScheduleQuery(id), ct);

    /// <summary>Replaces the doctor's weekly hours. An empty list means they take no bookings.</summary>
    [HttpPut("{id:guid}/schedule/weekly")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorScheduleDto> SaveWeeklyHours(Guid id, SaveWeeklyHoursRequest request, CancellationToken ct) =>
        sender.Send(new SaveWeeklyHoursCommand(id, request), ct);

    [HttpPost("{id:guid}/leave")]
    [ProducesResponseType<AddLeaveResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddLeave(Guid id, AddLeaveRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new AddLeaveCommand(id, request), ct));

    [HttpDelete("{id:guid}/leave/{leaveId:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DoctorScheduleDto> RemoveLeave(Guid id, Guid leaveId, CancellationToken ct) =>
        sender.Send(new RemoveLeaveCommand(id, leaveId), ct);
}
