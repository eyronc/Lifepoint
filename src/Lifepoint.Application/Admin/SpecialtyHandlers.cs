using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Admin;

/// <summary>Specialties ordered by name. <paramref name="Search"/> matches anywhere in the name, ignoring case.</summary>
public sealed record ListSpecialtiesQuery(string? Search, bool IncludeInactive) : IRequest<IReadOnlyList<SpecialtyDto>>;

public sealed record CreateSpecialtyCommand(SaveSpecialtyRequest Request) : IRequest<Result<SpecialtyDto>>;

public sealed record RenameSpecialtyCommand(Guid Id, SaveSpecialtyRequest Request) : IRequest<Result<SpecialtyDto>>;

public sealed record SetSpecialtyActiveCommand(Guid Id, bool Active) : IRequest<SpecialtyDto>;

internal sealed class SpecialtyHandlers(IApplicationDbContext db) :
    IRequestHandler<ListSpecialtiesQuery, IReadOnlyList<SpecialtyDto>>,
    IRequestHandler<CreateSpecialtyCommand, Result<SpecialtyDto>>,
    IRequestHandler<RenameSpecialtyCommand, Result<SpecialtyDto>>,
    IRequestHandler<SetSpecialtyActiveCommand, SpecialtyDto>
{
    public async Task<IReadOnlyList<SpecialtyDto>> Handle(ListSpecialtiesQuery query, CancellationToken ct)
    {
        var specialties = db.Specialties.AsNoTracking();
        if (!query.IncludeInactive)
            specialties = specialties.Where(s => s.IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            specialties = specialties.Where(s => s.Name.ToLower().Contains(term));
        }

        return await specialties
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyDto(s.Id, s.Name, s.IsActive, db.Doctors.Count(d => d.SpecialtyId == s.Id)))
            .ToListAsync(ct);
    }

    public async Task<Result<SpecialtyDto>> Handle(CreateSpecialtyCommand command, CancellationToken ct)
    {
        var name = command.Request.Name.Trim();
        if (await NameTakenAsync(name, exceptId: null, ct))
            return Result<SpecialtyDto>.Failure($"A specialty named '{name}' already exists.");

        var specialty = new Specialty(name);
        db.Specialties.Add(specialty);
        await db.SaveChangesAsync(ct);
        return Result<SpecialtyDto>.Success(new SpecialtyDto(specialty.Id, specialty.Name, specialty.IsActive, 0));
    }

    public async Task<Result<SpecialtyDto>> Handle(RenameSpecialtyCommand command, CancellationToken ct)
    {
        var specialty = await FindAsync(command.Id, ct);
        var name = command.Request.Name.Trim();
        if (await NameTakenAsync(name, exceptId: specialty.Id, ct))
            return Result<SpecialtyDto>.Failure($"A specialty named '{name}' already exists.");

        specialty.Rename(name);
        await db.SaveChangesAsync(ct);
        return Result<SpecialtyDto>.Success(await ToDtoAsync(specialty, ct));
    }

    public async Task<SpecialtyDto> Handle(SetSpecialtyActiveCommand command, CancellationToken ct)
    {
        var specialty = await FindAsync(command.Id, ct);
        if (command.Active) specialty.Reactivate();
        else specialty.Deactivate();
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(specialty, ct);
    }

    private async Task<Specialty> FindAsync(Guid id, CancellationToken ct) =>
        await db.Specialties.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Specialty", id);

    // Case-insensitive, so "cardiology" can't sit next to "Cardiology". The unique index is the backstop.
    private Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var lowered = name.ToLower();
        return db.Specialties.AnyAsync(s => s.Name.ToLower() == lowered && s.Id != exceptId, ct);
    }

    private async Task<SpecialtyDto> ToDtoAsync(Specialty s, CancellationToken ct) =>
        new(s.Id, s.Name, s.IsActive, await db.Doctors.CountAsync(d => d.SpecialtyId == s.Id, ct));
}
