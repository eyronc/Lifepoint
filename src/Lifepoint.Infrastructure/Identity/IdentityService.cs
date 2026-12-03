using Lifepoint.Application.Abstractions;
using Lifepoint.Application.Common;
using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Shared.Admin;
using Lifepoint.Shared.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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
            return Result<LoginResponse>.Failure(user.LockoutEnd == DateTimeOffset.MaxValue
                ? "This account has been deactivated. Contact the clinic administrator."
                : "Too many failed attempts. Try again in a few minutes.");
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

    public async Task<Result<Guid>> CreateDoctorAsync(CreateDoctorRequest request, CancellationToken ct)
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

        var role = await users.AddToRoleAsync(user, Roles.Doctor);
        if (!role.Succeeded)
            return Result<Guid>.Failure(role.Errors.Select(e => e.Description).ToArray());

        var doctor = new DoctorProfile(user.Id, user.FullName, request.SpecialtyId!.Value, request.LicenseNumber);
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Result<Guid>.Success(doctor.Id);
    }

    public async Task<Result<bool>> UpdateAccountAsync(Guid userId, string fullName, string email, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        user.FullName = fullName;
        user.Email = email;
        // UpdateAsync validates first (unique email) and only then saves, so on failure nothing is written.
        var updated = await users.UpdateAsync(user);
        return updated.Succeeded
            ? Result<bool>.Success(true)
            : Result<bool>.Failure(updated.Errors.Select(e => e.Description).ToArray());
    }

    public async Task SetAccountEnabledAsync(Guid userId, bool enabled, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User", userId);

        user.LockoutEnabled = true;
        user.LockoutEnd = enabled ? null : DateTimeOffset.MaxValue;
        if (enabled) user.AccessFailedCount = 0;
        await users.UpdateSecurityStampAsync(user); // saves the user and invalidates stamp-based sessions
    }

    public async Task<IReadOnlyDictionary<Guid, UserAccount>> GetAccountsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0) return new Dictionary<Guid, UserAccount>();
        return await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new UserAccount(u.Id, u.UserName ?? "", u.Email ?? ""), ct);
    }

    public async Task<PagedResult<StaffDto>> ListStaffAsync(string? search, bool includeInactive, int page, int pageSize, CancellationToken ct)
    {
        pageSize = Math.Clamp(pageSize, 1, AdminPaging.MaxPageSize);
        page = Math.Max(page, 1);

        var staff = StaffUsers();
        if (!includeInactive)
            staff = staff.Where(u => u.LockoutEnd != DateTimeOffset.MaxValue);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            staff = staff.Where(u =>
                EF.Functions.ILike(u.FullName, pattern, "\\") ||
                EF.Functions.ILike(u.UserName!, pattern, "\\") ||
                EF.Functions.ILike(u.Email!, pattern, "\\"));
        }

        var total = await staff.CountAsync(ct);
        var items = await staff
            .OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new StaffDto(u.Id, u.FullName, u.UserName!, u.Email!, u.LockoutEnd != DateTimeOffset.MaxValue))
            .ToListAsync(ct);
        return new PagedResult<StaffDto>(items, total, page, pageSize);
    }

    public Task<StaffDto?> GetStaffAsync(Guid userId, CancellationToken ct) =>
        StaffUsers()
            .Where(u => u.Id == userId)
            .Select(u => new StaffDto(u.Id, u.FullName, u.UserName!, u.Email!, u.LockoutEnd != DateTimeOffset.MaxValue))
            .FirstOrDefaultAsync(ct);

    public async Task<Result<StaffDto>> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct)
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
            return Result<StaffDto>.Failure(created.Errors.Select(e => e.Description).ToArray());

        var role = await users.AddToRoleAsync(user, Roles.Staff);
        if (!role.Succeeded)
            return Result<StaffDto>.Failure(role.Errors.Select(e => e.Description).ToArray());

        await tx.CommitAsync(ct);
        return Result<StaffDto>.Success(new StaffDto(user.Id, user.FullName, user.UserName!, user.Email!, IsActive: true));
    }

    public async Task<IReadOnlyList<Guid>> FindUserIdsAsync(string term, CancellationToken ct)
    {
        var pattern = $"%{EscapeLike(term.Trim())}%";
        return await db.Users.AsNoTracking()
            .Where(u => EF.Functions.ILike(u.UserName!, pattern, "\\") || EF.Functions.ILike(u.Email!, pattern, "\\"))
            .Select(u => u.Id)
            .Take(200)
            .ToListAsync(ct);
    }

    private IQueryable<ApplicationUser> StaffUsers() =>
        from u in db.Users.AsNoTracking()
        join ur in db.UserRoles on u.Id equals ur.UserId
        join r in db.Roles on ur.RoleId equals r.Id
        where r.Name == Roles.Staff
        select u;

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
