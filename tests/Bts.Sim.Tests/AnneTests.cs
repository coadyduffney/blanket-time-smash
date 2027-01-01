using Bts.Game;

namespace Bts.Sim.Tests;

/// <summary>What sets Anne apart: puddles, a charge that cannot be stopped, and healing.</summary>
public class AnneTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Sit = new(0, -100, Buttons.Special);

    private readonly MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Anne]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static InputFrame Special(int x = 0, int y = 0) => new((sbyte)x, (sbyte)y, Buttons.Special);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Anne);

    private static Puddle Coffee => Data(MoveId.NeutralSpecial).Shot!.Puddle!;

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

    private Shot[] Flying => [.. _state.Shots.Where(shot => shot.Move != MoveId.None)];

    /// <summary>Throws a coffee with nobody near, and waits for it to spill.</summary>
    private Shot Spill()
    {
        Run(1, Special());
        for (int i = 0; i < 120 && !Flying.Any(shot => shot.Spilled); i++) Run(1, Idle);
        return Flying.Single();
    }

    [Fact]
    public void TheCoffeeSpillsWhereItLandsAndDriesUp()
    {
        Place(-300, 380);
        Shot puddle = Spill();
        Assert.Equal(default, puddle.Pos.Y);
        Assert.InRange(puddle.Pos.X.ToIntFloor(), -150, 50);
        Assert.Equal(_state.Tick - 1, Me.BurstTick);
        Run(Coffee.Life, Idle);
        Assert.Single(Flying);
        Run(1, Idle);
        Assert.Empty(Flying);
        Assert.Equal(0, Other.Damage);
    }

    [Fact]
    public void AnyoneElseInThePuddleHopsAgainAndAgain()
    {
        Place(-300, 380);
        Shot puddle = Spill();
        Me.Pos = puddle.Pos;
        Other.Pos = puddle.Pos;
        Run(1, Idle);
        Assert.Equal((0, Coffee.Damage), (Me.Damage, Other.Damage));
        Assert.True(Other.Vel.Y > default(Fix) && !Other.Grounded);
        int burns = 1;
        for (int i = 0; i < Coffee.Life - 5; i++)
        {
            int before = Other.Damage;
            Run(1, Idle);
            if (Other.Damage > before) burns++;
        }
        Assert.InRange(burns, 4, Coffee.Life / Coffee.Every + 1);
        Assert.Equal((0, burns * Coffee.Damage), (Me.Damage, Other.Damage));
    }

    /// <summary>A burn is a nuisance, not a trap.</summary>
    [Fact]
    public void ThereIsTimeToWalkOutOfThePuddle()
    {
        Place(-300, 380);
        Other.Pos = Spill().Pos;
        Run(60, Idle, new InputFrame(100, 0, Buttons.None));
        Assert.Equal(Coffee.Damage, Other.Damage);
    }

    [Fact]
    public void AShieldStopsTheBurnAndWhoeverIsInTheAirIsSafe()
    {
        Place(-300, 380);
        Shot puddle = Spill();
        Other.Pos = puddle.Pos + new FixVec2(default, F(3));
        Other.Grounded = false;
        Movement.SetMotion(ref Other, Motion.Air);
        Other.Vel = new FixVec2(default, F(8));
        Run(5, Idle);
        Assert.Equal(0, Other.Damage);

        Other.Pos = puddle.Pos;
        Other.Grounded = true;
        Movement.SetMotion(ref Other, Motion.Shield);
        Run(3, Idle, new InputFrame(0, 0, Buttons.Shield));
        Assert.Equal(0, Other.Damage);
        Assert.NotEqual(BoxRules.Never, Other.BlockTick);
    }

    [Fact]
    public void ADirectHitLeavesNoPuddle()
    {
        Place(-150, 60);
        Run(1, Special());
        for (int i = 0; i < 90 && Other.Damage == 0; i++)
        {
            if (Flying.Length > 0) Other.Pos = Flying[0].Pos;
            Run(1, Idle);
        }
        Assert.Equal(Data(MoveId.NeutralSpecial).Shot!.Damage, Other.Damage);
        Assert.Empty(Flying);
    }

    [Fact]
    public void ANewCoffeeDriesUpTheOldPuddle()
    {
        Place(-300, 380);
        Spill();
        Run(30, Idle);
        Run(1, Special());
        Run(Data(MoveId.NeutralSpecial).Shot!.At, Idle);
        Assert.False(Assert.Single(Flying).Spilled);
    }

    [Fact]
    public void ThePuddleStaysOnThePlatform()
    {
        Place(-320, 380, height: 101);
        Run(40, Idle); // Past the edge of the left platform, so the cup lands near its other edge.
        Me.Pos = new FixVec2(F(-294), F(100));
        Me.Grounded = true;
        Shot puddle = Spill();
        Surface platform = _state.Stage.Surfaces.First(s => F(s.Y) == puddle.Pos.Y);
        Assert.True(Fix.Abs(puddle.Pos.X - F(platform.X)) + F(Coffee.Width / 2) <= F(platform.HalfWidth));
    }

    [Theory, InlineData(0), InlineData(250)]
    public void TheWalkerGoesOnUntilItHitsSomeone(int distance)
    {
        Place(-300, -200 + distance);
        Run(1, Special(100));
        int ticks = 0;
        while (Other.Damage == 0 && ticks++ < 120) Run(1, Idle);
        Assert.Equal(Data(MoveId.SideSpecial).Hits[0].Damage, Other.Damage);
        Run(20, Idle);
        Assert.True(Me.AttackTicks >= Data(MoveId.SideSpecial).Charge!.Stop);
        Run(40, Idle);
        Assert.Equal((MoveId.None, true), (Me.Move, Me.Grounded));
    }

    [Fact]
    public void AShieldStopsTheWalkerToo()
    {
        Place(-200, 0);
        Movement.SetMotion(ref Other, Motion.Shield);
        Run(1, Special(100), new InputFrame(0, 0, Buttons.Shield));
        Run(60, Idle, new InputFrame(0, 0, Buttons.Shield));
        Assert.Equal(0, Other.Damage);
        Assert.NotEqual(BoxRules.Never, Other.BlockTick);
        Assert.True(Me.Pos.X < F(0));
    }

    /// <summary>Nothing she presses helps, and neither does the edge. Afterwards she can still save herself.</summary>
    [Fact]
    public void WithoutAnyoneInTheWaySheRunsOffTheEdgeAndCanGetBack()
    {
        Place(0, -350);
        Run(1, Special(100));
        for (int i = 0; i < 100 && Me.Grounded; i++)
        {
            Run(1, i % 2 == 0 ? new InputFrame(-100, 0, Buttons.Jump | Buttons.Shield) : Idle);
            Assert.Equal(MoveId.SideSpecial, Me.Move);
        }
        Assert.False(Me.Grounded);
        Assert.True(Me.Pos.X > F(_state.Stage.FloorHalfWidth));

        var bot = new BotInput(1);
        for (int i = 0; i < 400 && Me.Falls == 0 && !Me.Grounded && !Movement.IsOnLedge(Me); i++) Run(1, bot.Next(Me, _state.Stage));
        Assert.Equal(0, Me.Falls);
    }

    [Fact]
    public void AHitStopsTheWalker()
    {
        Place(-300, 380);
        Run(1, Special(100));
        Run(25, Idle);
        Assert.True(Combat.IsCharging(Me));
        Combat.Launch(ref Me, F(10), 120, 1);
        Combat.Stun(ref Me);
        Run(2, Idle);
        Assert.Equal(MoveId.None, Me.Move);
    }

    [Fact]
    public void SheHealsForAsLongAsSheSits()
    {
        Rest rest = Data(MoveId.DownSpecial).Rest!;
        Place(-300, 380);
        Me.Damage = 50;
        Run(rest.From + 10 * rest.Every, Sit);
        Assert.True(Combat.IsResting(Me));
        Assert.Equal(40, Me.Damage);
        Run(Data(MoveId.DownSpecial).Ticks - rest.From + 1, Idle);
        Assert.Equal((MoveId.None, 40), (Me.Move, Me.Damage));
    }

    [Fact]
    public void HealingEndsAtZeroAndATapHealsNothing()
    {
        Rest rest = Data(MoveId.DownSpecial).Rest!;
        Place(-300, 380);
        Me.Damage = 2;
        Run(rest.From + 5 * rest.Every, Sit);
        Assert.Equal(0, Me.Damage);

        Run(60, Idle);
        Me.Damage = 30;
        Run(1, Sit);
        Run(60, Idle);
        Assert.Equal((30, MoveId.None), (Me.Damage, Me.Move));
    }

    [Fact]
    public void SheIsDefencelessWhileSittingAndCannotSitInTheAir()
    {
        Place(0, -50);
        Other.Facing = 1;
        Run(40, Sit);
        Run(20, Sit, new InputFrame(0, 0, Buttons.Attack));
        Assert.Equal(Moves.Get(MoveId.Jab).Hits[0].Damage, Me.Damage);

        Place(-300, 380, height: 300);
        Me.HitstunTicks = 0;
        Combat.Stop(ref Me);
        Me.SpecialHeld = false;
        Run(3, Sit);
        Assert.Equal(MoveId.None, Me.Move);
    }

    [Fact]
    public void TheGeyserScaldsWhoeverIsBelow()
    {
        Place(0, 0);
        Other.SafeTicks = 14; // So that only the later part can hit.
        Run(1, Special(0, 100));
        Run(25, Idle);
        Assert.Equal(Data(MoveId.UpSpecial).Hits[1].Damage, Other.Damage);
        Assert.True(Me.Pos.Y > F(150));
    }

    [Fact]
    public void SheGetsBackFromFarOutsideTheStage()
    {
        Place(-470, 380, height: -170);
        Me.AirJumpsUsed = 1;
        Run(1, Special(60, 100));
        for (int i = 0; i < 120 && !Movement.IsOnLedge(Me) && !Me.Grounded; i++) Run(1, new InputFrame(100, 0, Buttons.None));
        Assert.True(Movement.IsOnLedge(Me) || Me.Grounded);
    }

    [Fact]
    public void SheIsLaunchedFurtherThanJohn()
    {
        Combat.Launch(ref Me, F(20), 0, 1);
        Assert.InRange(Me.Vel.X.ToIntFloor(), 24, 25);
    }
}
