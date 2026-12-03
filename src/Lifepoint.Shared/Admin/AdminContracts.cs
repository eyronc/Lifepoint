namespace Lifepoint.Shared.Admin;

public sealed record SpecialtyDto(Guid Id, string Name, bool IsActive, int DoctorCount);

/// <summary>Add or rename a specialty. Mutable so it can bind directly to a Blazor EditForm.</summary>
public sealed class SaveSpecialtyRequest
{
    public string Name { get; set; } = "";
}

public sealed record DoctorDto(
    Guid Id,
    string FullName,
    string Username,
    string Email,
    Guid SpecialtyId,
    string SpecialtyName,
    string LicenseNumber,
    bool IsActive);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int PageCount => Total == 0 ? 1 : (Total + PageSize - 1) / PageSize;
}

/// <summary>Creates the doctor's profile and their Doctor sign-in account in one step.</summary>
public sealed class CreateDoctorRequest
{
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public Guid? SpecialtyId { get; set; }
    public string LicenseNumber { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
}

/// <summary>Edits a doctor. The username and password are not editable here.</summary>
public sealed class UpdateDoctorRequest
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public Guid? SpecialtyId { get; set; }
    public string LicenseNumber { get; set; } = "";
}

public static class AdminPaging
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;
}

public sealed record StaffDto(Guid Id, string FullName, string Username, string Email, bool IsActive);

/// <summary>Creates a front-desk (Staff) sign-in account.</summary>
public sealed class CreateStaffRequest
{
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
}

/// <summary>Edits a staff account. The username and password are not editable here.</summary>
public sealed class UpdateStaffRequest
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
}
