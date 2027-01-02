namespace Bts.Sim.Tests;

public class CountdownTests
{
    private const int Countdown = 180;

    private static MatchState Match(int lives = 2, int ticks = 0) =>
        MatchState.Create(2, 1, new MatchRules(lives, ticks, Countdown));

    private static void Run(MatchState state, int ticks, InputFrame first = default)
    {
        var inputs = new InputFrame[state.PlayerCount];
        inputs[0] = first;
        for (int i = 0; i < ticks; i++) Simulation.Step(state, inputs);
    }

    [Fact]
    public void NobodyMovesUntilTheFight()
    {
        var state = Match();
        var before = state.Fighters.ToArray();
        Run(state, Countdown, new InputFrame(100, 0, Buttons.Jump | Buttons.Attack));
        Assert.Equal(before, state.Fighters);
        Assert.Equal(Countdown, state.Tick);
        Assert.False(state.IsCountingDown);
    }

    [Fact]
    public void FightersMoveOnceTheCountdownIsOver()
    {
        var state = Match();
        Run(state, Countdown);
        var start = state.Fighters[0].Pos.X;
        Run(state, 30, new InputFrame(100, 0, Buttons.None));
        Assert.NotEqual(start, state.Fighters[0].Pos.X);
    }

    [Fact]
    public void TheTimeLimitStartsAfterTheCountdown()
    {
        var state = Match(lives: 0, ticks: 600);
        Run(state, Countdown + 599);
        Assert.False(state.HasEnded);
        Run(state, 1);
        Assert.True(state.HasEnded);
    }

    [Fact]
    public void SomeoneWhoLeavesDuringTheCountdownIsOut()
    {
        var state = Match();
        Run(state, 10, new InputFrame(0, 0, Buttons.Gone));
        Assert.False(state.Fighters[0].Active);
    }

    [Fact]
    public void WithoutACountdownTheMatchStartsAtOnce()
    {
        var state = MatchState.Create(2, 1, new MatchRules(2, 0));
        Assert.False(state.IsCountingDown);
    }
}
