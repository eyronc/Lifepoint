using Lifepoint.Shared.Scheduling;
using System.Security.Claims;
using FluentValidation;
using Lifepoint.Shared.Auth;
using Lifepoint.Web.Components;
using Lifepoint.Web.Services;
using Lifepoint.Web.Services.Video;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false); // don't advertise the server software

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
builder.Services.AddSignInRateLimiting(builder.Configuration);
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHealthChecks();

// The sign-in cookie is encrypted with Data Protection keys. In a container they must outlive restarts and be shared
// by every Web instance, or everyone is signed out on each deploy: point DataProtection:KeysPath at a volume.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Lifepoint.Web");
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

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
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ForwardClientIpHandler>();
builder.Services.AddTrustedProxies(builder.Configuration);
// Sign-in and sign-up calls carry the browser's IP, so the API rate-limits per browser.
builder.Services.AddHttpClient<LifepointApiClient>(ConfigureApi).AddHttpMessageHandler<ForwardClientIpHandler>();
builder.Services.AddHttpClient<AdminApiClient>(ConfigureApi);
builder.Services.AddHttpClient<PortalApiClient>(ConfigureApi);

// Video visits: WebRTC signalling relayed between the two circuits of a call. In memory, so one Web instance only.
builder.Services.Configure<VideoCallOptions>(builder.Configuration.GetSection(VideoCallOptions.SectionName));
builder.Services.AddSingleton<VideoRoomBroker>();

var app = builder.Build();

// First of all, so the HTTPS redirect, HSTS, rate limits and cookies see the browser, not the reverse proxy.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseWebSecurityHeaders(app.Environment.IsDevelopment());
app.UseRateLimiter();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Prescription PDFs: the browser can't send the API token, so the Web app fetches the file with the signed-in
// user's token and streams it back. The API decides who may see it (that visit's patient or doctor only).
app.MapGet("/files/prescriptions/{appointmentId:guid}", async (Guid appointmentId, HttpContext ctx, PortalApiClient api) =>
{
    var token = ctx.User.FindFirst("access_token")?.Value;
    if (string.IsNullOrEmpty(token)) return Results.Unauthorized();

    var asDoctor = ctx.User.IsInRole(Roles.Doctor) && !ctx.User.IsInRole(Roles.Patient);
    var file = await api.DownloadPrescriptionAsync(appointmentId, asDoctor, token, ctx.RequestAborted);
    return file.Value is { } pdf
        ? Results.File(pdf.Content, pdf.ContentType, pdf.FileName)
        : Results.NotFound(file.Error);
}).RequireAuthorization();

app.MapPost("/account/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
});

app.Run();
