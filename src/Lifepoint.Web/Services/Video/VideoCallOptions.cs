using System.Text.Json.Serialization;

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

    /// <summary>
    /// The servers to hand the browser: blank URLs dropped, and servers left with none skipped. Deploy templates
    /// set the TURN entry from optional variables, and a browser rejects an ICE server with an empty URL outright.
    /// </summary>
    public IReadOnlyList<IceServer> UsableIceServers() =>
        IceServers
            .Select(s => new IceServer
            {
                Urls = s.Urls.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).ToList(),
                Username = string.IsNullOrWhiteSpace(s.Username) ? null : s.Username,
                Credential = string.IsNullOrWhiteSpace(s.Credential) ? null : s.Credential,
            })
            .Where(s => s.Urls.Count > 0)
            .ToList();

    /// <summary>Same shape as the browser's RTCIceServer, so it is passed to JavaScript as is.</summary>
    public sealed class IceServer
    {
        public List<string> Urls { get; set; } = [];
        // Left out of the JSON when null: the browser would otherwise turn null into the string "null".
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Username { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Credential { get; set; }
    }
}
