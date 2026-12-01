using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lifepoint.Infrastructure.Persistence.Configurations;

internal sealed class PatientProfileConfiguration : IEntityTypeConfiguration<PatientProfile>
{
    public void Configure(EntityTypeBuilder<PatientProfile> b)
    {
        b.ToTable("Patients");
        b.Property(p => p.FullName).HasMaxLength(150).IsRequired();
        b.Property(p => p.PhoneNumber).HasMaxLength(32);
        // Ciphertext column. The Data Protection converter is attached in LifepointDbContext.OnModelCreating,
        // because it needs the context's injected protector.
        b.Property(p => p.MedicalHistory).HasColumnName("MedicalHistoryEncrypted");
        b.HasIndex(p => p.UserId).IsUnique();
        b.HasOne<ApplicationUser>().WithOne().HasForeignKey<PatientProfile>(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
