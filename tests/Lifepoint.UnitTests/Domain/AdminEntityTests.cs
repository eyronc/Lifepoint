using FluentAssertions;
using Lifepoint.Domain.Common;
using Lifepoint.Domain.Entities;

namespace Lifepoint.UnitTests.Domain;

public class AdminEntityTests
{
    [Fact]
    public void New_specialty_is_active_and_trimmed()
    {
        var specialty = new Specialty("  Cardiology ");

        specialty.Name.Should().Be("Cardiology");
        specialty.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Specialty_rename_trims_and_rejects_blank()
    {
        var specialty = new Specialty("Cardiology");

        specialty.Rename(" Pediatrics ");
        specialty.Name.Should().Be("Pediatrics");
        specialty.Invoking(s => s.Rename("   ")).Should().Throw<ArgumentException>();
        specialty.Name.Should().Be("Pediatrics");
    }

    [Fact]
    public void Specialty_can_be_deactivated_and_reactivated()
    {
        var specialty = new Specialty("Cardiology");

        specialty.Deactivate();
        specialty.IsActive.Should().BeFalse();
        specialty.Reactivate();
        specialty.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Doctor_update_replaces_details_and_trims()
    {
        var doctor = new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-1");
        var specialty = Guid.NewGuid();

        doctor.UpdateDetails("  Dr. Ana Reyes ", specialty, " PRC-2 ");

        doctor.FullName.Should().Be("Dr. Ana Reyes");
        doctor.SpecialtyId.Should().Be(specialty);
        doctor.LicenseNumber.Should().Be("PRC-2");
    }

    [Fact]
    public void Doctor_requires_a_specialty()
    {
        var act = () => new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.Empty, "PRC-1");

        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("", "PRC-1")]
    [InlineData("Dr. Reyes", " ")]
    public void Doctor_update_rejects_blank_name_or_license(string name, string license)
    {
        var doctor = new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-1");

        doctor.Invoking(d => d.UpdateDetails(name, Guid.NewGuid(), license)).Should().Throw<ArgumentException>();
        doctor.FullName.Should().Be("Dr. Reyes");
    }

    [Fact]
    public void Doctor_can_be_deactivated_and_reactivated()
    {
        var doctor = new DoctorProfile(Guid.NewGuid(), "Dr. Reyes", Guid.NewGuid(), "PRC-1");
        doctor.IsActive.Should().BeTrue();

        doctor.Deactivate();
        doctor.IsActive.Should().BeFalse();
        doctor.Reactivate();
        doctor.IsActive.Should().BeTrue();
    }
}
