namespace Lifepoint.Shared.Auth;

public sealed class RegisterPatientRequest
{
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public DateOnly? DateOfBirth { get; set; }
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
}
