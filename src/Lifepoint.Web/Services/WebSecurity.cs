using System.Threading.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace Lifepoint.Web.Services;

/// <summary>Browser security headers (including the Content Security Policy) and per-browser sign-in rate limiting.</summary>
public static class WebSecurity
{
    public const string SignInPerMinuteKey = "RateLimiting:SignInPerMinute";
    public const int DefaultSignInPerMinute = 10;

    /// <summary>Form posts that try passwords or create accounts. Everything else is not rate limited.</summary>
    public static readonly IReadOnlySet<string> LimitedPaths =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "/login", "/register", "/forgot-password" };

    /// <summary>
    /// Scripts only from this site (no inline script). Styles allow inline because pages and Blazor set style
    /// attributes. Fonts come from Google Fonts. connect-src 'self' covers the Blazor circuit's WebSocket. The camera
    /// and microphone are allowed for this site only, for video visits.
    /// </summary>
    public static string ContentSecurityPolicy(bool isDevelopment) => string.Join("; ",
        "default-src 'self'",
        "script-src 'self'",
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
        "font-src 'self' https://fonts.gstatic.com",
        "img-src 'self' data:",
        // dotnet watch's browser refresh talks to its own localhost port; nothing like it in production.
        isDevelopment ? "connect-src 'self' ws://localhost:* wss://localhost:*" : "connect-src 'self'",
        "media-src 'self' blob:",
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'");

    public const string PermissionsPolicy = "camera=(self), microphone=(self), display-capture=(), geolocation=(), payment=(), usb=()";

    public static IApplicationBuilder UseWebSecurityHeaders(this IApplicationBuilder app, bool isDevelopment)
    {
        var csp = ContentSecurityPolicy(isDevelopment);
        return app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var h = context.Response.Headers;
                h.ContentSecurityPolicy = csp;
                h.XContentTypeOptions = "nosniff";
                h.XFrameOptions = "DENY";
                h["Referrer-Policy"] = "strict-origin-when-cross-origin";
                h["Permissions-Policy"] = PermissionsPolicy;
                h["Cross-Origin-Opener-Policy"] = "same-origin";
                // Pages can show health data, so they are never cached. Static files set their own long cache.
                if (!h.ContainsKey(HeaderNames.CacheControl))
                    h.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            await next();
        });
    }

    /// <summary>Limits password and sign-up form posts per browser IP. Plain page views are never limited.</summary>
    public static IServiceCollection AddSignInRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var permit = config.GetValue(SignInPerMinuteKey, DefaultSignInPerMinute);
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                IsLimited(http.Request.Method, http.Request.Path)
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                    : RateLimitPartition.GetNoLimiter("unlimited"));
            o.OnRejected = async (context, ct) =>
            {
                // Writing a body keeps the status-code pages middleware from swapping in the "not found" page.
                var response = context.HttpContext.Response;
                response.Headers.RetryAfter = "60";
                response.ContentType = "text/plain; charset=utf-8";
                await response.WriteAsync("Too many attempts from this device. Wait a minute, then go back and try again.", ct);
            };
        });
    }

    public static bool IsLimited(string method, PathString path) =>
        HttpMethods.IsPost(method) && LimitedPaths.Contains(path.Value?.TrimEnd('/') ?? "");
}
