using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

/// <summary>One real session as player 1 of 3, with the test writing the packets of players 0 and 2 by hand.</summary>
public class DropPacketTests
{
    private const uint MatchId = 9;

    private readonly LoopbackNetwork _network = new(peers: 3, seed: 1);
    private readonly RollbackSession _session;

    public DropPacketTests() => _session = new RollbackSession(new SessionConfig(3, 1, MatchId, 3), _network.For(1));

    /// <summary>Updates until the tick, with everyone else level and standing still.</summary>
    private void PlayTo(int tick)
    {
        while (_session.Current.Tick < tick)
        {
            SendInput(0);
            SendInput(2);
            Assert.Equal(StepResult.Advanced, _session.Update(default, 0));
        }
    }

    private void SendInput(int from, int inputTicksAhead = 2, int ticks = 1)
    {
        var tick = _session.Current.Tick;
        Send(from, new InputPacket(MatchId, tick, tick + 1, 0, 0, -1, 0, tick + inputTicksAhead, new InputFrame[ticks]));
    }

    private void Send(int from, Packet packet) => _network.For(from).Send(1, Packets.Write(packet), reliable: true);

    /// <summary>Everything the session has sent to a player and not yet been asked about.</summary>
    private List<object> SentTo(int peer)
    {
        var sent = new List<object>();
        while (_network.For(peer).TryReceive(out _, out var data))
        {
            Assert.True(Packets.TryRead(data, out var packet));
            sent.Add(packet);
        }

        return sent;
    }

    private void CommitDropOf2(int dropTick)
    {
        Send(0, new DropPrepare(MatchId, 2));
        Send(0, new DropCommit(MatchId, 2, dropTick));
        _session.Update(default, 0);
    }

    [Fact]
    public void InputsStopCountingOnceADropIsAgreed()
    {
        PlayTo(20);
        Send(0, new DropPrepare(MatchId, 2));
        _session.Update(default, 0);
        Assert.Contains(new DropAck(MatchId, 2, LastTick: 21), SentTo(0));

        SendInput(2, inputTicksAhead: 1);
        _session.Update(default, 0);
        Send(0, new DropPrepare(MatchId, 2));
        _session.Update(default, 0);
        Assert.Contains(new DropAck(MatchId, 2, LastTick: 21), SentTo(0));
    }

    [Fact]
    public void DroppedPlayerIsNeitherHeardNorSentAnything()
    {
        PlayTo(40);
        CommitDropOf2(dropTick: 30);
        Assert.False(_session.IsActive(2));
        SentTo(2);

        Send(2, new DropCommit(MatchId, Target: 1, DropTick: 30));
        SendInput(0);
        Assert.Equal(StepResult.Advanced, _session.Update(default, 0));
        Assert.Empty(SentTo(2));
    }

    [Fact]
    public void ChecksumGoesOutUnderTheEpochItWasRecordedIn()
    {
        PlayTo(70);
        SendInput(0);
        CommitDropOf2(dropTick: 62);
        var sent = SentTo(0).OfType<InputPacket>().Last();
        Assert.Equal((60, (byte)0), (sent.ChecksumTick, sent.DropEpoch));

        while (_session.Current.Tick < 92)
        {
            SendInput(0);
            Assert.Equal(StepResult.Advanced, _session.Update(default, 0));
        }

        sent = SentTo(0).OfType<InputPacket>().Last();
        Assert.Equal((90, (byte)1), (sent.ChecksumTick, sent.DropEpoch));
    }

    [Theory]
    [InlineData(38, true)]        // Inputs are known up to tick 101, so those from tick 38 on are still kept.
    [InlineData(37, false)]
    [InlineData(0, false)]
    [InlineData(102, true)]
    public void TickThatCannotBeRestoredEndsTheMatch(int dropTick, bool canRestore)
    {
        PlayTo(100);
        CommitDropOf2(dropTick);

        Assert.Equal(canRestore ? EndReason.None : EndReason.Desync, _session.EndReason);
        if (canRestore)
            return;

        Assert.Contains("Player 2", _session.DesyncReport);
        Assert.Contains($"tick {dropTick}", _session.DesyncReport);
        Assert.Contains("Fighter 7", _session.DesyncReport);
        Assert.Equal(StepResult.Ended, _session.Update(default, 0));
    }

    [Theory] // Player 2's inputs are known up to tick 101, and an arbiter waits for the answer of anyone it hears.
    [InlineData(103)]
    [InlineData(int.MaxValue)]
    public void TickBeyondOurAnswerMeansThatTheArbiterGaveUpOnUs(int dropTick)
    {
        PlayTo(100);
        CommitDropOf2(dropTick);

        Assert.Equal(EndReason.LostConnection, _session.EndReason);
    }

    [Theory] // At the default settings, a drop goes back 2 * 8 + 2 ticks at most.
    [InlineData(100 - 18, EndReason.None)]
    [InlineData(100 - 19, EndReason.Desync)]
    public void InputsFromFarAheadLeaveRoomForADrop(int dropTick, EndReason expected)
    {
        // Player 0 applied the drop before us, and is no longer held back by player 2.
        PlayTo(100);
        SendInput(0, inputTicksAhead: 2, ticks: 64);
        CommitDropOf2(dropTick);

        Assert.Equal(expected, _session.EndReason);
    }

    [Fact]
    public void ChecksumsOfAPlayerBeingDroppedDoNotCount()
    {
        PlayTo(70);
        Send(0, new DropPrepare(MatchId, 2));
        _session.Update(default, 0);
        Send(2, new InputPacket(MatchId, 70, 70, 0, 0, ChecksumTick: 60, Checksum: 1234, 72, []));
        _session.Update(default, 0);

        Assert.Equal(EndReason.None, _session.EndReason);
    }
}
