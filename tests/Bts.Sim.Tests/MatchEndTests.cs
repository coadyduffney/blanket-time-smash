namespace Bts.Sim.Tests;

public class MatchEndTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;

    private static MatchState Match(int players, int lives, int ticks = 0) =>
        MatchState.Create(players, 1, new MatchRules(lives, ticks));

    private static void Run(MatchState state, int ticks, InputFrame first = default)
    {
        var inputs = new InputFrame[state.PlayerCount];
        inputs[0] = first;
        for (int i = 0; i < ticks; i++) Simulation.Step(state, inputs);
    }

    private static void Knock(MatchState state, params int[] players)
    {
        foreach (int player in players) state.Fighters[player].Pos = new FixVec2(Fix.FromInt(901), default);
        Run(state, 1);
    }

    private static int[] Places(MatchState state) =>
        [.. Enumerable.Range(0, state.PlayerCount).Select(player => Standings.PlaceOf(state, player))];

    [Theory, InlineData(1, 0, 0), InlineData(2, 4, 28800), InlineData(4, 4, 28800), InlineData(5, 2, 28800), InlineData(8, 2, 28800)]
    public void StandardRulesDependOnThePlayerCount(int players, int lives, int ticks) =>
        Assert.Equal(new MatchRules(lives, ticks, players > 1 ? MatchRules.StartCountdown : 0), MatchRules.Standard(players));

    [Fact]
    public void TheLastOneStandingWins()
    {
        var state = Match(3, lives: 2);
        Knock(state, 0);
        Assert.True(state.Fighters[0].Active);
        Knock(state, 0);
        Assert.False(state.Fighters[0].Active);
        Assert.False(state.HasEnded);
        Run(state, 5);
        Knock(state, 2);
        int last = state.Tick;
        Knock(state, 2);
        Assert.Equal(last, state.EndTick);
        Assert.Equal(new[] { 3, 1, 2 }, Places(state));
    }

    [Fact]
    public void NothingMovesAfterTheEnd()
    {
        var state = Match(2, lives: 1);
        Knock(state, 1);
        var before = state.Fighters.ToArray();
        int tick = state.Tick;
        Run(state, 30, new InputFrame(100, 0, Buttons.Jump));
        Run(state, 1, new InputFrame(0, 0, Buttons.Gone));
        Assert.Equal(before, state.Fighters);
        Assert.Equal(tick + 31, state.Tick);
    }

    [Fact]
    public void WhenTimeRunsOutLivesCountFirstAndThenDamage()
    {
        var state = Match(4, lives: 3, ticks: 60);
        Knock(state, 1);
        state.Fighters[0].Damage = 90;
        state.Fighters[2].Damage = 40;
        state.Fighters[3].Damage = 90;
        Run(state, 58);
        Assert.False(state.HasEnded);
        Run(state, 1);
        Assert.Equal(59, state.EndTick);
        Assert.Equal(new[] { 2, 4, 1, 2 }, Places(state));
    }

    [Fact]
    public void FallingTogetherIsADraw()
    {
        var state = Match(2, lives: 1);
        Knock(state, 0, 1);
        Assert.True(state.HasEnded);
        Assert.Equal(new[] { 1, 1 }, Places(state));
    }

    [Fact]
    public void LeavingLosesTheMatch()
    {
        var state = Match(2, lives: 4);
        Run(state, 1, new InputFrame(0, 0, Buttons.Gone));
        Assert.True(state.HasEnded);
        Assert.Equal(new[] { 2, 1 }, Places(state));
    }

    [Fact]
    public void WithoutRulesAMatchGoesOnForEver()
    {
        var state = MatchState.Create(2, 1);
        for (int i = 0; i < 10; i++) Knock(state, 0);
        Run(state, 1, new InputFrame(0, 0, Buttons.Gone));
        Run(state, 30000);
        Assert.False(state.HasEnded);
    }

    [Fact]
    public void ReturningWaitsOnThePlatformAndThenStaysSafeForTwoSeconds()
    {
        var state = Match(2, lives: 4);
        ref BoxFighter fighter = ref state.Fighters[0];
        Knock(state, 0);
        FixVec2 platform = fighter.Pos;
        Run(state, 100);
        Assert.Equal((Motion.Return, platform), (fighter.Motion, fighter.Pos));
        Assert.True(Movement.IsInvulnerable(fighter));

        Run(state, 1, new InputFrame(0, 0, Buttons.Jump));
        Assert.Equal(Motion.Air, fighter.Motion);
        Run(state, 1);
        Assert.Equal(1, fighter.AirJumpsUsed); // The press that left the platform counts.
        Run(state, 118);
        Assert.True(Movement.IsInvulnerable(fighter));
        Run(state, 1);
        Assert.False(Movement.IsInvulnerable(fighter));
    }

    [Fact]
    public void ThePlatformVanishesByItselfAndAHeldStickDoesNotLeaveIt()
    {
        var state = Match(2, lives: 4);
        ref BoxFighter fighter = ref state.Fighters[0];
        var right = new InputFrame(100, 0, Buttons.None);
        Run(state, 5, right);
        fighter.Pos = new FixVec2(Fix.FromInt(901), default);
        Run(state, BoxRules.ReturnTicks, right);
        Assert.Equal(Motion.Return, fighter.Motion);
        Run(state, 1, right);
        Assert.Equal(Motion.Air, fighter.Motion);
    }
}
