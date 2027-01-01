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

    /// <summary>John tumbling down onto the middle of the floor, still stunned for a while.</summary>
    private static MatchState Tumbling(int height = 150, int stun = 10, int players = 1, int up = 0)
    {
        var state = MatchState.Create(players, 1);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(default, F(height));
        fighter.Facing = 1;
        fighter.Grounded = false;
        fighter.Vel = new FixVec2(default, F(up));
        fighter.Motion = Motion.Tumble;
        fighter.HitPower = 20;
        fighter.HitstunTicks = stun;
        return state;
    }

    private static MatchState LandTumbling(Func<int, InputFrame> inputAt) => Land(() => Tumbling(), inputAt);

    private static void Run(MatchState state, int ticks, InputFrame input)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(state, [input]);
    }

    [Theory, InlineData(14, Motion.Tumble), InlineData(13, Motion.Air)]
    public void AStrongLaunchTumblesUntilTheyAct(int speed, Motion expected)
    {
        var state = MatchState.Create(1, 1);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(default, F(300));
        Combat.Launch(ref fighter, F(speed), 80, 1);
        Combat.Stun(ref fighter);
        Assert.Equal(expected, fighter.Motion);

        Run(state, fighter.HitstunTicks + 5, Idle);
        Assert.Equal((expected, 0), (fighter.Motion, fighter.HitstunTicks));
    }

    [Theory]
    [InlineData(0, Buttons.Jump), InlineData(0, Buttons.Attack), InlineData(0, Buttons.Special)]
    [InlineData(100, Buttons.None), InlineData(-100, Buttons.None)]
    public void JumpAttackSpecialOrAFlickEndsTheTumble(int x, Buttons buttons)
    {
        var state = Tumbling(400, stun: 0);
        Run(state, 1, Idle);
        Assert.Equal(Motion.Tumble, state.Fighters[0].Motion);
        Run(state, 1, Stick(x, 0, buttons));
        Assert.Equal(Motion.Air, state.Fighters[0].Motion);
    }

    [Fact]
    public void ShieldDoesNotAirDodgeWhileTumbling()
    {
        var state = Tumbling(400, stun: 0);
        Run(state, 1, Shield);
        Run(state, 5, Idle);
        Run(state, 1, Stick(100)); // Out of the tumble: the old press must not count either.
        Assert.Equal(Motion.Air, state.Fighters[0].Motion);
        Run(state, 1, Shield);
        Assert.Equal(Motion.AirDodge, state.Fighters[0].Motion);
    }

    [Theory, InlineData(20), InlineData(0)]
    public void ShieldBeforeLandingTechs(int before)
    {
        var state = LandTumbling(left => left == before ? Shield : Idle);
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((Motion.Tech, 0), (fighter.Motion, fighter.HitstunTicks));
        Assert.Equal((state.Tick - 1, BoxRules.Never), (fighter.TechTick, fighter.DownTick));

        Run(state, 25, Idle);
        Assert.Equal(Motion.Tech, fighter.Motion);
        Run(state, 1, Idle);
        Assert.Equal((Motion.Stand, default(Fix)), (fighter.Motion, fighter.Pos.X));
    }

    [Fact]
    public void ATechWorksBeforeTheStunIsOver()
    {
        var state = Land(() => Tumbling(150, stun: 200), left => left == 5 ? Shield : Idle);
        Assert.Equal((Motion.Tech, 0), (state.Fighters[0].Motion, state.Fighters[0].HitstunTicks));
    }

    [Theory, InlineData(21, -1), InlineData(-1, -1), InlineData(30, 10), InlineData(45, 6)]
    public void WithoutAWellTimedPressTheyAreKnockedDown(int first, int second)
    {
        var state = Land(() => Tumbling(400, 60, up: 10), left => left == first || left == second ? Shield : Idle);
        Assert.True(state.Tick > first, "The first press was never made.");
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((Motion.Down, 0), (fighter.Motion, fighter.HitstunTicks));
        Assert.Equal((BoxRules.Never, state.Tick - 1), (fighter.TechTick, fighter.DownTick));
    }

    [Fact]
    public void AfterTheLockoutAPressTechsAgain()
    {
        var state = Land(() => Tumbling(400, 60, up: 10), left => left is 46 or 5 ? Shield : Idle);
        Assert.True(state.Tick > 46, "The first press was never made.");
        Assert.Equal(Motion.Tech, state.Fighters[0].Motion);
    }

    [Fact]
    public void HoldingShieldSinceBeforeTheHitIsNoTech()
    {
        var state = Land(
            () =>
            {
                var held = Tumbling();
                held.Fighters[0].ShieldHeld = true;
                return held;
            }, _ => Shield);
        Assert.Equal(Motion.Down, state.Fighters[0].Motion);
    }

    [Theory, InlineData(1), InlineData(-1)]
    public void TheStickTurnsATechIntoARoll(int side)
    {
        // Held since the stun, so that it is no flick out of the tumble.
        var state = Land(() => Tumbling(150, stun: 200), left => Stick(100 * side, 0, left == 5 ? Buttons.Shield : Buttons.None));
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal(Motion.TechRoll, fighter.Motion);
        Fix start = fighter.Pos.X;
        Run(state, 39, Idle);
        Assert.Equal(Motion.TechRoll, fighter.Motion);
        Run(state, 1, Idle);
        Assert.Equal((Motion.Stand, start + F(150 * side)), (fighter.Motion, fighter.Pos.X));
    }

    /// <summary>John in the given motion, with an opponent beside him whose jab hits at every tick.</summary>
    private static bool IsHit(Motion motion, int motionTicks, MoveId move = MoveId.Jab)
    {
        var state = MatchState.Create(2, 1);
        ref BoxFighter target = ref state.Fighters[0];
        target.Pos = default;
        target.Motion = motion;
        target.MotionTicks = motionTicks - 1;
        ref BoxFighter attacker = ref state.Fighters[1];
        attacker.Pos = new FixVec2(F(-35), default);
        attacker.Facing = 1;
        attacker.Move = move;
        attacker.AttackTicks = Moves.Get(move).Hits[0].From - 1;
        Simulation.Step(state, [Idle, Idle]);
        return target.HitTick == 0;
    }

    [Theory, InlineData(Motion.Tech), InlineData(Motion.TechRoll)]
    public void ATechIsSafeUntilTick20(Motion motion)
    {
        Assert.False(IsHit(motion, 20));
        Assert.True(IsHit(motion, 21));
    }

    [Fact]
    public void LosingALifeEndsTheTumble()
    {
        var state = Tumbling(-490, stun: 200);
        Run(state, 1, Shield);
        for (int i = 0; i < 20 && state.Fighters[0].Falls == 0; i++) Run(state, 1, Idle);
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((Motion.Return, 0, 0, 0), (fighter.Motion, fighter.HitstunTicks, fighter.TechTicks, fighter.TechLockout));
    }

    [Fact]
    public void BeingGrabbedEndsTheTumble()
    {
        var state = Tumbling(20, stun: 0, players: 2);
        ref BoxFighter holder = ref state.Fighters[1];
        holder.Pos = new FixVec2(F(-35), default);
        holder.Facing = 1;
        holder.Move = MoveId.Grab;
        holder.AttackTicks = Moves.Get(MoveId.Grab).Grab!.From - 1;
        Simulation.Step(state, [Shield, Idle]);
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((Motion.Held, 0, 0), (fighter.Motion, fighter.TechTicks, fighter.TechLockout));
    }
}
