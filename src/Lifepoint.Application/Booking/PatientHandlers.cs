using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared.Booking;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Booking;

public sealed record GetMyPatientProfileQuery : IRequest<PatientProfileDto>;

public sealed record UpdateMyPatientProfileCommand(UpdatePatientProfileRequest Request) : IRequest<Result<PatientProfileDto>>;

public sealed record BookMyAppointmentCommand(BookAppointmentRequest Request) : IRequest<AppointmentDto>;

public sealed record ListMyAppointmentsQuery(AppointmentScope Scope) : IRequest<IReadOnlyList<AppointmentDto>>;

public sealed record GetMyAppointmentQuery(Guid Id) : IRequest<AppointmentDto>;

/// <summary>Patients can cancel their own visit until it starts, unless it is already under way.</summary>
public sealed record CancelMyAppointmentCommand(Guid Id) : IRequest<AppointmentDto>;

/// <summary>"I'm ready": the online check-in of the patient's own video visit (see Appointment.JoinWaitingRoom).</summary>
public sealed record JoinWaitingRoomCommand(Guid Id) : IRequest<AppointmentDto>;

/// <summary>Everything a signed-in patient does to their own data. The patient is always the current user.</summary>
internal sealed class PatientHandlers(
    IApplicationDbContext db, ICurrentUser currentUser, IIdentityService identity, AppointmentBooker booker, TimeProvider clock) :
    IRequestHandler<GetMyPatientProfileQuery, PatientProfileDto>,
    IRequestHandler<UpdateMyPatientProfileCommand, Result<PatientProfileDto>>,
    IRequestHandler<BookMyAppointmentCommand, AppointmentDto>,
    IRequestHandler<ListMyAppointmentsQuery, IReadOnlyList<AppointmentDto>>,
    IRequestHandler<GetMyAppointmentQuery, AppointmentDto>,
    IRequestHandler<CancelMyAppointmentCommand, AppointmentDto>,
    IRequestHandler<JoinWaitingRoomCommand, AppointmentDto>
{
    public async Task<PatientProfileDto> Handle(GetMyPatientProfileQuery query, CancellationToken ct) =>
        await ToDtoAsync(await CurrentPatientAsync(ct), ct);

    public async Task<Result<PatientProfileDto>> Handle(UpdateMyPatientProfileCommand command, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        var r = command.Request;
        patient.UpdateDetails(r.FullName, r.DateOfBirth!.Value);
        patient.PhoneNumber = string.IsNullOrWhiteSpace(r.PhoneNumber) ? null : r.PhoneNumber.Trim();
        patient.MedicalHistory = string.IsNullOrWhiteSpace(r.MedicalHistory) ? null : r.MedicalHistory.Trim();

        // Keep the sign-in account's display name in step. Saves the profile in the same SaveChanges.
        var userId = patient.UserId!.Value; // the current patient always has an account
        var account = (await identity.GetAccountsAsync([userId], ct)).GetValueOrDefault(userId);
        var updated = await identity.UpdateAccountAsync(userId, patient.FullName, account?.Email ?? "", ct);
        if (!updated.Succeeded)
            return Result<PatientProfileDto>.Failure([.. updated.Errors]);
        await db.SaveChangesAsync(ct);

        return Result<PatientProfileDto>.Success(await ToDtoAsync(patient, ct));
    }

    public async Task<AppointmentDto> Handle(BookMyAppointmentCommand command, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        var r = command.Request;
        var appointment = await booker.BookAsync(r.DoctorId!.Value, patient.Id, r.StartsAt!.Value, r.Type, r.Reason, ct);
        return await db.Appointments.AsNoTracking().Where(a => a.Id == appointment.Id).SelectDto().FirstAsync(ct);
    }

    public async Task<IReadOnlyList<AppointmentDto>> Handle(ListMyAppointmentsQuery query, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        var now = clock.GetUtcNow();
        var mine = db.Appointments.AsNoTracking().Where(a => a.PatientId == patient.Id);

        // Upcoming: not finished yet. Past: ended, or closed (completed, cancelled, no-show) regardless of time.
        var closed = new[] { AppointmentStatus.Completed, AppointmentStatus.Cancelled, AppointmentStatus.NoShow };
        return query.Scope == AppointmentScope.Upcoming
            ? await mine.Where(a => a.EndsAt > now && !closed.Contains(a.Status)).OrderBy(a => a.StartsAt).SelectDto().ToListAsync(ct)
            : await mine.Where(a => a.EndsAt <= now || closed.Contains(a.Status)).OrderByDescending(a => a.StartsAt).Take(100).SelectDto().ToListAsync(ct);
    }

    public async Task<AppointmentDto> Handle(GetMyAppointmentQuery query, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        return await db.Appointments.AsNoTracking().Where(a => a.Id == query.Id && a.PatientId == patient.Id).SelectDto().FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Appointment", query.Id);
    }

    public async Task<AppointmentDto> Handle(CancelMyAppointmentCommand command, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == command.Id && a.PatientId == patient.Id, ct)
            ?? throw new NotFoundException("Appointment", command.Id);
        if (appointment.StartsAt <= clock.GetUtcNow())
            throw new Domain.Common.DomainException("This visit has already started. Contact the clinic to change it.");

        appointment.Cancel();
        await db.SaveChangesAsync(ct);
        return await db.Appointments.AsNoTracking().Where(a => a.Id == appointment.Id).SelectDto().FirstAsync(ct);
    }

    public async Task<AppointmentDto> Handle(JoinWaitingRoomCommand command, CancellationToken ct)
    {
        var patient = await CurrentPatientAsync(ct);
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == command.Id && a.PatientId == patient.Id, ct)
            ?? throw new NotFoundException("Appointment", command.Id);

        appointment.JoinWaitingRoom(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await db.Appointments.AsNoTracking().Where(a => a.Id == appointment.Id).SelectDto().FirstAsync(ct);
    }

    private async Task<PatientProfile> CurrentPatientAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in as a patient.");
        return await db.Patients.FirstOrDefaultAsync(p => p.UserId == userId, ct)
            ?? throw new ForbiddenException("This account has no patient record.");
    }

    private async Task<PatientProfileDto> ToDtoAsync(PatientProfile p, CancellationToken ct)
    {
        var account = p.UserId is { } userId ? (await identity.GetAccountsAsync([userId], ct)).GetValueOrDefault(userId) : null;
        return new PatientProfileDto(p.Id, p.FullName, p.DateOfBirth, p.PhoneNumber, p.MedicalHistory, account?.Email, account?.Username);
    }
}
