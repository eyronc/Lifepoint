using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Lifepoint.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` to build the model; never connects to a database.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LifepointDbContext>
{
    public LifepointDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LifepointDbContext>()
            .UseNpgsql("Host=localhost;Database=lifepoint_design")
            .Options;
        return new LifepointDbContext(options, new EphemeralDataProtectionProvider());
    }
}
