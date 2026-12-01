using Lifepoint.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lifepoint.Infrastructure.Persistence.Configurations;

internal sealed class ClinicalNoteConfiguration : IEntityTypeConfiguration<ClinicalNote>
{
    public void Configure(EntityTypeBuilder<ClinicalNote> b)
    {
        b.HasIndex(n => n.AppointmentId).IsUnique();
    }
}

internal sealed class PrescriptionConfiguration : IEntityTypeConfiguration<Prescription>
{
    public void Configure(EntityTypeBuilder<Prescription> b)
    {
        b.HasIndex(p => p.AppointmentId).IsUnique();
        b.HasMany(p => p.Items).WithOne().HasForeignKey(i => i.PrescriptionId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(p => p.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PrescriptionItemConfiguration : IEntityTypeConfiguration<PrescriptionItem>
{
    public void Configure(EntityTypeBuilder<PrescriptionItem> b)
    {
        b.Property(i => i.Drug).HasMaxLength(200).IsRequired();
        b.Property(i => i.Dosage).HasMaxLength(100).IsRequired();
        b.Property(i => i.Frequency).HasMaxLength(100);
        b.Property(i => i.Duration).HasMaxLength(100);
        b.Property(i => i.Instructions).HasMaxLength(500);
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.ToTable("AuditTrail");
        b.Property(a => a.Id).UseIdentityAlwaysColumn();
        b.Property(a => a.Action).HasConversion<string>().HasMaxLength(10);
        b.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
        b.Property(a => a.EntityId).HasMaxLength(64).IsRequired();
        b.HasIndex(a => new { a.EntityName, a.EntityId });
        b.HasIndex(a => a.At);
    }
}
