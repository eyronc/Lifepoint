using Lifepoint.Infrastructure.Identity;
using Lifepoint.Shared.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Lifepoint.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public const string SeedAdminSection = "SeedAdmin";

    /// <summary>PostgreSQL advisory lock id that serialises <see cref="InitializeAsync"/> across app instances.</summary>
    public const long InitializationLockId = 0x4C_49_46_45_50_54; // "LIFEPT"

    /// <summary>
    /// Applies pending migrations, ensures the roles exist and, when a <c>SeedAdmin</c> section is configured,
    /// ensures that admin account exists. Idempotent. Never changes an existing account's password.
    /// Safe when several API instances start at once: they take turns under a PostgreSQL advisory lock, so only the
    /// first applies migrations and creates roles and the admin, and the rest find everything already in place.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LifepointDbContext>();

        // The lock needs a connection, so the database must exist first (MigrateAsync used to create it).
        var creator = db.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(ct))
        {
            try { await creator.CreateAsync(ct); }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.DuplicateDatabase) { /* another instance won */ }
        }

        // The lock belongs to the database session, so keep one connection open for the whole initialisation.
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_lock({InitializationLockId})", ct);
            try
            {
                await db.Database.MigrateAsync(ct);

                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                foreach (var role in Roles.All)
                {
                    if (!await roles.RoleExistsAsync(role))
                        await roles.CreateAsync(new IdentityRole<Guid>(role));
                }

                await SeedAdminAsync(scope.ServiceProvider);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_unlock({InitializationLockId})", CancellationToken.None);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static async Task SeedAdminAsync(IServiceProvider services)
    {
        var section = services.GetRequiredService<IConfiguration>().GetSection(SeedAdminSection);
        var username = section["Username"];
        var password = section["Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) return;

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        var user = await users.FindByNameAsync(username);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = username,
                // Blank counts as unset: deploy templates pass optional values as empty strings.
                Email = NullIfBlank(section["Email"]) ?? $"{username}@lifepoint.local",
                FullName = NullIfBlank(section["FullName"]) ?? "Lifepoint Administrator",
            };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                logger.LogWarning("Seed admin '{Username}' was not created: {Errors}",
                    username, string.Join(" ", created.Errors.Select(e => e.Description)));
                return;
            }
            logger.LogInformation("Seed admin '{Username}' created", username);
        }

        if (!await users.IsInRoleAsync(user, Roles.Admin))
            await users.AddToRoleAsync(user, Roles.Admin);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
