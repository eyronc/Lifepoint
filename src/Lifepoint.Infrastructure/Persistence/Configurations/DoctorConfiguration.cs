using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lifepoint.Infrastructure.Persistence.Configurations;

internal sealed class SpecialtyConfiguration : IEntityTypeConfiguration<Specialty>
{
    public void Configure(EntityTypeBuilder<Specialty> b)
    {
        b.Property(s => s.Name).HasMaxLength(100).IsRequired();
        b.HasIndex(s => s.Name).IsUnique();
    }
}

internal sealed class DoctorProfileConfiguration : IEntityTypeConfiguration<DoctorProfile>
{
    public void Configure(EntityTypeBuilder<DoctorProfile> b)
    {
        b.ToTable("Doctors");
        b.Property(d => d.FullName).HasMaxLength(150).IsRequired();
        b.Property(d => d.LicenseNumber).HasMaxLength(50).IsRequired();
        b.HasIndex(d => d.UserId).IsUnique();
        b.HasIndex(d => d.LicenseNumber).IsUnique();
        b.HasOne<ApplicationUser>().WithOne().HasForeignKey<DoctorProfile>(d => d.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(d => d.Specialty).WithMany().HasForeignKey(d => d.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(d => d.Schedule).WithOne().HasForeignKey(r => r.DoctorId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(d => d.Leave).WithOne().HasForeignKey(l => l.DoctorId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(d => d.Schedule).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(d => d.Leave).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class WeeklyScheduleRuleConfiguration : IEntityTypeConfiguration<WeeklyScheduleRule>
{
    public void Configure(EntityTypeBuilder<WeeklyScheduleRule> b)
    {
        b.ToTable("ScheduleRules", t =>
        {
            t.HasCheckConstraint("CK_ScheduleRules_EndAfterStart", "\"End\" > \"Start\"");
            t.HasCheckConstraint("CK_ScheduleRules_SlotMinutes", "\"SlotMinutes\" BETWEEN 5 AND 240");
        });
        b.HasIndex(r => new { r.DoctorId, r.Day });
    }
}

internal sealed class LeaveBlockConfiguration : IEntityTypeConfiguration<LeaveBlock>
{
    public void Configure(EntityTypeBuilder<LeaveBlock> b)
    {
        b.ToTable("LeaveBlocks", t => t.HasCheckConstraint("CK_LeaveBlocks_EndAfterStart", "\"EndsAt\" > \"StartsAt\""));
        b.Property(l => l.Reason).HasMaxLength(250);
        b.HasIndex(l => new { l.DoctorId, l.StartsAt });
    }
}
