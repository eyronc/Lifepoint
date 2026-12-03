using FluentAssertions;
using Lifepoint.Web.Components.Admin;
using Microsoft.Extensions.Time.Testing;

namespace Lifepoint.UnitTests.Web;

public class SearchDebouncerTests
{
    private readonly FakeTimeProvider _clock = new();

    [Fact]
    public void Only_the_last_request_within_the_delay_runs()
    {
        using var debouncer = new SearchDebouncer(TimeSpan.FromMilliseconds(300), _clock);
        var ran = new List<string>();

        debouncer.Run(() => { ran.Add("c"); return Task.CompletedTask; });
        _clock.Advance(TimeSpan.FromMilliseconds(200));
        debouncer.Run(() => { ran.Add("ca"); return Task.CompletedTask; });
        _clock.Advance(TimeSpan.FromMilliseconds(200));
        ran.Should().BeEmpty();

        _clock.Advance(TimeSpan.FromMilliseconds(100));
        ran.Should().Equal("ca");
    }

    [Fact]
    public void Disposed_debouncer_drops_the_pending_request()
    {
        var debouncer = new SearchDebouncer(TimeSpan.FromMilliseconds(300), _clock);
        var ran = false;

        debouncer.Run(() => { ran = true; return Task.CompletedTask; });
        debouncer.Dispose();
        _clock.Advance(TimeSpan.FromSeconds(1));

        ran.Should().BeFalse();
    }
}
