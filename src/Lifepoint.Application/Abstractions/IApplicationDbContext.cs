using Lifepoint.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Application.Abstractions;

public interface IApplicationDbContext
{
    DbSet<Specialty> Specialties { get; }
    DbSet<PatientProfile> Patients { get; }
    DbSet<DoctorProfile> Doctors { get; }
    DbSet<WeeklyScheduleRule> ScheduleRules { get; }
    DbSet<LeaveBlock> LeaveBlocks { get; }
    DbSet<Appointment> Appointments { get; }
    DbSet<ClinicalNote> ClinicalNotes { get; }
    DbSet<Prescription> Prescriptions { get; }
    DbSet<AuditEntry> AuditTrail { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
