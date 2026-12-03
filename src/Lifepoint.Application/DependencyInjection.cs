using FluentValidation;
using Lifepoint.Application.Behaviors;
using Lifepoint.Shared.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Lifepoint.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Singleton);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<Scheduling.AvailabilityService>();
        services.AddScoped<Booking.AppointmentBooker>();
        services.AddScoped<Common.PhiReadAudit>();
        return services;
    }
}
