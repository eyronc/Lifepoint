using FluentAssertions;
using Lifepoint.Web.Services.Video;
using Microsoft.Extensions.Logging.Abstractions;

namespace Lifepoint.UnitTests.Web;

public class VideoRoomBrokerTests
{
    private readonly VideoRoomBroker _broker = new(NullLogger<VideoRoomBroker>.Instance);
    private readonly Guid _visit = Guid.NewGuid();

    private sealed class FakePeer : IVideoPeer
    {
        public List<string> Events { get; } = [];
        public bool Throws { get; init; }

        private Task Record(string e)
        {
            if (Throws) throw new InvalidOperationException("circuit gone");
            Events.Add(e);
            return Task.CompletedTask;
        }

        public Task OnPeerJoinedAsync() => Record("joined");
        public Task OnPeerLeftAsync() => Record("left");
        public Task OnSignalAsync(string kind, string payload) => Record($"{kind}:{payload}");
        public Task OnReplacedAsync() => Record("replaced");
    }

    [Fact]
    public async Task Both_sides_hear_when_the_call_can_begin_and_signals_reach_only_the_other_side()
    {
        var patient = new FakePeer();
        var doctor = new FakePeer();
        await _broker.JoinAsync(_visit, VideoRole.Patient, patient);
        patient.Events.Should().BeEmpty("nobody else is there yet");

        await _broker.JoinAsync(_visit, VideoRole.Doctor, doctor);
        (await _broker.RelayAsync(_visit, doctor, "offer", "sdp-1")).Should().BeTrue();
        (await _broker.RelayAsync(_visit, patient, "answer", "sdp-2")).Should().BeTrue();

        patient.Events.Should().Equal("joined", "offer:sdp-1");
        doctor.Events.Should().Equal("joined", "answer:sdp-2");
    }

    [Fact]
    public async Task Leaving_tells_the_other_side_and_empties_the_room()
    {
        var patient = new FakePeer();
        var doctor = new FakePeer();
        var patientLease = await _broker.JoinAsync(_visit, VideoRole.Patient, patient);
        var doctorLease = await _broker.JoinAsync(_visit, VideoRole.Doctor, doctor);

        await doctorLease.DisposeAsync();
        await doctorLease.DisposeAsync(); // leaving twice is harmless
        patient.Events.Should().Equal("joined", "left");
        (await _broker.RelayAsync(_visit, patient, "ice", "c")).Should().BeFalse("nobody is there to receive it");

        await patientLease.DisposeAsync();
        _broker.ActiveRooms.Should().Be(0);
    }

    [Fact]
    public async Task A_second_tab_replaces_the_first_which_can_no_longer_signal()
    {
        var firstTab = new FakePeer();
        var secondTab = new FakePeer();
        var doctor = new FakePeer();
        var firstLease = await _broker.JoinAsync(_visit, VideoRole.Patient, firstTab);
        await _broker.JoinAsync(_visit, VideoRole.Doctor, doctor);

        await _broker.JoinAsync(_visit, VideoRole.Patient, secondTab);
        firstTab.Events.Should().EndWith("replaced");
        (await _broker.RelayAsync(_visit, firstTab, "offer", "stale")).Should().BeFalse();

        // The replaced tab closing must not tell the doctor the patient left.
        await firstLease.DisposeAsync();
        doctor.Events.Should().NotContain("left");
        (await _broker.RelayAsync(_visit, secondTab, "answer", "fresh")).Should().BeTrue();
        doctor.Events.Should().EndWith("answer:fresh");
    }

    [Theory]
    [InlineData("bye", "x")]
    [InlineData("offer", null)]
    public async Task Unknown_kinds_and_oversized_payloads_are_dropped(string kind, string? payload)
    {
        var patient = new FakePeer();
        var doctor = new FakePeer();
        await _broker.JoinAsync(_visit, VideoRole.Patient, patient);
        await _broker.JoinAsync(_visit, VideoRole.Doctor, doctor);

        var body = payload ?? new string('x', VideoRoomBroker.MaxPayloadLength + 1);
        (await _broker.RelayAsync(_visit, doctor, kind, body)).Should().BeFalse();
        patient.Events.Should().Equal("joined");
    }

    [Fact]
    public async Task Rooms_are_separate_per_visit_and_strangers_cannot_signal()
    {
        var patient = new FakePeer();
        var otherVisitDoctor = new FakePeer();
        await _broker.JoinAsync(_visit, VideoRole.Patient, patient);
        await _broker.JoinAsync(Guid.NewGuid(), VideoRole.Doctor, otherVisitDoctor);

        patient.Events.Should().BeEmpty();
        (await _broker.RelayAsync(_visit, otherVisitDoctor, "offer", "x")).Should().BeFalse();
        _broker.ActiveRooms.Should().Be(2);
    }

    [Fact]
    public async Task A_broken_participant_does_not_break_the_other_side()
    {
        var patient = new FakePeer { Throws = true };
        var doctor = new FakePeer();
        await _broker.JoinAsync(_visit, VideoRole.Patient, patient);

        await _broker.JoinAsync(_visit, VideoRole.Doctor, doctor);
        doctor.Events.Should().Equal("joined");
        (await _broker.RelayAsync(_visit, doctor, "offer", "x")).Should().BeFalse();
    }
}

public class VideoCallOptionsTests
{
    [Fact]
    public void Blank_ice_servers_from_unset_deploy_variables_never_reach_the_browser()
    {
        var options = new VideoCallOptions
        {
            IceServers =
            [
                new() { Urls = [""], Username = "", Credential = "" },
                new() { Urls = [" turn:turn.example.com:3478 ", "  "], Username = "u", Credential = "c" },
            ],
        };

        var usable = options.UsableIceServers();

        usable.Should().ContainSingle();
        usable[0].Urls.Should().Equal("turn:turn.example.com:3478");
        usable[0].Username.Should().Be("u");
    }
}
