using Lifepoint.Application.Abstractions;
using Lifepoint.Shared.Booking;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Booking;

/// <summary>Active specialties that have at least one active doctor, for the booking flow.</summary>
public sealed record ListBookableSpecialtiesQuery : IRequest<IReadOnlyList<SpecialtyOption>>;

/// <summary>Active doctors, optionally of one specialty and/or matching a name.</summary>
public sealed record ListBookableDoctorsQuery(Guid? SpecialtyId, string? Search) : IRequest<IReadOnlyList<DoctorOption>>;

internal sealed class CatalogHandlers(IApplicationDbContext db) :
    IRequestHandler<ListBookableSpecialtiesQuery, IReadOnlyList<SpecialtyOption>>,
    IRequestHandler<ListBookableDoctorsQuery, IReadOnlyList<DoctorOption>>
{
    public async Task<IReadOnlyList<SpecialtyOption>> Handle(ListBookableSpecialtiesQuery query, CancellationToken ct) =>
        await db.Specialties.AsNoTracking()
            .Where(s => s.IsActive && db.Doctors.Any(d => d.SpecialtyId == s.Id && d.IsActive))
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyOption(s.Id, s.Name, db.Doctors.Count(d => d.SpecialtyId == s.Id && d.IsActive)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DoctorOption>> Handle(ListBookableDoctorsQuery query, CancellationToken ct)
    {
        var doctors = db.Doctors.AsNoTracking().Where(d => d.IsActive);
        if (query.SpecialtyId is { } specialtyId)
            doctors = doctors.Where(d => d.SpecialtyId == specialtyId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            doctors = doctors.Where(d => d.FullName.ToLower().Contains(term));
        }

        return await doctors
            .OrderBy(d => d.FullName)
            .Select(d => new DoctorOption(d.Id, d.FullName, d.SpecialtyId, d.Specialty!.Name))
            .Take(200)
            .ToListAsync(ct);
    }
}
