using Lifepoint.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lifepoint.Infrastructure.Persistence.Configurations;

/// <remarks>
/// Double-booking protection lives in the database, not only in code: the initial migration adds
/// GiST exclusion constraints on tstzrange("StartsAt","EndsAt") per doctor and per patient,
/// ignoring cancelled appointments. See <c>AppointmentConstraints</c>.
/// </remarks>
internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> b)
    {
        b.ToTable("Appointments", t => t.HasCheckConstraint("CK_Appointments_EndAfterStart", "\"EndsAt\" > \"StartsAt\""));
        b.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Reason).HasMaxLength(500);
        b.Property(a => a.Version).IsRowVersion();
        b.Ignore(a => a.Slot);

        b.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Patient).WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.ClinicalNote).WithOne().HasForeignKey<ClinicalNote>(n => n.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Prescription).WithOne().HasForeignKey<Prescription>(p => p.AppointmentId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(a => new { a.DoctorId, a.StartsAt });
        b.HasIndex(a => new { a.PatientId, a.StartsAt });
        b.HasIndex(a => new { a.Status, a.StartsAt });
    }
}

public static class AppointmentConstraints
{
    public const string DoctorNoOverlap = "EX_Appointments_Doctor_NoOverlap";
    public const string PatientNoOverlap = "EX_Appointments_Patient_NoOverlap";

    internal static string CreateSql(string name, string column) => $"""
        ALTER TABLE "Appointments" ADD CONSTRAINT "{name}"
        EXCLUDE USING gist ("{column}" WITH =, tstzrange("StartsAt", "EndsAt", '[)') WITH &&)
        WHERE ("Status" <> 'Cancelled');
        """;

    internal static string DropSql(string name) => $"""ALTER TABLE "Appointments" DROP CONSTRAINT IF EXISTS "{name}";""";
}
