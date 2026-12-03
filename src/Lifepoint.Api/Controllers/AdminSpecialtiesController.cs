using Lifepoint.Application.Admin;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Lifepoint.Api.Controllers;

[Route("api/admin/specialties")]
public sealed class AdminSpecialtiesController(ISender sender) : AdminControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SpecialtyDto>> List(string? search, bool includeInactive = false, CancellationToken ct = default) =>
        sender.Send(new ListSpecialtiesQuery(search, includeInactive), ct);

    [HttpPost]
    [ProducesResponseType<SpecialtyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(SaveSpecialtyRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateSpecialtyCommand(request), ct);
        return result.Succeeded ? StatusCode(StatusCodes.Status201Created, result.Value) : Rejected(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<SpecialtyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Rename(Guid id, SaveSpecialtyRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new RenameSpecialtyCommand(id, request), ct);
        return result.Succeeded ? Ok(result.Value) : Rejected(result);
    }

    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SpecialtyDto> Deactivate(Guid id, CancellationToken ct) => sender.Send(new SetSpecialtyActiveCommand(id, false), ct);

    [HttpPost("{id:guid}/reactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SpecialtyDto> Reactivate(Guid id, CancellationToken ct) => sender.Send(new SetSpecialtyActiveCommand(id, true), ct);
}
