using Lifepoint.Shared.Scheduling;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure;
using Lifepoint.Infrastructure.Persistence;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Lifepoint.IntegrationTests;

/// <summary>The real Application + Infrastructure container, pointed at the fixture's throwaway database.</summary>
internal static class TestServices
{
    public static async Task<ServiceProvider> BuildAsync(PostgresFixture fx, Action<IServiceCollection>? configure = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{Lifepoint.Infrastructure.DependencyInjection.ConnectionStringName}"] = fx.ConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(config, isDevelopment: true);
        services.AddSingleton(new ClinicTime());
        services.AddSingleton(Substitute.For<ICurrentUser>());
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider();

        await DatabaseInitializer.InitializeAsync(provider); // roles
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
