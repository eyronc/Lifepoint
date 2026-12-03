using Lifepoint.Shared.Scheduling;
using System.Security.Claims;
using FluentValidation;
using Lifepoint.Shared.Auth;
using Lifepoint.Web.Components;
using Lifepoint.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Singleton);
builder.Services.AddSingleton(new ClinicTime(builder.Configuration[ClinicTime.ConfigKey]));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login";
        o.LogoutPath = "/account/logout";
        o.AccessDeniedPath = "/login";
        o.Cookie.Name = "lifepoint.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.SlidingExpiration = false;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

// Under Aspire the API address arrives as services:api:http:0; standalone runs fall back to Api:BaseUrl.
var apiBaseUrl = builder.Configuration["services:api:https:0"]
    ?? builder.Configuration["services:api:http:0"]
    ?? builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Set Api:BaseUrl in appsettings or run through Lifepoint.AppHost.");
void ConfigureApi(HttpClient c)
{
    c.BaseAddress = new Uri(apiBaseUrl);
    c.Timeout = TimeSpan.FromSeconds(15);
}
builder.Services.AddHttpClient<LifepointApiClient>(ConfigureApi);
builder.Services.AddHttpClient<AdminApiClient>(ConfigureApi);
builder.Services.AddHttpClient<PortalApiClient>(ConfigureApi);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapPost("/account/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
});

app.Run();
