using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Lifepoint.Infrastructure.Persistence.Configurations;
using Npgsql;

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

    /// <remarks>
    /// EF Core builds the model once per process and caches it, so the PHI converter keeps the protector of the
    /// first context created. That is safe because the app has one root container with a singleton
    /// IDataProtectionProvider; tests must share one container too (see the integration-test fixture).
    /// </remarks>
    internal IDataProtector PhiProtector { get; } = dataProtection.CreateProtector(PhiProtectionPurpose);

    /// <summary>Turns a double-booking rejected by the exclusion constraints into a <see cref="SlotTakenException"/>.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } pg)
        {
            throw new SlotTakenException(patientConflict: pg.ConstraintName == AppointmentConstraints.PatientNoOverlap, ex);
        }
    }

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
