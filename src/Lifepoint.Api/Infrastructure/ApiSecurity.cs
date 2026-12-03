using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lifepoint.Api.Infrastructure;

/// <summary>Rate limiting for the sign-in endpoints and the response headers every API response carries.</summary>
public static class ApiSecurity
{
    public const string AuthPolicy = "auth";
    public const string AuthPerMinuteKey = "RateLimiting:AuthPerMinute";

    /// <summary>
    /// Per client IP. Sign-in calls made by the Web app carry the browser's IP (trusted only from known proxies, see
    /// <see cref="TrustedProxies"/>), so this counts each browser separately. It sits above the Web app's own limit
    /// (10) so a browser normally sees the Web's friendlier message first; Identity also locks an account after
    /// 5 bad passwords.
    /// </summary>
    public const int DefaultAuthPerMinute = 20;

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var permit = config.GetValue(AuthPerMinuteKey, DefaultAuthPerMinute);
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(AuthPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many attempts",
                    Detail = "Too many sign-in attempts. Wait a minute, then try again.",
                }, ct);
            };
        });
    }

    /// <summary>
    /// A JSON API needs no browser features, so its CSP allows nothing. Responses can hold health data, so nothing
    /// is cached by browsers or proxies.
    /// </summary>
    public static IApplicationBuilder UseApiSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        await next();
    });
}
