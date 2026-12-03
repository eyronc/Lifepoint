namespace Lifepoint.Shared.Auth;

public static class Roles
{
    public const string Patient = "Patient";
    public const string Doctor = "Doctor";
    public const string Admin = "Admin";

    /// <summary>Front desk: walk-ins, check-in, the shared calendar and patient records.</summary>
    public const string Staff = "Staff";

    /// <summary>Roles that can run the front desk. Admins can stand in for Staff.</summary>
    public const string FrontDesk = Staff + "," + Admin;

    public static readonly IReadOnlyList<string> All = [Patient, Doctor, Admin, Staff];
}
