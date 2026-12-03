using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

/// <summary>
/// Creates a throwaway database (lifepoint_test_&lt;random&gt;) on the local PostgreSQL server named by
/// ConnectionStrings:lifepointdb (API user-secrets, or the ConnectionStrings__lifepointdb environment variable),
/// applies the real migrations, and drops the database when the run ends.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly string _connectionString;

    public PostgresFixture()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<PostgresFixture>()
            .AddEnvironmentVariables()
            .Build();

        var server = config.GetConnectionString("lifepointdb") ?? throw new InvalidOperationException(
            "Integration tests need a local PostgreSQL. Set it once with: dotnet user-secrets set " +
            "\"ConnectionStrings:lifepointdb\" \"Host=localhost;Port=5432;Database=lifepoint;Username=postgres;Password=...\" " +
            "--project src/Lifepoint.Api");

        _connectionString = new NpgsqlConnectionStringBuilder(server)
        {
            Database = $"lifepoint_test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    /// <summary>Connection string of this run's throwaway database.</summary>
    public string ConnectionString => _connectionString;

    /// <summary>
    /// The one Application + Infrastructure container for the whole collection. EF caches its model (including the
    /// PHI converter and the protector inside it) per process, so every context must come from one container,
    /// exactly as in the running app.
    /// </summary>
    public ServiceProvider Services { get; private set; } = null!;

    /// <summary>The "signed-in user" for handlers. Tests set it; the collection runs one test at a time.</summary>
    public ICurrentUser CurrentUser { get; } = Substitute.For<ICurrentUser>();

    public IDataProtectionProvider DataProtection => Services.GetRequiredService<IDataProtectionProvider>();
    public Guid ActingUserId { get; } = Guid.NewGuid();

    public LifepointDbContext CreateContext()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(ActingUserId);

        var options = new DbContextOptionsBuilder<LifepointDbContext>()
            .UseNpgsql(_connectionString)
            .AddInterceptors(new AuditInterceptor(currentUser, TimeProvider.System))
            .Options;
        return new LifepointDbContext(options, DataProtection);
    }

    public async Task InitializeAsync()
    {
        // Creates the database, applies the migrations and seeds the roles.
        Services = await TestServices.BuildAsync(_connectionString, CurrentUser);
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using (var db = CreateContext())
            await db.Database.EnsureDeletedAsync();
        await Services.DisposeAsync();
    }
}

[CollectionDefinition(nameof(PostgresCollection))]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
