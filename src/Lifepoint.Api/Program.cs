using Lifepoint.Shared;
using Lifepoint.Shared.Scheduling;
using Lifepoint.Api.Infrastructure;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure;
using Lifepoint.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false); // don't advertise the server software

builder.Services.AddApplication();
builder.Services.AddSingleton(new ClinicTime(builder.Configuration[ClinicTime.ConfigKey]));
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers().AddJsonOptions(o => LifepointJson.Configure(o.JsonSerializerOptions));
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddTrustedProxies(builder.Configuration);

var app = builder.Build();

// First of all, so the HTTPS redirect, rate limits and logs see the real client, not the Web app.
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await DatabaseInitializer.InitializeAsync(app.Services);
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseApiSecurityHeaders();
app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
