namespace Lifepoint.Web.Components.Admin;

/// <summary>
/// Runs only the last action requested within <see cref="Delay"/>, so a search box queries the API once the
/// admin pauses typing rather than on every keystroke.
/// </summary>
public sealed class SearchDebouncer(TimeSpan? delay = null, TimeProvider? clock = null) : IDisposable
{
    public TimeSpan Delay { get; } = delay ?? TimeSpan.FromMilliseconds(300);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private ITimer? _timer;

    public void Run(Func<Task> action)
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = _clock.CreateTimer(_ => _ = action(), null, Delay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }
}
