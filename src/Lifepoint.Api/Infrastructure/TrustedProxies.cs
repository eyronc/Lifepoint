using Microsoft.AspNetCore.HttpOverrides;

namespace Lifepoint.Api.Infrastructure;

/// <summary>
/// Reads the caller's real IP from <c>X-Forwarded-For</c>, but only when the request comes from a trusted proxy:
/// loopback (the Web app in local development) or a network listed in <c>ForwardedHeaders:KnownNetworks</c>
/// (the Web app's container network in production). Anyone else's header is ignored, so it can't be spoofed to
/// dodge the sign-in rate limit.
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
            o.ForwardLimit = 1; // only the nearest hop: the trusted proxy's view of the client
            foreach (var cidr in networks.Where(n => !string.IsNullOrWhiteSpace(n)))
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr.Trim()));
        });
    }
}
