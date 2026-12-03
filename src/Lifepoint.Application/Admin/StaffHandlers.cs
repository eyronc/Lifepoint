using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Shared.Admin;
using MediatR;

namespace Lifepoint.Application.Admin;

public sealed record ListStaffQuery(string? Search, bool IncludeInactive, int Page, int PageSize) : IRequest<PagedResult<StaffDto>>;

public sealed record CreateStaffCommand(CreateStaffRequest Request) : IRequest<Result<StaffDto>>;

public sealed record UpdateStaffCommand(Guid Id, UpdateStaffRequest Request) : IRequest<Result<StaffDto>>;

/// <summary>Deactivating locks the staff account; reactivating unlocks it.</summary>
public sealed record SetStaffActiveCommand(Guid Id, bool Active) : IRequest<StaffDto>;

/// <summary>
/// Staff accounts have no profile table; they are Identity users in the Staff role. Every command first checks
/// the id belongs to a Staff account, so these endpoints can't edit or lock doctors, patients or admins.
/// </summary>
internal sealed class StaffHandlers(IIdentityService identity) :
    IRequestHandler<ListStaffQuery, PagedResult<StaffDto>>,
    IRequestHandler<CreateStaffCommand, Result<StaffDto>>,
    IRequestHandler<UpdateStaffCommand, Result<StaffDto>>,
    IRequestHandler<SetStaffActiveCommand, StaffDto>
{
    public Task<PagedResult<StaffDto>> Handle(ListStaffQuery query, CancellationToken ct) =>
        identity.ListStaffAsync(query.Search, query.IncludeInactive, query.Page, query.PageSize, ct);

    public Task<Result<StaffDto>> Handle(CreateStaffCommand command, CancellationToken ct) =>
        identity.CreateStaffAsync(command.Request, ct);

    public async Task<Result<StaffDto>> Handle(UpdateStaffCommand command, CancellationToken ct)
    {
        await FindAsync(command.Id, ct);
        var updated = await identity.UpdateAccountAsync(
            command.Id, command.Request.FullName.Trim(), command.Request.Email.Trim(), ct);
        return updated.Succeeded
            ? Result<StaffDto>.Success(await FindAsync(command.Id, ct))
            : Result<StaffDto>.Failure([.. updated.Errors]);
    }

    public async Task<StaffDto> Handle(SetStaffActiveCommand command, CancellationToken ct)
    {
        await FindAsync(command.Id, ct);
        await identity.SetAccountEnabledAsync(command.Id, command.Active, ct);
        return await FindAsync(command.Id, ct);
    }

    private async Task<StaffDto> FindAsync(Guid id, CancellationToken ct) =>
        await identity.GetStaffAsync(id, ct) ?? throw new NotFoundException("Staff account", id);
}
