using Bts.Sim;

namespace Bts.Rollback.Tests;

public class EventFeedTests
{
    private readonly EventFeed _feed = new();
    private readonly MatchState _state = MatchState.Create(3, 1);

    private MatchEvent[] ReadAt(int tick)
    {
        _state.Tick = tick;
        return [.. _feed.Read(_state)];
    }

    private void Hit(int tick, int by)
    {
        _state.Fighters[0].HitTick = tick;
        _state.Fighters[0].HitBy = (sbyte)by;
    }

    [Fact]
    public void NothingHasHappenedAtTheStart() => Assert.Empty(ReadAt(0));

    [Fact]
    public void ReportsEachKindOnce()
    {
        ref var fighter = ref _state.Fighters[1];
        fighter.SwingTick = fighter.JumpTick = fighter.LandTick = fighter.FallTick = fighter.HitTick = 20;
        fighter.AirJumpTick = fighter.DashTick = fighter.DodgeTick = fighter.LedgeTick = 20;
        fighter.BlockTick = fighter.BreakTick = fighter.GrabTick = fighter.BurstTick = 20;
        fighter.DownTick = fighter.TechTick = fighter.CancelTick = 20;
        fighter.HitBy = fighter.BlockBy = 2;

        Assert.Equal(
            [
                new(MatchEventKind.Swing, 1, 1, 20), new(MatchEventKind.Hit, 1, 2, 20),
                new(MatchEventKind.Jump, 1, 1, 20), new(MatchEventKind.AirJump, 1, 1, 20),
                new(MatchEventKind.Dash, 1, 1, 20), new(MatchEventKind.Dodge, 1, 1, 20),
                new(MatchEventKind.Ledge, 1, 1, 20), new(MatchEventKind.Land, 1, 1, 20),
                new(MatchEventKind.Fall, 1, 1, 20), new(MatchEventKind.Block, 1, 2, 20),
                new(MatchEventKind.Break, 1, 1, 20), new(MatchEventKind.Grab, 1, 1, 20),
                new(MatchEventKind.Burst, 1, 1, 20), new(MatchEventKind.Down, 1, 1, 20),
                new(MatchEventKind.Tech, 1, 1, 20), new(MatchEventKind.Cancel, 1, 1, 20),
            ],
            ReadAt(21));
        Assert.Empty(ReadAt(22));
    }

    [Theory, InlineData(17), InlineData(28)]
    public void AnEventThatRollbackMovesIsNotRepeated(int movedTo)
    {
        Hit(20, by: 1);
        Assert.Single(ReadAt(21));
        Hit(movedTo, by: 1);
        Assert.Empty(ReadAt(29));
    }

    [Fact]
    public void TakingAnEventBackDoesNotRepeatTheOneBefore()
    {
        Hit(20, by: 1);
        Assert.Single(ReadAt(21));
        Hit(30, by: 1);
        Assert.Single(ReadAt(31));
        Hit(20, by: 1);
        Assert.Empty(ReadAt(32));
    }

    [Fact]
    public void HitsByTwoPlayersInARowAreBothReported()
    {
        Hit(20, by: 1);
        Assert.Single(ReadAt(21));
        Hit(22, by: 2);
        Assert.Equal([new(MatchEventKind.Hit, 0, 2, 22)], ReadAt(23));
    }

    [Fact]
    public void AnEventFoundLateIsReportedUnlessItIsLongAgo()
    {
        Hit(20, by: 1);
        Assert.Single(ReadAt(32));
        Hit(40, by: 1);
        Assert.Empty(ReadAt(53));
    }

    /// <summary>Compares what a player is told at once with what is known to have happened afterwards.</summary>
    [Theory, InlineData(2), InlineData(8)]
    public void ABadNetworkNeitherRepeatsNorLosesEvents(int players)
    {
        var harness = new SessionHarness(players, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 8);
        var session = harness.Session(0);
        var shown = new List<MatchEvent>();
        var happened = new List<MatchEvent>();
        var confirmedFeed = new EventFeed();
        var record = session.TickConfirmed;
        session.TickConfirmed = (tick, state) =>
        {
            record?.Invoke(tick, state);
            happened.AddRange(confirmedFeed.Read(state));
        };

        harness.RunMs(180_000, () => shown.AddRange(_feed.Read(session.Current)));

        bool IsSame(MatchEvent a, MatchEvent b) =>
            a.Kind == b.Kind && a.Player == b.Player && a.By == b.By && Math.Abs(a.Tick - b.Tick) <= 8;
        var hits = happened.Count(e => e.Kind is MatchEventKind.Hit or MatchEventKind.Block);
        Assert.True(hits >= players, $"only {hits} hits in {happened.Count} events");
        var lastKnown = happened[^1].Tick;
        var lost = happened.Count(e => !shown.Any(s => IsSame(s, e)));
        var wrong = shown.Count(s => s.Tick < lastKnown && !happened.Any(e => IsSame(s, e)));
        var repeated = shown.Where((a, i) => shown.Skip(i + 1).Any(b => IsSame(a, b))).Count();

        Assert.Equal(0, repeated);
        Assert.True(lost <= happened.Count * 0.01, $"lost {lost} of {happened.Count}");
        Assert.True(wrong <= happened.Count * 0.05, $"{wrong} wrong, {happened.Count} happened");
    }
}
