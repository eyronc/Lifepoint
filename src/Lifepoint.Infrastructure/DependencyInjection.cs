using System.Security.Cryptography;
using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure.Identity;
using Lifepoint.Infrastructure.Persistence;
using Lifepoint.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Lifepoint.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "lifepointdb";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, bool isDevelopment)
    {
        var connectionString = config.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. Run through Lifepoint.AppHost, or set it with " +
                $"`dotnet user-secrets set \"ConnectionStrings:{ConnectionStringName}\" \"Host=...\"` in Lifepoint.Api.");

        services.AddScoped<AuditInterceptor>();
        services.AddDbContext<LifepointDbContext>((sp, options) => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(LifepointDbContext).Assembly.FullName))
            .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<LifepointDbContext>());

        services.AddDataProtection()
            .SetApplicationName("Lifepoint")
            .PersistKeysToDbContext<LifepointDbContext>();

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 10;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<LifepointDbContext>()
            .AddSignInManager();

        AddJwt(services, config, isDevelopment);
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<SessionValidator>();
        services.AddSingleton<IPrescriptionDocument, Documents.PrescriptionDocument>();
        return services;
    }

    private static void AddJwt(IServiceCollection services, IConfiguration config, bool isDevelopment)
    {
        var section = config.GetSection(JwtOptions.Section);
        services.Configure<JwtOptions>(section);
        var jwt = section.Get<JwtOptions>() ?? new JwtOptions();

        byte[] keyBytes;
        if (!string.IsNullOrWhiteSpace(jwt.SigningKey))
            keyBytes = Convert.FromBase64String(jwt.SigningKey);
        else if (isDevelopment)
            keyBytes = RandomNumberGenerator.GetBytes(64); // dev only: tokens stop validating when the API restarts
        else
            throw new InvalidOperationException("Jwt:SigningKey is required outside Development.");

        if (keyBytes.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must decode to at least 32 bytes.");

        var signingKey = new SymmetricSecurityKey(keyBytes);
        services.AddSingleton<SecurityKey>(signingKey);
        services.AddSingleton<JwtTokenIssuer>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role,
                    NameClaimType = "unique_name",
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                // A valid signature isn't enough: the account must still be active and unchanged since sign-in.
                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var validator = context.HttpContext.RequestServices.GetRequiredService<SessionValidator>();
                        if (!await validator.IsCurrentAsync(context.Principal!, context.HttpContext.RequestAborted))
                            context.Fail("This session has been revoked. Sign in again.");
                    },
                };
            });
    }
}
