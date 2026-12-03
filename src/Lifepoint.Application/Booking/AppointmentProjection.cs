using System.Linq.Expressions;
using Lifepoint.Domain.Entities;
using Lifepoint.Domain.Enums;
using Lifepoint.Shared.Booking;

namespace Lifepoint.Application.Booking;

/// <summary>One translation from the Appointment entity to the DTO every portal shows.</summary>
public static class AppointmentProjection
{
    // The enum columns are stored as text, so the mapping must not be translated to SQL: EF evaluates these
    // methods in memory on the values it read. Shared enums mirror the domain enums name-for-name (a unit test
    // guards this).
    public static readonly Expression<Func<Appointment, AppointmentDto>> ToDto = a => new AppointmentDto(
        a.Id,
        a.DoctorId,
        a.Doctor!.FullName,
        a.Doctor.Specialty!.Name,
        a.PatientId,
        a.Patient!.FullName,
        a.StartsAt,
        a.EndsAt,
        ToVisitType(a.Type),
        ToVisitStatus(a.Status),
        a.Reason,
        a.Prescription != null,
        a.PatientReadyAt != null);

    public static VisitType ToVisitType(AppointmentType type) => Enum.Parse<VisitType>(type.ToString());

    public static VisitStatus ToVisitStatus(AppointmentStatus status) => Enum.Parse<VisitStatus>(status.ToString());

    public static IQueryable<AppointmentDto> SelectDto(this IQueryable<Appointment> query) => query.Select(ToDto);
}
