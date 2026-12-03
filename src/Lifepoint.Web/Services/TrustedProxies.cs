using Microsoft.AspNetCore.HttpOverrides;

namespace Lifepoint.Web.Services;

/// <summary>
/// Reads the browser's real IP and scheme from <c>X-Forwarded-For</c> / <c>-Proto</c>, but only when the request
/// comes from a trusted proxy: loopback, or a network listed in <c>ForwardedHeaders:KnownNetworks</c> (the reverse
/// proxy's container network in production). Rate limits then see browsers instead of the proxy, and sign-in
/// cookies are marked Secure behind HTTPS.
/// </summary>
public static class TrustedProxies
{
    public const string KnownNetworksKey = "ForwardedHeaders:KnownNetworks";

    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration config)
    {
        var networks = config.GetSection(KnownNetworksKey).Get<string[]>() ?? [];
        return services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;
            foreach (var cidr in networks.Where(n => !string.IsNullOrWhiteSpace(n)))
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr.Trim()));
        });
    }
}

/// <summary>
/// Tells the API which browser a sign-in or sign-up call is for, so the API's rate limit counts per browser
/// rather than lumping every user together under the Web server's address. The API only believes it from
/// trusted proxies (<see cref="TrustedProxies"/> in the API).
/// </summary>
public sealed class ForwardClientIpHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    public const string HeaderName = "X-Forwarded-For";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(HeaderName);
        if (accessor.HttpContext?.Connection.RemoteIpAddress is { } ip)
            request.Headers.TryAddWithoutValidation(HeaderName, (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString());
        return base.SendAsync(request, cancellationToken);
    }
}
