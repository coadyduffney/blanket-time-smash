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

    /// <summary>John lying on the floor, and an opponent standing at the same place.</summary>
    private static MatchState Lying(int ticks = 0, int x = 0, StageId stage = default)
    {
        var state = MatchState.Create(2, 1, stage: stage);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(F(x), default);
        fighter.Facing = 1;
        fighter.Motion = Motion.Down;
        fighter.MotionTicks = ticks;
        state.Fighters[1].Pos = new FixVec2(F(-35), default);
        state.Fighters[1].Facing = 1;
        return state;
    }

    private static void Play(MatchState state, int ticks, InputFrame input)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(state, [input, Idle]);
    }

    /// <summary>The opponent hits this tick, for the given damage.</summary>
    private static void Hit(MatchState state, int damage)
    {
        MoveId move = damage < 7 ? MoveId.Jab : MoveId.ForwardSmash;
        ref BoxFighter attacker = ref state.Fighters[1];
        HitArea area = Moves.Get(move).Hits[0];
        Assert.Equal(damage < 7, area.Damage < 7);
        attacker.Pos = state.Fighters[0].Pos - new FixVec2(F(area.X + 10), F(area.Y - 5));
        attacker.Move = move;
        attacker.HitMask = 0;
        attacker.FreezeTicks = 0;
        attacker.AttackTicks = area.From;
        Combat.ResolveHits(state);
        attacker.AttackTicks = 0;
        attacker.Move = MoveId.None;
        attacker.Pos = new FixVec2(F(-300), default);
        Assert.Equal(state.Tick, state.Fighters[0].HitTick);
    }

    public static TheoryData<int, int, Buttons> AnyInput => new()
    {
        { 0, 100, Buttons.None }, { 100, 0, Buttons.None }, { -100, 0, Buttons.None },
        { 0, 0, Buttons.Jump }, { 0, 0, Buttons.Shield }, { 0, 0, Buttons.Attack }, { 0, 0, Buttons.Special },
    };

    [Theory, MemberData(nameof(AnyInput))]
    public void NothingWorksBeforeTheThudIsOver(int x, int y, Buttons buttons)
    {
        var state = Lying();
        for (int i = 0; i < 25; i++)
        {
            Play(state, 1, i % 2 == 0 ? Stick(x, y, buttons) : Idle);
            Assert.Equal(Motion.Down, state.Fighters[0].Motion);
        }
    }

    [Theory]
    [InlineData(0, 100, Buttons.None), InlineData(0, 0, Buttons.Jump), InlineData(0, 0, Buttons.Shield)]
    public void UpJumpAndShieldGetUpOnTheSpot(int x, int y, Buttons buttons)
    {
        var state = Lying(25);
        Play(state, 1, Stick(x, y, buttons));
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal(Motion.GetUp, fighter.Motion);
        Play(state, 29, Idle);
        Assert.Equal(Motion.GetUp, fighter.Motion);
        Play(state, 1, Idle);
        Assert.Equal((Motion.Stand, default(Fix)), (fighter.Motion, fighter.Pos.X));
    }

    [Theory, InlineData(1), InlineData(-1)]
    public void TheStickRollsAway(int side)
    {
        var state = Lying(25);
        Play(state, 1, Stick(100 * side));
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal(Motion.GetUpRoll, fighter.Motion);
        Play(state, 34, Idle);
        Assert.Equal(Motion.GetUpRoll, fighter.Motion);
        Play(state, 1, Idle);
        Assert.Equal((Motion.Stand, F(130 * side)), (fighter.Motion, fighter.Pos.X));
    }

    [Fact]
    public void TheyGetUpByThemselvesAfterAWhile()
    {
        var state = Lying();
        Play(state, 85, Idle);
        Assert.Equal(Motion.Down, state.Fighters[0].Motion);
        Play(state, 1, Idle);
        Assert.Equal(Motion.GetUp, state.Fighters[0].Motion);
    }

    [Theory, InlineData(Motion.GetUp, 22), InlineData(Motion.GetUpRoll, 20)]
    public void GettingUpIsSafeOnlyAtFirst(Motion motion, int safeTo)
    {
        Assert.False(IsHit(motion, safeTo));
        Assert.True(IsHit(motion, safeTo + 1));
    }

    [Fact]
    public void NobodyCanGrabSomeoneLyingDown()
    {
        foreach (var motion in new[] { Motion.Stand, Motion.Down })
        {
            var state = Lying();
            state.Fighters[0].Motion = motion;
            state.Fighters[1].Move = MoveId.Grab;
            state.Fighters[1].AttackTicks = Moves.Get(MoveId.Grab).Grab!.From - 1;
            Play(state, 1, Idle);
            Assert.Equal(motion == Motion.Stand, state.Fighters[0].Motion == Motion.Held);
        }
    }

    [Theory, InlineData(FighterKind.John), InlineData(FighterKind.Meatball), InlineData(FighterKind.Anne)]
    public void AHighAttackMissesThem(FighterKind kind)
    {
        var state = Lying();
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Kind = kind;
        int height = Bodies.Get(kind).CrouchHeight * 2 / 3;
        Assert.True(Combat.Overlaps(state.Fighters[1], fighter, 0, height - 1, 80, 20));
        Assert.False(Combat.Overlaps(state.Fighters[1], fighter, 0, height, 80, 20));
    }

    [Fact]
    public void AWeakHitForcesThemUpWithoutAChoice()
    {
        var state = Lying(40);
        ref BoxFighter fighter = ref state.Fighters[0];
        Hit(state, 4);
        Assert.Equal((Motion.Down, true, true), (fighter.Motion, fighter.MustGetUp, fighter.Grounded));
        Assert.Equal((Moves.Get(MoveId.Jab).Hits[0].Damage, 0), (fighter.Damage, fighter.HitstunTicks));

        Play(state, fighter.FreezeTicks, Stick(-100));
        Play(state, 12, Stick(-100));
        Assert.Equal(Motion.Down, fighter.Motion);
        Play(state, 1, Stick(-100));
        Assert.Equal((Motion.GetUp, false), (fighter.Motion, fighter.MustGetUp));
    }

    [Fact]
    public void ASecondWeakHitLaunchesThem()
    {
        var state = Lying(40);
        Hit(state, 4);
        state.Tick++;
        Hit(state, 4);
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((false, false), (fighter.Grounded, fighter.MustGetUp));
        Assert.True(fighter.HitstunTicks > 0);
    }

    [Fact]
    public void AStrongHitLaunchesThemFromTheFloor()
    {
        var state = Lying(40);
        Hit(state, 16);
        Assert.Equal((false, false), (state.Fighters[0].Grounded, state.Fighters[0].MustGetUp));
    }

    [Theory]
    [InlineData(Motion.Down, 1), InlineData(Motion.Down, -1), InlineData(Motion.GetUp, 1)]
    [InlineData(Motion.GetUpRoll, 1), InlineData(Motion.GetUpRoll, -1), InlineData(Motion.Tech, 1)]
    [InlineData(Motion.TechRoll, 1), InlineData(Motion.TechRoll, -1)]
    public void TheyStayOnWhatTheyFellOn(Motion motion, int side)
    {
        var state = Lying();
        int edge = state.Stage.FloorHalfWidth;
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(F(side * (edge - 2)), default);
        fighter.Facing = (sbyte)-side;
        fighter.Motion = motion;
        fighter.Vel = new FixVec2(F(side * 9), default);
        for (int i = 0; i < 30; i++)
        {
            Play(state, 1, Idle);
            Assert.True(fighter.Grounded);
        }
        Assert.Equal(F(side * edge), fighter.Pos.X);
    }

    [Theory, InlineData(Buttons.Attack), InlineData(Buttons.Smash), InlineData(Buttons.Special)]
    public void AttackSmashOrSpecialGetsUpSwinging(Buttons button)
    {
        var state = Lying(25);
        state.Fighters[1].Pos = new FixVec2(F(-300), default); // Out of reach, or the hit would stop both for a moment.
        Play(state, 1, Stick(0, 0, button));
        ref BoxFighter fighter = ref state.Fighters[0];
        Assert.Equal((Motion.GetUpAttack, MoveId.GetUpAttack), (fighter.Motion, fighter.Move));
        Play(state, Moves.Get(MoveId.GetUpAttack).Ticks - 1, Idle);
        Assert.Equal(Motion.GetUpAttack, fighter.Motion);
        Play(state, 1, Idle);
        Assert.Equal((Motion.Stand, 0, default(Fix)), (fighter.Motion, fighter.AttackTicks, fighter.Pos.X));
    }

    [Theory, InlineData(1), InlineData(-1)]
    public void TheGetUpAttackHitsBothSides(int facing)
    {
        var state = MatchState.Create(3, 1);
        for (int i = 0; i < 3; i++) state.Fighters[i].Pos = new FixVec2(F(i == 1 ? -40 : i == 2 ? 40 : 0), default);
        state.Fighters[0].Facing = (sbyte)facing;
        state.Fighters[0].Motion = Motion.Down;
        state.Fighters[0].MotionTicks = 25;
        Simulation.Step(state, [Stick(0, 0, Buttons.Attack), Idle, Idle]);
        for (int i = 0; i < 45; i++) Simulation.Step(state, [Idle, Idle, Idle]);
        Assert.Equal((6, 6), (state.Fighters[1].Damage, state.Fighters[2].Damage));
        Assert.True(state.Fighters[1].Pos.X < F(-60) && state.Fighters[2].Pos.X > F(60));
    }

    [Theory]
    [InlineData(1, 4), InlineData(1, -4), InlineData(1, 12), InlineData(1, -12)]
    [InlineData(-1, 4), InlineData(-1, -4), InlineData(-1, 12), InlineData(-1, -12)]
    public void TheGetUpAttackLaunchesSomeoneCloseAwayToo(int facing, int at)
    {
        var state = MatchState.Create(2, 1);
        state.Fighters[0].Pos = default;
        state.Fighters[1].Pos = new FixVec2(F(at), default);
        state.Fighters[0].Facing = (sbyte)facing;
        state.Fighters[0].Motion = Motion.Down;
        state.Fighters[0].MotionTicks = 25;
        Simulation.Step(state, [Stick(0, 0, Buttons.Attack), Idle]);
        for (int i = 0; i < 45; i++) Simulation.Step(state, [Idle, Idle]);
        Assert.Equal(6, state.Fighters[1].Damage);
        Assert.True(at > 0 ? state.Fighters[1].Pos.X > F(60) : state.Fighters[1].Pos.X < F(-60));
    }

    [Fact]
    public void TheGetUpAttackIsSafeUntilTick16()
    {
        Assert.False(IsHit(Motion.GetUpAttack, 16));
        Assert.True(IsHit(Motion.GetUpAttack, 17));
    }

    [Fact]
    public void AfterAWeakHitTheyCannotGetUpSwinging()
    {
        var state = Lying(40);
        Hit(state, 4);
        for (int i = 0; i < 40; i++)
        {
            Play(state, 1, i % 2 == 0 ? Stick(0, 0, Buttons.Attack) : Idle);
            Assert.NotEqual(Motion.GetUpAttack, state.Fighters[0].Motion);
        }
    }

    [Fact]
    public void PracticeBotsTechAboutOneTimeInThree()
    {
        int techs = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var state = Tumbling(250, stun: 100);
            var bot = new Bts.Game.BotInput(seed);
            ref BoxFighter fighter = ref state.Fighters[0];
            while (!fighter.Grounded) Simulation.Step(state, [bot.Next(fighter, state.Stage)]);
            if (fighter.Motion is Motion.Tech or Motion.TechRoll) techs++;
        }
        Assert.InRange(techs, 75, 125);
    }
}
