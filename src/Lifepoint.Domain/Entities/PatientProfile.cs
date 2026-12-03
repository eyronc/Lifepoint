using Lifepoint.Domain.Common;

namespace Lifepoint.Domain.Entities;

public sealed class PatientProfile : Entity, IAuditable
{
    private PatientProfile() { }

    public PatientProfile(Guid userId, string fullName, DateOnly dateOfBirth)
    {
        UserId = userId;
        UpdateDetails(fullName, dateOfBirth);
    }

    public void UpdateDetails(string fullName, DateOnly dateOfBirth)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        FullName = fullName.Trim();
        DateOfBirth = dateOfBirth;
    }

    /// <summary>The ASP.NET Core Identity user that owns this profile.</summary>
    public Guid UserId { get; private set; }
    public string FullName { get; private set; } = null!;
    public DateOnly DateOfBirth { get; private set; }
    public string? PhoneNumber { get; set; }

    /// <summary>Free-text medical history. Encrypted at rest by the persistence layer.</summary>
    public string? MedicalHistory { get; set; }
}
