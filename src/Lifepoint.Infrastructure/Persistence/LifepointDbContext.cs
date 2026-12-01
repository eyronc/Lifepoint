using Lifepoint.Application.Abstractions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Lifepoint.Infrastructure.Persistence;

public sealed class LifepointDbContext(DbContextOptions<LifepointDbContext> options, IDataProtectionProvider dataProtection)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IApplicationDbContext, IDataProtectionKeyContext
{
    /// <summary>Purpose string for at-rest PHI encryption. Changing it makes existing ciphertext unreadable.</summary>
    public const string PhiProtectionPurpose = "Lifepoint.PHI.v1";

    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<PatientProfile> Patients => Set<PatientProfile>();
    public DbSet<DoctorProfile> Doctors => Set<DoctorProfile>();
    public DbSet<WeeklyScheduleRule> ScheduleRules => Set<WeeklyScheduleRule>();
    public DbSet<LeaveBlock> LeaveBlocks => Set<LeaveBlock>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ClinicalNote> ClinicalNotes => Set<ClinicalNote>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<AuditEntry> AuditTrail => Set<AuditEntry>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    internal IDataProtector PhiProtector { get; } = dataProtection.CreateProtector(PhiProtectionPurpose);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasPostgresExtension("btree_gist");
        builder.ApplyConfigurationsFromAssembly(typeof(LifepointDbContext).Assembly);
        builder.Entity<PatientProfile>().Property(p => p.MedicalHistory).HasConversion(new ProtectedStringConverter(PhiProtector));

        foreach (var entity in builder.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
        {
            builder.Entity(entity.ClrType).Ignore(nameof(Entity.DomainEvents));
            builder.Entity(entity.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
        }
    }
}
