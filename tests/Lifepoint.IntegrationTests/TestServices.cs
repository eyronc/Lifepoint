using Lifepoint.Shared.Scheduling;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure;
using Lifepoint.Infrastructure.Persistence;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lifepoint.IntegrationTests;

/// <summary>The real Application + Infrastructure container, pointed at a throwaway database.</summary>
internal static class TestServices
{
    public static async Task<ServiceProvider> BuildAsync(
        string connectionString, ICurrentUser currentUser, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var values = new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{Lifepoint.Infrastructure.DependencyInjection.ConnectionStringName}"] = connectionString,
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            values[key] = value;
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(config, isDevelopment: true);
        services.AddSingleton(new ClinicTime());
        services.AddSingleton(currentUser);
        var provider = services.BuildServiceProvider();

        await DatabaseInitializer.InitializeAsync(provider); // migrations + roles
        return provider;
    }

    /// <summary>Each call gets a fresh scope (fresh DbContext), like separate HTTP requests.</summary>
    public static async Task<T> SendAsync<T>(IServiceProvider services, IRequest<T> request)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public static async Task<T> WithIdentityAsync<T>(IServiceProvider services, Func<IIdentityService, Task<T>> action)
    {
        await using var scope = services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IIdentityService>());
    }
}
