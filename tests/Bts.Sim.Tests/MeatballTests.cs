namespace Bts.Sim.Tests;

/// <summary>What sets Meatball with Glasses apart, and with him the rules that differ between characters.</summary>
public class MeatballTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;

    private readonly MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Meatball]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static InputFrame Special(int x = 0, int y = 0) => new((sbyte)x, (sbyte)y, Buttons.Special);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Meatball);

    private void Place(int mine, int others, int height = 0)
    {
        Me.Pos = new FixVec2(F(mine), F(height));
        Me.Facing = 1;
        Me.Grounded = height == 0;
        Movement.SetMotion(ref Me, height == 0 ? Motion.Stand : Motion.Air);
        Other.Pos = new FixVec2(F(others), default);
    }

    private void Run(int ticks, InputFrame mine, InputFrame others = default)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [mine, others]);
    }

    [Fact]
    public void WhoIsNotNamedIsJohnAndACopyKeepsEveryone()
    {
        Assert.Equal((FighterKind.Meatball, FighterKind.John), (Me.Kind, Other.Kind));
        var copy = MatchState.Create(2, 1);
        Assert.NotEqual(copy.Checksum(), _state.Checksum());
        copy.CopyFrom(_state);
        Assert.Equal(copy.Checksum(), _state.Checksum());
        Me.Pos = Me.Pos with { Y = F(BoxRules.BoundaryBottom - 1) };
        Run(1, Idle);
        Assert.Equal((1, FighterKind.Meatball), (Me.Falls, Me.Kind));
    }

    [Fact]
    public void AMoveFileOnlyNeedsWhatIsDifferent()
    {
        Assert.Same(Moves.Get(MoveId.Pummel), Data(MoveId.Pummel));
        Assert.NotEqual(Moves.Get(MoveId.Jab).Ticks, Data(MoveId.Jab).Ticks);
        Assert.Contains("punch is not a known field", Assert.Throws<FormatException>(
            () => Moves.Parse("""{ "punch": {} }""", "test.json", Moves.Base)).Message);
    }

    [Fact]
    public void TheSameHitLaunchesHimLessFar()
    {
        Combat.Launch(ref Me, F(20), 0, 1);
        Combat.Launch(ref Other, F(20), 0, 1);
        Assert.Equal(F(20), Other.Vel.X);
        Assert.InRange(Me.Vel.X.ToIntFloor(), 15, 16); // Four fifths, rounded down a little.
    }

    [Fact]
    public void HeRunsSlowerAndIsEasierToHit()
    {
        Place(-300, 300);
        Run(60, new InputFrame(100, 0, Buttons.None), new InputFrame(-100, 0, Buttons.None));
        Assert.True(Me.Pos.X + F(300) < F(300) - Other.Pos.X);

        // The same jab from the same distance, which only his wider body is in reach of.
        HitArea jab = Moves.Get(MoveId.Jab).Hits[0];
        foreach (var (kind, damage) in new[] { (FighterKind.John, 0), (FighterKind.Meatball, jab.Damage) })
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.John, kind]);
            state.Fighters[0].Pos = default;
            state.Fighters[1].Pos = new FixVec2(F(jab.X + jab.Width + 24), default);
            Simulation.Step(state, [new InputFrame(0, 0, Buttons.Attack), Idle]);
            for (int i = 0; i < 10; i++) Simulation.Step(state, [Idle, Idle]);
            Assert.Equal(damage, state.Fighters[1].Damage);
        }
    }

    [Fact]
    public void HeReachesEveryPlatformAndTheLedge()
    {
        Place(-220, 380);
        Run(25, new InputFrame(0, 0, Buttons.Jump));
        Run(20, Idle);
        Assert.Equal((true, F(100)), (Me.Grounded, Me.Pos.Y));

        Place(-470, 380, height: -230);
        Me.AirJumpsUsed = 1;
        Run(1, Special(60, 100));
        for (int i = 0; i < 90 && !Movement.IsOnLedge(Me) && !Me.Grounded; i++) Run(1, new InputFrame(100, 0, Buttons.None));
        Assert.True(Movement.IsOnLedge(Me) || Me.Grounded);
    }

    [Fact]
    public void TheSmallMeatballBouncesAlongTheFloorAndHitsOnce()
    {
        Place(-300, 380);
        Run(1, Special());
        Run(Data(MoveId.NeutralSpecial).Shot!.At, Idle);
        int bounces = 0;
        bool wasFalling = false;
        while (_state.Shots.Any(shot => shot.Move != MoveId.None) && Other.Damage == 0)
        {
            Shot shot = _state.Shots.Single(shot => shot.Move != MoveId.None);
            Assert.True(shot.Pos.Y >= default(Fix));
            if (wasFalling && shot.Vel.Y > default(Fix)) bounces++;
            wasFalling = shot.Vel.Y < default(Fix);
            Run(1, Idle);
        }
        Assert.InRange(bounces, 2, 5);

        Run(60, Idle);
        Place(-100, 60);
        Run(1, Special());
        Run(90, Idle);
        Assert.Equal(Data(MoveId.NeutralSpecial).Shot!.Damage, Other.Damage);
        Assert.DoesNotContain(_state.Shots, shot => shot.Move != MoveId.None);
    }

    [Fact]
    public void TheBashHitsHard()
    {
        Place(-100, 60);
        Run(1, Special(100));
        Run(30, Idle);
        Assert.Equal(Data(MoveId.SideSpecial).Hits[0].Damage, Other.Damage);
    }

    [Fact]
    public void AMissedBashLeavesHimOpen()
    {
        Place(-300, 380);
        Run(1, Special(100));
        Run(Data(MoveId.SideSpecial).Hits[0].To + 30, Idle);
        Assert.Equal(MoveId.SideSpecial, Me.Move);
    }

    [Theory, InlineData(100), InlineData(300), InlineData(600)]
    public void TheSlamFallsUntilThereIsGroundAndThenKnocksAway(int height)
    {
        Place(-110, -60, height);
        Run(1, Special(0, -100));
        Fix x = Me.Pos.X;
        int ticks = 0;
        while (!Me.Grounded && ticks++ < 80)
        {
            Assert.Equal(0, Other.Damage);
            Run(1, Idle);
        }
        Assert.Equal(x, Me.Pos.X);
        Assert.Equal(default, Me.Pos.Y);
        Assert.Equal(Data(MoveId.DownSpecial).Slam!.Land, Me.AttackTicks);
        Assert.Equal(Data(MoveId.DownSpecial).Hits[1].Damage, Other.Damage);
        Assert.True(Other.Vel.X > default(Fix) && Other.Vel.Y > default(Fix));
        Run(60, Idle);
        Assert.Equal((0, Motion.Stand), (Me.AttackTicks, Me.Motion));
    }

    [Theory, InlineData(-50, -1), InlineData(50, 1)]
    public void FromTheGroundHeHopsFirstAndTheSlamThrowsToBothSides(int offset, int side)
    {
        Place(0, offset);
        Run(1, Special(0, -100));
        Fix highest = default;
        for (int i = 0; i < 45 && Other.Damage == 0; i++)
        {
            Run(1, Idle);
            highest = Fix.Max(highest, Me.Pos.Y);
        }
        Assert.InRange(highest.ToIntFloor(), 60, 95);
        Assert.Equal(Data(MoveId.DownSpecial).Hits[1].Damage, Other.Damage);
        Assert.Equal(side, Other.Vel.X > default(Fix) ? 1 : -1);
    }

    [Fact]
    public void ASlamPastTheEdgeCostsALife()
    {
        Place(-500, 380, height: 200);
        Run(1, Special(0, -100));
        Run(90, Idle);
        Assert.Equal(1, Me.Falls);
        Assert.Equal(0, Me.AttackTicks);
    }

    [Fact]
    public void AHitStopsASlam()
    {
        Place(-110, 380, height: 400);
        Run(1, Special(0, -100));
        Run(15, Idle);
        Combat.Launch(ref Me, F(10), 60, 1);
        Combat.Stun(ref Me);
        Run(3, Idle);
        Assert.Equal(MoveId.None, Me.Move);
        Assert.True(Me.Vel.Y > default(Fix));
    }
}
