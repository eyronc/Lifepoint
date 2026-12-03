using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Shared.Admin;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Admin;

/// <summary>
/// Doctors ordered by name. <paramref name="Search"/> matches the name, license number or specialty, ignoring case.
/// </summary>
public sealed record ListDoctorsQuery(string? Search, Guid? SpecialtyId, bool IncludeInactive, int Page, int PageSize)
    : IRequest<PagedResult<DoctorDto>>;

public sealed record GetDoctorQuery(Guid Id) : IRequest<DoctorDto>;

public sealed record CreateDoctorCommand(CreateDoctorRequest Request) : IRequest<Result<DoctorDto>>;

public sealed record UpdateDoctorCommand(Guid Id, UpdateDoctorRequest Request) : IRequest<Result<DoctorDto>>;

/// <summary>Deactivating also locks the doctor's sign-in account; reactivating unlocks it.</summary>
public sealed record SetDoctorActiveCommand(Guid Id, bool Active) : IRequest<DoctorDto>;

internal sealed class DoctorHandlers(IApplicationDbContext db, IIdentityService identity) :
    IRequestHandler<ListDoctorsQuery, PagedResult<DoctorDto>>,
    IRequestHandler<GetDoctorQuery, DoctorDto>,
    IRequestHandler<CreateDoctorCommand, Result<DoctorDto>>,
    IRequestHandler<UpdateDoctorCommand, Result<DoctorDto>>,
    IRequestHandler<SetDoctorActiveCommand, DoctorDto>
{
    public async Task<PagedResult<DoctorDto>> Handle(ListDoctorsQuery query, CancellationToken ct)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, AdminPaging.MaxPageSize);
        var page = Math.Max(query.Page, 1);

        var doctors = db.Doctors.AsNoTracking();
        if (!query.IncludeInactive)
            doctors = doctors.Where(d => d.IsActive);
        if (query.SpecialtyId is { } specialtyId)
            doctors = doctors.Where(d => d.SpecialtyId == specialtyId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            doctors = doctors.Where(d =>
                d.FullName.ToLower().Contains(term) ||
                d.LicenseNumber.ToLower().Contains(term) ||
                d.Specialty!.Name.ToLower().Contains(term));
        }

        var total = await doctors.CountAsync(ct);
        var rows = await doctors
            .OrderBy(d => d.FullName).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new { d.Id, d.UserId, d.FullName, d.SpecialtyId, SpecialtyName = d.Specialty!.Name, d.LicenseNumber, d.IsActive })
            .ToListAsync(ct);

        var accounts = await identity.GetAccountsAsync(rows.Select(r => r.UserId).ToArray(), ct);
        var items = rows.Select(r =>
        {
            var account = accounts.GetValueOrDefault(r.UserId);
            return new DoctorDto(r.Id, r.FullName, account?.Username ?? "", account?.Email ?? "",
                r.SpecialtyId, r.SpecialtyName, r.LicenseNumber, r.IsActive);
        }).ToList();

        return new PagedResult<DoctorDto>(items, total, page, pageSize);
    }

    public async Task<DoctorDto> Handle(GetDoctorQuery query, CancellationToken ct) =>
        await ToDtoAsync(await FindAsync(query.Id, ct), ct);

    public async Task<Result<DoctorDto>> Handle(CreateDoctorCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var errors = await CheckSpecialtyAndLicenseAsync(request.SpecialtyId!.Value, request.LicenseNumber, null, null, ct);
        if (errors.Length > 0)
            return Result<DoctorDto>.Failure(errors);

        var created = await identity.CreateDoctorAsync(request, ct);
        if (!created.Succeeded)
            return Result<DoctorDto>.Failure([.. created.Errors]);

        return Result<DoctorDto>.Success(await ToDtoAsync(await FindAsync(created.Value, ct), ct));
    }

    public async Task<Result<DoctorDto>> Handle(UpdateDoctorCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var doctor = await FindAsync(command.Id, ct);
        var errors = await CheckSpecialtyAndLicenseAsync(request.SpecialtyId!.Value, request.LicenseNumber, doctor.Id, doctor.SpecialtyId, ct);
        if (errors.Length > 0)
            return Result<DoctorDto>.Failure(errors);

        doctor.UpdateDetails(request.FullName, request.SpecialtyId!.Value, request.LicenseNumber);
        // Saves the profile change together with the account change, so a rejected email leaves both untouched.
        var account = await identity.UpdateAccountAsync(doctor.UserId, doctor.FullName, request.Email.Trim(), ct);
        if (!account.Succeeded)
            return Result<DoctorDto>.Failure([.. account.Errors]);

        return Result<DoctorDto>.Success(await ToDtoAsync(doctor, ct));
    }

    public async Task<DoctorDto> Handle(SetDoctorActiveCommand command, CancellationToken ct)
    {
        var doctor = await FindAsync(command.Id, ct);
        if (command.Active) doctor.Reactivate();
        else doctor.Deactivate();
        await identity.SetAccountEnabledAsync(doctor.UserId, command.Active, ct);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(doctor, ct);
    }

    private async Task<DoctorProfile> FindAsync(Guid id, CancellationToken ct) =>
        await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct)
        ?? throw new NotFoundException("Doctor", id);

    /// <summary>
    /// The specialty must exist and be active, unless the doctor already has it. License numbers are unique, ignoring case.
    /// </summary>
    private async Task<string[]> CheckSpecialtyAndLicenseAsync(
        Guid specialtyId, string licenseNumber, Guid? doctorId, Guid? currentSpecialtyId, CancellationToken ct)
    {
        var errors = new List<string>();

        var specialty = await db.Specialties.AsNoTracking().FirstOrDefaultAsync(s => s.Id == specialtyId, ct);
        if (specialty is null)
            errors.Add("The chosen specialty doesn't exist.");
        else if (!specialty.IsActive && specialtyId != currentSpecialtyId)
            errors.Add($"The specialty '{specialty.Name}' is inactive. Reactivate it or choose another.");

        var license = licenseNumber.Trim().ToLower();
        if (await db.Doctors.AnyAsync(d => d.LicenseNumber.ToLower() == license && d.Id != doctorId, ct))
            errors.Add($"Another doctor already has license number '{licenseNumber.Trim()}'.");

        return [.. errors];
    }

    private async Task<DoctorDto> ToDtoAsync(DoctorProfile d, CancellationToken ct)
    {
        // Looked up by id: after an edit the loaded Specialty navigation can still be the old one.
        var specialtyName = await db.Specialties.Where(s => s.Id == d.SpecialtyId).Select(s => s.Name).FirstAsync(ct);
        var accounts = await identity.GetAccountsAsync([d.UserId], ct);
        var account = accounts.GetValueOrDefault(d.UserId);
        return new DoctorDto(d.Id, d.FullName, account?.Username ?? "", account?.Email ?? "",
            d.SpecialtyId, specialtyName, d.LicenseNumber, d.IsActive);
    }
}
