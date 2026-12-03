namespace Lifepoint.Web.Services.Video;

public enum VideoRole
{
    Patient,
    Doctor,
}

/// <summary>One side of a video visit, as the broker sees it. Implemented by the VideoCall component.</summary>
public interface IVideoPeer
{
    /// <summary>The other side is in the room. The doctor's side starts the WebRTC offer.</summary>
    Task OnPeerJoinedAsync();

    /// <summary>The other side left (closed the page, hung up, or the visit ended).</summary>
    Task OnPeerLeftAsync();

    /// <summary>An offer, answer or ICE candidate from the other side, passed on unchanged.</summary>
    Task OnSignalAsync(string kind, string payload);

    /// <summary>The same person opened the call somewhere else (another tab or device), which took over.</summary>
    Task OnReplacedAsync();
}

/// <summary>
/// WebRTC signalling for video visits. Each visit is a room with at most one patient and one doctor; the broker only
/// relays the small offer/answer/ICE messages between them, while the audio and video flow browser to browser.
/// Callers must have checked that the user belongs to the visit before joining (the API decides that).
/// <para>
/// It lives in memory in this Web process, so every participant of a call must be connected to the same instance.
/// Running several Web instances needs a shared backplane (for example Redis pub/sub) behind this class; see the
/// README's "Video visits" section.
/// </para>
/// </summary>
public sealed class VideoRoomBroker(ILogger<VideoRoomBroker> logger)
{
    /// <summary>Signal kinds a browser may send. Anything else is dropped.</summary>
    public static readonly IReadOnlySet<string> SignalKinds = new HashSet<string>(StringComparer.Ordinal) { "offer", "answer", "ice" };

    /// <summary>Upper bound on one signal (an SDP offer is a few KB); stops a client from relaying bulk data.</summary>
    public const int MaxPayloadLength = 64 * 1024;

    private readonly Dictionary<Guid, Room> _rooms = [];
    private readonly Lock _gate = new();

    /// <summary>Rooms that have someone in them (for tests and diagnostics).</summary>
    public int ActiveRooms
    {
        get { lock (_gate) return _rooms.Count; }
    }

    /// <summary>
    /// Enters the visit's room as <paramref name="role"/>. A second entry with the same role replaces the first.
    /// Dispose the returned lease to leave; leaving twice is harmless.
    /// </summary>
    public async Task<IAsyncDisposable> JoinAsync(Guid appointmentId, VideoRole role, IVideoPeer peer)
    {
        IVideoPeer? replaced, other;
        lock (_gate)
        {
            if (!_rooms.TryGetValue(appointmentId, out var room))
                _rooms[appointmentId] = room = new Room();
            replaced = room.Get(role);
            room.Set(role, peer);
            other = room.Get(Other(role));
        }

        if (replaced is not null && !ReferenceEquals(replaced, peer))
            await NotifyAsync(replaced, p => p.OnReplacedAsync(), appointmentId);
        if (other is not null)
        {
            // Both sides learn the call can begin; the doctor's side makes the offer.
            await NotifyAsync(other, p => p.OnPeerJoinedAsync(), appointmentId);
            await NotifyAsync(peer, p => p.OnPeerJoinedAsync(), appointmentId);
        }
        return new Lease(this, appointmentId, role, peer);
    }

    /// <summary>Passes a signal from <paramref name="from"/> to the other side. False when it was refused or nobody is there.</summary>
    public async Task<bool> RelayAsync(Guid appointmentId, IVideoPeer from, string kind, string payload)
    {
        if (!SignalKinds.Contains(kind) || payload.Length > MaxPayloadLength)
            return false;

        IVideoPeer? to;
        lock (_gate)
        {
            if (!_rooms.TryGetValue(appointmentId, out var room)) return false;
            // Only a current member may talk, so a replaced tab can't keep signalling.
            var role = room.RoleOf(from);
            if (role is null) return false;
            to = room.Get(Other(role.Value));
        }

        return to is not null && await NotifyAsync(to, p => p.OnSignalAsync(kind, payload), appointmentId);
    }

    private async Task LeaveAsync(Guid appointmentId, VideoRole role, IVideoPeer peer)
    {
        IVideoPeer? other;
        lock (_gate)
        {
            if (!_rooms.TryGetValue(appointmentId, out var room) || !ReferenceEquals(room.Get(role), peer))
                return; // already left, or replaced by a newer tab
            room.Set(role, null);
            other = room.Get(Other(role));
            if (other is null) _rooms.Remove(appointmentId);
        }

        if (other is not null)
            await NotifyAsync(other, p => p.OnPeerLeftAsync(), appointmentId);
    }

    /// <summary>A peer whose circuit is gone must not break the call for the other side.</summary>
    private async Task<bool> NotifyAsync(IVideoPeer peer, Func<IVideoPeer, Task> call, Guid appointmentId)
    {
        try
        {
            await call(peer);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Video room {AppointmentId}: notifying a participant failed", appointmentId);
            return false;
        }
    }

    private static VideoRole Other(VideoRole role) => role == VideoRole.Patient ? VideoRole.Doctor : VideoRole.Patient;

    private sealed class Room
    {
        private IVideoPeer? _patient, _doctor;

        public IVideoPeer? Get(VideoRole role) => role == VideoRole.Patient ? _patient : _doctor;

        public void Set(VideoRole role, IVideoPeer? peer)
        {
            if (role == VideoRole.Patient) _patient = peer;
            else _doctor = peer;
        }

        public VideoRole? RoleOf(IVideoPeer peer) =>
            ReferenceEquals(peer, _patient) ? VideoRole.Patient : ReferenceEquals(peer, _doctor) ? VideoRole.Doctor : null;
    }

    private sealed class Lease(VideoRoomBroker broker, Guid appointmentId, VideoRole role, IVideoPeer peer) : IAsyncDisposable
    {
        private int _disposed;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                await broker.LeaveAsync(appointmentId, role, peer);
        }
    }
}
