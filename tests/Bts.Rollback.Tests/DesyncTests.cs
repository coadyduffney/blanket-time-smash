using System.Reflection;
using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

public class DesyncTests
{
    private const uint MatchId = 9;
    private const uint Seed = 3;

    private readonly DesyncDetector _detector = new();
    private readonly LoopbackNetwork _network = new(peers: 2, seed: 1);
    private readonly RollbackSession _session;

    public DesyncTests() => _session = new RollbackSession(new SessionConfig(2, 0, MatchId, Seed), _network.For(0));

    /// <summary>Updates once, with player 1 exactly level and running right.</summary>
    private StepResult PlayTick(int checksumTick = -1, ulong checksum = 0, byte epoch = 0)
    {
        var tick = _session.Current.Tick;
        var packet = new InputPacket(
            MatchId, tick, AckTick: tick + 1, 0, epoch, checksumTick, checksum, FirstTick: tick + 2, [RemoteInput(tick + 2)]);
        _network.For(1).Send(0, Packets.Write(packet), reliable: true);
        return _session.Update(default, _network.NowMs);
    }

    private static InputFrame RemoteInput(int tick) => tick < 2 ? default : new InputFrame(100, 0, Buttons.None);

    /// <summary>Runs the rules directly, up to the state before the tick.</summary>
    private static void PlayPlain(MatchState state, int tick)
    {
        while (state.Tick < tick)
            Simulation.Step(state, [default, RemoteInput(state.Tick)]);
    }

    /// <summary>The newest packet the session sent to player 1.</summary>
    private InputPacket LastSent()
    {
        object? last = null;
        while (_network.For(1).TryReceive(out _, out var data))
            Assert.True(Packets.TryRead(data, out last));
        return Assert.IsType<InputPacket>(last);
    }

    [Fact]
    public void ComparesInEitherOrder()
    {
        Assert.False(_detector.RecordLocal(30, 1, epoch: 0));
        Assert.False(_detector.RecordRemote(30, 1, epoch: 0));
        Assert.True(_detector.RecordRemote(30, 2, epoch: 0));
        Assert.Equal((30, 1UL, 2UL), _detector.Mismatch);

        Assert.False(_detector.RecordRemote(60, 3, epoch: 0));
        Assert.True(_detector.RecordLocal(60, 4, epoch: 0));
        Assert.Equal((60, 4UL, 3UL), _detector.Mismatch);
    }

    [Fact]
    public void DifferentTicksAreNotCompared()
    {
        Assert.False(_detector.RecordLocal(30, 1, epoch: 0));
        Assert.False(_detector.RecordRemote(60, 2, epoch: 0));
        Assert.False(_detector.RecordLocal(90, 3, epoch: 0));
    }

    [Fact]
    public void DifferentEpochsAreNotCompared()
    {
        Assert.False(_detector.RecordLocal(30, 1, epoch: 0));
        Assert.False(_detector.RecordRemote(30, 2, epoch: 1));
        Assert.False(_detector.RecordRemote(60, 2, epoch: 1));
        Assert.False(_detector.RecordLocal(60, 1, epoch: 0));

        // The sums set aside still count once the epoch matches.
        Assert.True(_detector.RecordLocal(60, 1, epoch: 1));
    }

    [Theory, InlineData(0), InlineData(3), InlineData(6)]
    public void EveryEarlyPeerIsChecked(int wrongPeer)
    {
        for (var peer = 0; peer < 7; peer++)
            Assert.False(_detector.RecordRemote(30, peer == wrongPeer ? 2UL : 1UL, epoch: 0));

        Assert.True(_detector.RecordLocal(30, 1, epoch: 0));
    }

    [Fact]
    public void RepeatsDoNotPushOutOtherSums()
    {
        Assert.False(_detector.RecordRemote(30, 2, epoch: 0));
        for (var i = 0; i < 1_000; i++)
            Assert.False(_detector.RecordRemote(60, 1, epoch: 0));

        Assert.True(_detector.RecordLocal(30, 1, epoch: 0));
    }

    [Fact]
    public void LateSumsStillCompare()
    {
        for (var tick = 30; tick <= 180; tick += 30)
            Assert.False(_detector.RecordLocal(tick, 1, epoch: 0));

        Assert.True(_detector.RecordRemote(30, 2, epoch: 0));
    }

    [Fact]
    public void ClearFromForgetsBothSides()
    {
        _detector.RecordLocal(30, 1, epoch: 0);
        _detector.RecordLocal(60, 1, epoch: 0);
        _detector.RecordRemote(90, 2, epoch: 0);
        _detector.ClearFrom(60);

        Assert.False(_detector.RecordRemote(60, 2, epoch: 0));
        Assert.False(_detector.RecordLocal(90, 1, epoch: 0));
        Assert.True(_detector.RecordRemote(30, 2, epoch: 0));
    }

    [Fact]
    public void LatestIsTheNewestLocalSum()
    {
        Assert.Equal((-1, 0UL, (byte)0), _detector.Latest);

        for (var tick = 30; tick <= 600; tick += 30)
            _detector.RecordLocal(tick, (ulong)tick, epoch: 0);
        Assert.Equal((600, 600UL, (byte)0), _detector.Latest);

        _detector.ClearFrom(570);
        Assert.Equal((540, 540UL, (byte)0), _detector.Latest);
    }

    [Fact]
    public void ClearingDoesNotShortenTheHistory()
    {
        for (var tick = 30; tick <= 240; tick += 30)
            _detector.RecordLocal(tick, 1, epoch: 0);
        _detector.ClearFrom(150);
        for (var tick = 150; tick <= 240; tick += 30)
            _detector.RecordLocal(tick, 1, epoch: 0);

        Assert.True(_detector.RecordRemote(30, 2, epoch: 0));
    }

    [Fact]
    public void ClearingMakesRoomForEarlySums()
    {
        for (var i = 0; i < 56; i++)
            _detector.RecordRemote(i == 0 ? 30 : 900, (ulong)i + 2, epoch: 0);
        _detector.ClearFrom(900);
        for (var i = 0; i < 55; i++)
            _detector.RecordRemote(900, (ulong)i, epoch: 0);

        Assert.True(_detector.RecordLocal(30, 1, epoch: 0));
    }

    [Theory] // A drop at tick 60 leaves the states before ticks 30 and 60 as they were.
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(90, false)]
    public void SumsFromBeforeADropCountUpToItsTick(int tick, bool counts)
    {
        // Theirs is old and ours is new, in both orders.
        _detector.RecordRemote(tick, 2, epoch: 0);
        Assert.False(_detector.ApplyDrop(60));
        Assert.Equal(counts, _detector.RecordLocal(tick, 1, epoch: 1));

        var late = new DesyncDetector();
        late.ApplyDrop(60);
        late.RecordLocal(tick, 1, epoch: 1);
        Assert.Equal(counts, late.RecordRemote(tick, 2, epoch: 0));

        // Ours is old and theirs is new, before and after we hear of the drop.
        var ahead = new DesyncDetector();
        ahead.RecordLocal(tick, 1, epoch: 0);
        Assert.False(ahead.RecordRemote(tick, 2, epoch: 1));
        Assert.Equal(counts, ahead.ApplyDrop(60));

        var behind = new DesyncDetector();
        behind.RecordLocal(tick, 1, epoch: 0);
        behind.ApplyDrop(60);
        Assert.Equal(counts, behind.RecordRemote(tick, 2, epoch: 1));
    }

    [Fact]
    public void SumsThatAlreadyKnowOfADropSurviveIt()
    {
        _detector.RecordRemote(90, 2, epoch: 1);
        Assert.False(_detector.ApplyDrop(60));

        Assert.True(_detector.RecordLocal(90, 1, epoch: 1));
    }

    [Fact]
    public void SumsTwoDropsApartNeedBothToBeLater()
    {
        _detector.ApplyDrop(100);
        _detector.ApplyDrop(40);
        _detector.RecordLocal(30, 1, epoch: 2);
        _detector.RecordLocal(60, 1, epoch: 2);

        Assert.False(_detector.RecordRemote(60, 2, epoch: 0));
        Assert.False(_detector.RecordRemote(60, 2, epoch: 1));
        Assert.True(_detector.RecordRemote(30, 2, epoch: 0));
    }

    [Fact]
    public void LatestSaysWhichEpochItWasRecordedUnder()
    {
        _detector.RecordLocal(60, 7, epoch: 0);
        _detector.RecordLocal(90, 8, epoch: 0);
        _detector.ApplyDrop(60);
        Assert.Equal((60, 7UL, (byte)0), _detector.Latest);

        _detector.RecordLocal(90, 9, epoch: 1);
        Assert.Equal((90, 9UL, (byte)1), _detector.Latest);
    }

    [Theory, InlineData(0), InlineData(2)]
    public void EveryoneLearnsOfAMismatchOnABadNetwork(int different)
    {
        var harness = new SessionHarness(
            players: 4, oneWayMs: 80, jitterMs: 20, loss: 10, seed: 15, wrongSeedFor: different);
        harness.RunMs(4_000);

        for (var peer = 0; peer < 4; peer++)
        {
            Assert.Equal(EndReason.Desync, harness.Session(peer).EndReason);
            Assert.NotNull(harness.Session(peer).DesyncReport);
        }
    }

    [Theory, InlineData(0), InlineData(3)]
    public void DetectsAlteredState(int altered)
    {
        // Without delay or loss nothing is rolled back, which would undo the change.
        var harness = new SessionHarness(players: 4, oneWayMs: 0, jitterMs: 0, loss: 0, seed: 13);
        harness.RunMs(5_000);
        harness.AssertInSync();
        Assert.All(Enumerable.Range(0, 4), peer => Assert.Null(harness.Session(peer).DesyncReport));

        harness.Session(altered).Current.Fighters[1].Damage += 7;
        harness.RunMs(2_000);

        for (var peer = 0; peer < 4; peer++)
        {
            Assert.Equal(StepResult.Ended, harness.LastResult(peer));
            Assert.Equal(EndReason.Desync, harness.Session(peer).EndReason);
            Assert.NotNull(harness.Session(peer).DesyncReport);
        }
    }

    [Fact]
    public void SendsAChecksumEveryThirtyTicks()
    {
        var state = MatchState.Create(2, Seed);
        var sums = new Dictionary<int, ulong> { [-1] = 0 };
        for (var i = 0; i < 100; i++)
        {
            PlayTick();
            var sent = LastSent();
            PlayPlain(state, _session.Current.Tick);
            if (state.Tick % 30 == 0)
                sums[state.Tick] = state.Checksum();

            Assert.Equal(sent.SenderTick < 30 ? -1 : sent.SenderTick / 30 * 30, sent.ChecksumTick);
            Assert.Equal(sums[sent.ChecksumTick], sent.Checksum);
            Assert.Equal(0, sent.DropEpoch);
        }
    }

    [Theory, InlineData(20), InlineData(40)] // Before and after the session has its own checksum for tick 30.
    public void EndedSessionStopsPlayingButKeepsSending(int deliverAt)
    {
        while (_session.Current.Tick < deliverAt)
            PlayTick();
        var result = PlayTick(checksumTick: 30, checksum: 1234);
        while (_session.EndReason == EndReason.None && _session.Current.Tick < 50)
            result = PlayTick();

        // The very update that finds the mismatch says so.
        Assert.Equal(StepResult.Ended, result);
        Assert.Equal(EndReason.Desync, _session.EndReason);
        var report = _session.DesyncReport;
        var tick = _session.Current.Tick;
        Assert.Equal(Math.Max(30, deliverAt), tick);
        LastSent();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(StepResult.Ended, PlayTick(checksumTick: 30, checksum: 5678));
            Assert.Same(report, _session.DesyncReport);
            Assert.Equal(tick, _session.Current.Tick);
            Assert.Equal(30, LastSent().ChecksumTick);
        }
    }

    [Fact]
    public void AnotherEpochsChecksumDoesNotEndTheSession()
    {
        while (_session.Current.Tick < 40)
            PlayTick();
        PlayTick(checksumTick: 30, checksum: 1234, epoch: 1);

        Assert.Equal(EndReason.None, _session.EndReason);
    }

    [Fact]
    public void ReportDescribesTheMismatchedTick()
    {
        var expected = MatchState.Create(2, Seed);
        while (_session.Current.Tick < 100)
            PlayTick();
        PlayPlain(expected, 60);
        PlayTick(checksumTick: 60, checksum: 0xABCDEF);

        var report = _session.DesyncReport;
        Assert.NotNull(report);
        Assert.Contains($"Match: {MatchId}\n", report);
        Assert.Contains("Tick: 60\n", report);
        Assert.Contains($"Local checksum: {expected.Checksum():X16}\n", report);
        Assert.Contains("Remote checksum: 0000000000ABCDEF\n", report);
        for (var i = 0; i < expected.Fighters.Length; i++)
        {
            var lines = typeof(BoxFighter).GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => $"  {field.Name}: {field.GetValue(expected.Fighters[i])}\n");
            Assert.Contains($"Fighter {i}\n{string.Concat(lines)}", report);
        }
    }
}
