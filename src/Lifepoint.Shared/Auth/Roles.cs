namespace Lifepoint.Shared.Auth;

public static class Roles
{
    public const string Patient = "Patient";
    public const string Doctor = "Doctor";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Patient, Doctor, Admin];
}
