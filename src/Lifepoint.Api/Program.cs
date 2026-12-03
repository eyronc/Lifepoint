using Lifepoint.Shared;
using Lifepoint.Shared.Scheduling;
using Lifepoint.Api.Infrastructure;
using Lifepoint.Application;
using Lifepoint.Application.Abstractions;
using Lifepoint.Infrastructure;
using Lifepoint.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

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

var app = builder.Build();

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
