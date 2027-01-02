namespace Bts.Sim.Tests;

/// <summary>What sets Lollzy apart: a bump that changes his speed, a live cable, and a ladder that zaps at the top.</summary>
public class LollzyTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Bump = new(0, -100, Buttons.Special);

    private readonly MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Lollzy]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Lollzy);

    private static Boost Boost => Data(MoveId.DownSpecial).Boost!;

    private void Place(int mine, int others, int height = 0)
    {
        Me.Pos = new FixVec2(F(mine), F(height));
        Me.Vel = default;
        Me.Facing = 1;
        Me.Grounded = height == 0;
        Movement.SetMotion(ref Me, height == 0 ? Motion.Stand : Motion.Air);
        Other.Pos = new FixVec2(F(others), default);
    }

    private void Run(int ticks, InputFrame mine, InputFrame others = default)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [mine, others]);
    }

    /// <summary>How far he gets in 8 ticks, once he is up to speed.</summary>
    private Fix Distance(InputFrame input, int boostTicks)
    {
        Place(-300, 380);
        Me.BoostTicks = 0;
        Me.TiltX = 0;
        Run(25, input);
        Me.BoostTicks = boostTicks;
        Fix start = Me.Pos.X;
        Run(8, input);
        return Me.Pos.X - start;
    }

    private static void AssertNear(Fix expected, Fix actual) =>
        Assert.True(actual > expected - F(1) && actual < expected + F(1), $"{actual} instead of {expected}");

    [Fact]
    public void BumpMakesHimFasterAndThenSlower()
    {
        Place(0, 380);
        Run(Boost.At - 1, Bump);
        Assert.Equal((0, 100), (Me.BoostTicks, Combat.SpeedOf(Me)));
        Run(1, Idle);
        Assert.Equal((135, Boost.Cooldown), (Combat.SpeedOf(Me), Me.RepackTicks));
        Run(Boost.Lasts - 1, Idle);
        Assert.Equal(135, Combat.SpeedOf(Me));
        Run(1, Idle);
        Assert.Equal(75, Combat.SpeedOf(Me));
        Run(Boost.Crash - 1, Idle);
        Assert.Equal(75, Combat.SpeedOf(Me));
        Run(1, Idle);
        Assert.Equal(100, Combat.SpeedOf(Me));
    }

    [Theory, InlineData(100), InlineData(45)]
    public void SpeedCountsForRunningAndWalking(int stick)
    {
        var input = new InputFrame((sbyte)stick, 0, Buttons.None);
        Fix usual = Distance(input, 0);
        AssertNear(usual * Fix.Ratio(135, 100), Distance(input, Boost.Crash + 100));
        AssertNear(usual * Fix.Ratio(75, 100), Distance(input, 100));
    }

    [Fact]
    public void SpeedCountsForTheDash()
    {
        Fix[] ways = new Fix[2];
        for (int i = 0; i < 2; i++)
        {
            Place(-300, 380);
            Me.TiltX = 0;
            Me.BoostTicks = i * (Boost.Crash + 100);
            Run(2, Right);
            Assert.Equal(Motion.Dash, Me.Motion);
            Fix start = Me.Pos.X;
            Run(4, Right);
            ways[i] = Me.Pos.X - start;
            Run(40, Idle);
        }
        AssertNear(ways[0] * Fix.Ratio(135, 100), ways[1]);
    }

    [Fact]
    public void SpeedRunsOutInTheMiddleOfARun()
    {
        Place(-300, 380);
        Run(25, Right);
        Me.BoostTicks = Boost.Crash + 2;
        Run(1, Right);
        Fix before = Me.Pos.X;
        Run(1, Right);
        Assert.Equal(Motion.Run, Me.Motion);
        Assert.Equal(Bodies.Get(FighterKind.Lollzy).RunSpeed * Fix.Ratio(75, 100), Me.Pos.X - before);
    }

    [Fact]
    public void MossStillSlowsHim()
    {
        var state = MatchState.Create(2, 1, default, [FighterKind.Lollzy, FighterKind.Moss]);
        ref BoxFighter me = ref state.Fighters[0];
        state.Fighters[1].Pos = new FixVec2(F(-100), default);
        state.Fighters[1].Facing = 1;
        me.Pos = new FixVec2(F(380), default);
        Simulation.Step(state, [Idle, new InputFrame(0, 0, Buttons.Special)]);
        for (int i = 0; i < 160 && !state.Shots.Any(shot => shot.Spilled); i++) Simulation.Step(state, [Idle, Idle]);
        Shot moss = state.Shots.Single(shot => shot.Spilled);
        me.Pos = new FixVec2(moss.Pos.X - F(30), default);
        me.BoostTicks = Boost.Crash + 100;
        for (int i = 0; i < 3; i++) Simulation.Step(state, [Right, Idle]);
        Fix before = me.Pos.X, speed = me.Vel.X;
        Simulation.Step(state, [Right, Idle]);
        AssertNear(speed * Fix.Ratio(135, 100) * Fix.Ratio(45, 100), me.Pos.X - before);
        Assert.True(me.Pos.X - before < speed * Fix.Ratio(7, 10));
    }

    [Fact]
    public void AHitBeforeTheSniffStopsIt()
    {
        Place(0, -45);
        Other.Facing = 1;
        Run(10, Bump);
        Run(60, Idle, new InputFrame(0, 0, Buttons.Attack));
        Assert.True(Me.Damage > 0);
        Assert.Equal((0, 0), (Me.BoostTicks, Me.RepackTicks));
    }

    [Fact]
    public void TheBaggieHasToBeReady()
    {
        Place(0, 380);
        Run(1, Bump);
        Run(Boost.Lasts + 60, Idle);
        int left = Me.BoostTicks;
        Assert.Equal(75, Combat.SpeedOf(Me));
        Run(1, Bump);
        Run(39, Idle);
        Assert.Equal(left - 40, Me.BoostTicks);

        Run(Boost.Cooldown, Idle);
        Run(1, Bump);
        Run(Boost.At, Idle);
        Assert.Equal(135, Combat.SpeedOf(Me));
    }

    [Fact]
    public void JumpsAndAttacksStayTheSame()
    {
        foreach (InputFrame second in new[] { new InputFrame(100, 0, Buttons.Jump), new InputFrame(100, 0, Buttons.Special) })
        {
            Fix[] ways = new Fix[2];
            for (int i = 0; i < 2; i++)
            {
                Place(-300, 380);
                Me.TiltX = 0;
                Me.BoostTicks = i * (Boost.Crash + 200);
                Run(1, second);
                Fix start = Me.Pos.X;
                Run(15, second);
                ways[i] = Me.Pos.X - start;
                Run(120, Idle);
            }
            Assert.Equal(ways[0], ways[1]);
        }
    }

    [Fact]
    public void LosingALifeEndsIt()
    {
        Place(0, 380);
        Me.BoostTicks = Boost.Crash + 200;
        Me.Pos = Me.Pos with { Y = F(BoxRules.BoundaryBottom - 1) };
        Run(1, Idle);
        Assert.Equal((1, 0, 0), (Me.Falls, Me.BoostTicks, Me.RepackTicks));
    }

    [Fact]
    public void BoostIsPartOfTheChecksum()
    {
        ulong before = _state.Checksum();
        Me.BoostTicks = 5;
        Assert.NotEqual(before, _state.Checksum());
    }

    [Fact]
    public void PouchBounces()
    {
        Place(-300, 380);
        Run(1, new InputFrame(0, 0, Buttons.Special));
        bool rose = false;
        int lowest = int.MaxValue;
        for (int i = 0; i < 60; i++)
        {
            Run(1, Idle);
            if (!_state.Shots.Any(shot => shot.Move != MoveId.None)) continue;
            int height = (int)(_state.Shots.First(shot => shot.Move != MoveId.None).Pos.Y.Raw / F(1).Raw);
            rose |= height > lowest + 2;
            lowest = Math.Min(lowest, height);
        }
        Assert.True(rose, "It does not come up again.");

        Place(-300, -200);
        Run(80, Idle);
        Run(1, new InputFrame(0, 0, Buttons.Special));
        Run(40, Idle);
        Assert.Equal((3, 3), (Data(MoveId.NeutralSpecial).Shot!.Damage, Other.Damage));
    }

    [Fact]
    public void CableZapsWhoeverStepsOnItButNotHim()
    {
        Place(-100, 380);
        Run(1, new InputFrame(100, 0, Buttons.Special));
        for (int i = 0; i < 120 && !_state.Shots.Any(shot => shot.Spilled); i++) Run(1, Idle);
        Shot cable = _state.Shots.Single(shot => shot.Spilled);
        Assert.Equal(6, Data(MoveId.SideSpecial).Shot!.Damage);

        Run(30, Idle);
        Me.Pos = Other.Pos = new FixVec2(cable.Pos.X, default);
        Run(2, Idle);
        Assert.Equal((0, 3, false), (Me.Damage, Other.Damage, Other.Grounded));
        Assert.True(Me.Grounded);

        Other.Pos = new FixVec2(F(380), default);
        Run(240, Idle);
        Assert.DoesNotContain(_state.Shots, shot => shot.Move != MoveId.None);
    }

    [Fact]
    public void CableThrownOffTheEdgeLeavesNothing()
    {
        Place(415, 0);
        Run(1, new InputFrame(100, 0, Buttons.Special));
        bool flew = false;
        for (int i = 0; i < 200; i++)
        {
            Run(1, Idle);
            flew |= _state.Shots.Any(shot => shot.Move != MoveId.None);
            Assert.DoesNotContain(_state.Shots, shot => shot.Spilled);
        }
        Assert.True(flew);
        Assert.DoesNotContain(_state.Shots, shot => shot.Move != MoveId.None);
    }

    /// <summary>Climbs past someone who waits at a height, and says how hard the ladder hits them.</summary>
    private (int Damage, int Power) Climb(int x, int height)
    {
        Place(0, x);
        Other.Pos = new FixVec2(F(x), F(height));
        Other.Grounded = height == 0;
        Movement.SetMotion(ref Other, height == 0 ? Motion.Stand : Motion.Return);
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(5, Idle);
        for (int i = 0; i < 30 && Other.Damage == 0; i++)
        {
            if (height > 0)
            {
                Movement.SetMotion(ref Other, Motion.Air);
                Other.SafeTicks = 0;
                Other.Vel = default;
                Other.Pos = new FixVec2(F(x), F(height));
            }
            Run(1, Idle);
        }
        return (Other.Damage, Other.HitPower);
    }

    [Fact]
    public void LadderHitsWeaklyLowDown() => Assert.Equal(4, Climb(22, 0).Damage);

    [Fact]
    public void LadderZapsAtTheTop()
    {
        var (damage, power) = Climb(56, 245);
        Assert.Equal(10, damage);
        Assert.True(power > new LollzyTests().Climb(22, 0).Power + 2, $"{power}");
    }

    [Fact]
    public void LadderClimbsAsHighAsDrillBits()
    {
        int[] tops = new int[2];
        foreach (var (i, kind) in new[] { (0, FighterKind.Drill), (1, FighterKind.Lollzy) })
        {
            var state = MatchState.Create(2, 1, default, [kind]);
            state.Fighters[0].Pos = new FixVec2(F(-420), default);
            state.Fighters[0].Facing = -1;
            bool wasHelpless = false;
            for (int tick = 0; tick < 60; tick++)
            {
                Simulation.Step(state, [tick == 0 ? new InputFrame(0, 100, Buttons.Special) : Idle, Idle]);
                tops[i] = Math.Max(tops[i], (int)(state.Fighters[0].Pos.Y.Raw / F(1).Raw));
                wasHelpless |= state.Fighters[0].Motion == Motion.Helpless;
            }
            Assert.True(wasHelpless);
        }
        Assert.InRange(tops[1], tops[0] - 10, tops[0] + 10);
    }

    [Fact]
    public void GrabReachesFarAndIsSlowToMiss()
    {
        Move mine = Data(MoveId.Grab), johns = Moves.Get(MoveId.Grab);
        Assert.True(mine.Grab!.X + mine.Grab.Width > johns.Grab!.X + johns.Grab.Width + 20);
        Assert.True(mine.Ticks >= 44);
    }

    [Theory, InlineData(45, 13), InlineData(75, 13), InlineData(95, 18)]
    public void TheWhipIsStrongestAtItsTip(int distance, int damage)
    {
        Place(0, distance);
        Run(1, new InputFrame(0, 0, Buttons.Smash));
        Run(40, Idle);
        Assert.Equal(damage, Other.Damage);
    }
}
