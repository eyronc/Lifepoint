using Lifepoint.Application.Admin;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

[Route("api/admin/staff")]
public sealed class AdminStaffController(ISender sender) : AdminControllerBase
{
    [HttpGet]
    public Task<PagedResult<StaffDto>> List(
        string? search, bool includeInactive = false, int page = 1, int pageSize = AdminPaging.DefaultPageSize, CancellationToken ct = default) =>
        sender.Send(new ListStaffQuery(search, includeInactive, page, pageSize), ct);

    [HttpPost]
    [ProducesResponseType<StaffDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateStaffRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateStaffCommand(request), ct);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Rejected(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<StaffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, UpdateStaffRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateStaffCommand(id, request), ct);
        return result.Succeeded ? Ok(result.Value) : Rejected(result);
    }

    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffDto> Deactivate(Guid id, CancellationToken ct) => sender.Send(new SetStaffActiveCommand(id, false), ct);

    [HttpPost("{id:guid}/reactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffDto> Reactivate(Guid id, CancellationToken ct) => sender.Send(new SetStaffActiveCommand(id, true), ct);
}
