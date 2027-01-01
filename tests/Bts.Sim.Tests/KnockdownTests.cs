namespace Bts.Sim.Tests;

/// <summary>Landings: cancelling the delay of an air attack, teching, being knocked down and getting up.</summary>
public class KnockdownTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Shield = new(0, 0, Buttons.Shield);

    private static Fix F(int value) => Fix.FromInt(value);

    private static InputFrame Stick(int x, int y = 0, Buttons buttons = Buttons.None) => new((sbyte)x, (sbyte)y, buttons);

    /// <summary>John above the middle of the floor, in the middle of a move.</summary>
    private static MatchState Attacking(MoveId move, int height, int attackTicks = 1)
    {
        var state = MatchState.Create(1, 1);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(default, F(height));
        fighter.Grounded = false;
        fighter.Motion = Motion.Air;
        fighter.Move = move;
        fighter.AttackTicks = attackTicks;
        return state;
    }

    /// <summary>Plays until the fighter is on the ground. The input is chosen by the ticks that are left until then.</summary>
    private static MatchState Land(Func<MatchState> create, Func<int, InputFrame> inputAt)
    {
        var trial = create();
        int ticks = 0;
        for (; !trial.Fighters[0].Grounded; ticks++)
        {
            Assert.True(ticks < 300, "never lands");
            Simulation.Step(trial, [Idle]);
        }

        var state = create();
        for (int left = ticks - 1; left >= 0; left--)
        {
            Assert.False(state.Fighters[0].Grounded, "landed early");
            Simulation.Step(state, [inputAt(left)]);
        }
        Assert.True(state.Fighters[0].Grounded, "landed late");
        return state;
    }

    private static MatchState ForwardAir() => Attacking(MoveId.ForwardAir, 150);

    [Theory, InlineData(7), InlineData(1), InlineData(0)]
    public void ShieldJustBeforeLandingHalvesTheDelay(int before)
    {
        ref BoxFighter fighter = ref Land(ForwardAir, left => left == before ? Shield : Idle).Fighters[0];
        Assert.Equal(Moves.Get(MoveId.ForwardAir).Landing / 2, fighter.LandingLag);
        Assert.Equal(Motion.AttackLanding, fighter.Motion);
        Assert.Equal(fighter.LandTick, fighter.CancelTick);
    }

    [Fact]
    public void ShieldTooEarlyDoesNothing()
    {
        ref BoxFighter fighter = ref Land(ForwardAir, left => left == 8 ? Shield : Idle).Fighters[0];
        Assert.Equal(Moves.Get(MoveId.ForwardAir).Landing, fighter.LandingLag);
        Assert.Equal(BoxRules.Never, fighter.CancelTick);
    }

    [Fact]
    public void HoldingShieldFromBeforeDoesNotCancel()
    {
        ref BoxFighter fighter = ref Land(ForwardAir, left => left <= 15 ? Shield : Idle).Fighters[0];
        Assert.Equal(Moves.Get(MoveId.ForwardAir).Landing, fighter.LandingLag);
    }

    [Fact]
    public void SpecialsCannotBeCancelled()
    {
        Move leap = Moves.Get(MoveId.UpSpecial);
        ref BoxFighter fighter = ref Land(
            () => Attacking(MoveId.UpSpecial, 30, leap.Ticks - 12), left => left == 3 ? Shield : Idle).Fighters[0];
        Assert.True(leap.Landing > 0);
        Assert.Equal(leap.Landing, fighter.LandingLag);
    }

    [Fact]
    public void ShieldDuringAnAirAttackNeverBecomesAnAirDodge()
    {
        var state = Attacking(MoveId.NeutralAir, 400, Moves.Get(MoveId.NeutralAir).Ticks - 2);
        Simulation.Step(state, [Shield]);
        for (int i = 0; i < 10; i++)
        {
            Simulation.Step(state, [Idle]);
            Assert.Equal(Motion.Air, state.Fighters[0].Motion);
        }
        Assert.Equal(0, state.Fighters[0].AttackTicks);
    }
}
