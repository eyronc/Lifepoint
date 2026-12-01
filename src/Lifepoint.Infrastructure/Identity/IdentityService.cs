using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Shared.Auth;
using Microsoft.AspNetCore.Identity;

namespace Lifepoint.Infrastructure.Identity;

internal sealed class IdentityService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    LifepointDbContext db,
    JwtTokenIssuer tokens) : IIdentityService
{
    private const string InvalidCredentials = "Invalid username or password.";

    public async Task<Result<LoginResponse>> LoginAsync(string username, string password, CancellationToken ct)
    {
        var user = await users.FindByNameAsync(username);
        if (user is null)
            return Result<LoginResponse>.Failure(InvalidCredentials);

        var check = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return Result<LoginResponse>.Failure("Too many failed attempts. Try again in a few minutes.");
        if (!check.Succeeded)
            return Result<LoginResponse>.Failure(InvalidCredentials);

        var roles = (await users.GetRolesAsync(user)).ToArray();
        var (token, expiresAt) = tokens.Issue(user, roles);
        return Result<LoginResponse>.Success(new LoginResponse(token, expiresAt, user.Id, user.UserName!, user.FullName, roles));
    }

    public async Task<Result<Guid>> RegisterPatientAsync(RegisterPatientRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = new ApplicationUser
        {
            UserName = request.Username.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
        };

        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            return Result<Guid>.Failure(created.Errors.Select(e => e.Description).ToArray());

        var role = await users.AddToRoleAsync(user, Roles.Patient);
        if (!role.Succeeded)
            return Result<Guid>.Failure(role.Errors.Select(e => e.Description).ToArray());

        db.Patients.Add(new PatientProfile(user.Id, user.FullName, request.DateOfBirth!.Value));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Result<Guid>.Success(user.Id);
    }
}
