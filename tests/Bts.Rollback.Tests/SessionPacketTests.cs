using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

/// <summary>One real session as player 0, with the test writing and reading player 1's packets by hand.</summary>
public class SessionPacketTests
{
    private const uint MatchId = 9;
    private const uint Seed = 3;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Left = new(-100, 0, Buttons.None);

    private readonly LoopbackNetwork _network = new(peers: 3, seed: 1);
    private readonly RollbackSession _session;

    public SessionPacketTests() => _session = new RollbackSession(new SessionConfig(2, 0, MatchId, Seed), _network.For(0));

    private StepResult Update(InputFrame local = default) => _session.Update(local, _network.NowMs);

    private void Deliver(int firstTick, InputFrame[] inputs, int ack = -1, int from = 1) =>
        _network.For(from).Send(
            0, Packets.Write(new InputPacket(MatchId, 0, ack, 0, 0, -1, 0, firstTick, inputs)), reliable: true);

    /// <summary>The newest packet the session sent to player 1.</summary>
    private InputPacket LastSent()
    {
        InputPacket? last = null;
        while (_network.For(1).TryReceive(out _, out var data))
        {
            Assert.True(Packets.TryRead(data, out var packet));
            last = Assert.IsType<InputPacket>(packet);
        }

        return last ?? throw new InvalidOperationException("Nothing was sent.");
    }

    /// <summary>Checks the present against a straight run in which player 0 did nothing.</summary>
    private void AssertRemoteInputsWere(Func<int, InputFrame> remote)
    {
        var state = MatchState.Create(2, Seed);
        while (state.Tick < _session.Current.Tick)
            Simulation.Step(state, [InputFrame.Neutral, remote(state.Tick)]);
        Assert.Equal(state.Checksum(), _session.Current.Checksum());
    }

    [Fact]
    public void OnePlayerNeedsNoNetwork()
    {
        var session = new RollbackSession(new SessionConfig(1, 0, MatchId, Seed), new LoopbackNetwork(1, 1).For(0));
        for (var i = 0; i < 200; i++)
            Assert.Equal(StepResult.Advanced, session.Update(Right, i * 16));

        Assert.Equal(200, session.Current.Tick);
        Assert.Equal(201, session.ConfirmedTick);
    }

    [Fact]
    public void RunningAllocatesNothing()
    {
        var session = new RollbackSession(new SessionConfig(1, 0, MatchId, Seed), new LoopbackNetwork(1, 1).For(0));
        for (var i = 0; i < 100; i++)
            session.Update(Right, i);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            session.Update(Left, i);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void RollsBackOnlyWhenPredictionWasWrong()
    {
        for (var i = 0; i < 6; i++)
            Update();
        Assert.Equal(1, _session.ConfirmedTick);

        // Ticks 2 to 5 were predicted neutral. Tick 2 was, and tick 3 was not.
        Deliver(2, [default]);
        Update();
        Assert.Equal(0, _session.LastRollbackTicks);
        Assert.Equal(2, _session.ConfirmedTick);

        Deliver(3, [Right]);
        Update();
        Assert.Equal(4, _session.LastRollbackTicks);
        AssertRemoteInputsWere(tick => tick >= 3 ? Right : default);

        Update();
        Assert.Equal(0, _session.LastRollbackTicks);
    }

    [Fact]
    public void WaitingStillSendsButDropsTheLocalInput()
    {
        while (Update(Right) == StepResult.Advanced) { }
        Assert.Equal(10, _session.Current.Tick);
        LastSent();

        Assert.Equal(StepResult.Waiting, Update(Left));
        var sent = LastSent();
        Assert.Equal(10, sent.SenderTick);
        Assert.Equal(2, sent.FirstTick);
        Assert.Equal(Enumerable.Repeat(Right, 10), sent.Inputs);
    }

    [Fact]
    public void SanitisesLocalInput()
    {
        Update(new InputFrame(-128, 127, Buttons.Gone | Buttons.Jump | (Buttons)4));

        Assert.Equal(new[] { new InputFrame(-100, 100, Buttons.Jump) }, LastSent().Inputs);
    }

    [Fact]
    public void IgnoresInputsAfterAGap()
    {
        Deliver(3, [Right, Right]);
        Update();
        Assert.Equal(1, LastSent().AckTick);
        Assert.Equal(1, _session.ConfirmedTick);

        Deliver(2, [Left]);
        Update();
        Assert.Equal(2, LastSent().AckTick);
        for (var i = 0; i < 4; i++)
            Update();
        AssertRemoteInputsWere(tick => tick >= 2 ? Left : default);
    }

    [Fact]
    public void LaterPacketCannotChangeAKnownInput()
    {
        Deliver(2, [Right, Right]);
        Update();
        Deliver(2, [Left, Left, Left]);
        for (var i = 0; i < 6; i++)
            Update();

        Assert.Equal(4, LastSent().AckTick);
        AssertRemoteInputsWere(tick => tick switch { < 2 => default, < 4 => Right, _ => Left });
    }

    [Fact]
    public void ForgedAckDoesNoHarm()
    {
        for (var i = 0; i < 4; i++)
            Update(Right);

        // Ticks 2 to 5 were sent, so 6 cannot have been received.
        Deliver(2, [], ack: 6);
        Deliver(2, [], ack: int.MaxValue);
        Update(Right);
        Assert.Equal(2, LastSent().FirstTick);

        Deliver(2, [], ack: 4);
        Deliver(2, [], ack: 2);
        Update(Right);
        var sent = LastSent();
        Assert.Equal(5, sent.FirstTick);
        Assert.Equal(3, sent.Inputs.Length);
    }

    [Fact]
    public void IgnoresInputsTooFarAhead()
    {
        // Ticks 2 to 65. Tick 64 would overwrite tick 0, which has not been simulated yet.
        var inputs = Enumerable.Range(2, 64).Select(tick => new InputFrame((sbyte)tick, 0, Buttons.None)).ToArray();
        Deliver(2, inputs);
        Update();
        Assert.Equal(63, LastSent().AckTick);

        for (var i = 0; i < 60; i++)
            Update();
        AssertRemoteInputsWere(tick => tick < 2 ? default : inputs[tick - 2]);
    }

    [Fact]
    public void PeerThatNeverAcknowledgesDoesNoHarm()
    {
        for (var tick = 2; tick < 200; tick++)
        {
            Deliver(tick, [Right]);
            Assert.Equal(StepResult.Advanced, Update());
        }

        Assert.Equal(64, LastSent().Inputs.Length);
        AssertRemoteInputsWere(tick => tick < 2 ? default : Right);
    }

    [Fact]
    public void IgnoresJunkAndStrangers()
    {
        Deliver(2, [Right], from: 2);
        _network.For(1).Send(0, new byte[] { 1, 2, 3 }, reliable: true);
        _network.For(1).Send(0, Packets.Write(new Leave(MatchId)), reliable: true);

        Assert.Equal(StepResult.Advanced, Update());
        Assert.Equal(1, _session.ConfirmedTick);
    }

    [Fact]
    public void RejectsBadConfig()
    {
        var good = new SessionConfig(2, 1, MatchId, Seed);
        SessionConfig[] bad =
        [
            good with { PlayerCount = 0, LocalPlayer = 0 }, good with { PlayerCount = 9 },
            good with { LocalPlayer = -1 }, good with { LocalPlayer = 2 },
            good with { InputDelay = -1 }, good with { InputDelay = 11 },
            good with { MaxPrediction = 0 }, good with { MaxPrediction = 21 },
        ];

        foreach (var config in bad)
            Assert.Throws<ArgumentOutOfRangeException>(() => new RollbackSession(config, _network.For(0)));
    }
}
