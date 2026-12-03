namespace Lifepoint.Web.Services.Video;

/// <summary>
/// The "Video" configuration section. ICE servers let two browsers on different networks find each other:
/// STUN discovers a public address, TURN relays the media when a direct path is blocked (strict NATs, firewalls).
/// Empty by default, which works when both browsers are on the same machine or network. Production needs a TURN
/// server (for example coturn) with short-lived credentials; see the README's "Video visits" section.
/// </summary>
public sealed class VideoCallOptions
{
    public const string SectionName = "Video";

    public List<IceServer> IceServers { get; set; } = [];

    /// <summary>Same shape as the browser's RTCIceServer, so it is passed to JavaScript as is.</summary>
    public sealed class IceServer
    {
        public List<string> Urls { get; set; } = [];
        public string? Username { get; set; }
        public string? Credential { get; set; }
    }
}
