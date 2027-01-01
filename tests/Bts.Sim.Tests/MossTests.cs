using Bts.Game;

namespace Bts.Sim.Tests;

/// <summary>What sets Moss Guy apart: moss that slows, a heal with a cooldown, and a vine.</summary>
public class MossTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Bong = new(0, -100, Buttons.Special);

    private readonly MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Moss]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Moss);

    private static Smack Smack => Data(MoveId.DownSpecial).Smack!;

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

    private Shot GrowMoss()
    {
        Run(1, new InputFrame(0, 0, Buttons.Special));
        for (int i = 0; i < 120 && !_state.Shots.Any(shot => shot.Spilled); i++) Run(1, Idle);
        Run(40, Idle);
        return _state.Shots.Single(shot => shot.Spilled);
    }

    [Fact]
    public void MossSlowsOthersOnTheGroundAndHurtsNobody()
    {
        Place(-100, 380); // From here it passes between the platforms.
        Shot moss = GrowMoss();
        Assert.Equal(default, moss.Pos.Y);
        Fix middle = moss.Pos.X;
        Me.Pos = Other.Pos = new FixVec2(middle - F(40), default);
        Run(1, Idle);
        Fix start = Other.Pos.X;
        Run(8, Right, Right);
        Fix mine = Me.Pos.X - start, theirs = Other.Pos.X - start;
        Assert.True(theirs > default(Fix) && theirs < mine * Fix.Ratio(2, 3), $"{theirs} against {mine}");
        Assert.Equal((0, BoxRules.Never), (Other.Damage, Other.HitTick));

        // Above it, nothing holds them.
        Other.Pos = new FixVec2(middle - F(40), F(30));
        Other.Grounded = false;
        Movement.SetMotion(ref Other, Motion.Air);
        Other.Vel = new FixVec2(F(5), F(5));
        Fix before = Other.Pos.X;
        Run(1, Idle, Right);
        Assert.Equal(Other.Vel.X, Other.Pos.X - before);
    }

    [Fact]
    public void QuickSmackHealsOnceUntilTheBowlIsRepacked()
    {
        Place(-300, 380);
        Me.Damage = 50;
        Run(Smack.At - 1, Bong);
        Assert.Equal(50, Me.Damage);
        Run(1, Idle);
        Assert.Equal((50 - Smack.Heal, Smack.Cooldown), (Me.Damage, Me.RepackTicks));
        Run(60, Idle);
        Assert.Equal(MoveId.None, Me.Move);

        Run(1, Bong);
        Run(80, Idle);
        Assert.Equal(50 - Smack.Heal, Me.Damage);

        Run(Smack.Cooldown, Idle);
        Run(1, Bong);
        Run(80, Idle);
        Assert.Equal(50 - 2 * Smack.Heal, Me.Damage);
    }

    [Fact]
    public void HealingStopsAtZeroAndANewLifeComesWithAFullBowl()
    {
        Place(-300, 380);
        Me.Damage = 3;
        Run(Smack.At, Bong);
        Assert.Equal(0, Me.Damage);
        Me.Pos = Me.Pos with { Y = F(BoxRules.BoundaryBottom - 1) };
        Run(1, Idle);
        Assert.Equal((1, 0), (Me.Falls, Me.RepackTicks));
    }

    [Fact]
    public void AHitBeforeTheSmackStopsIt()
    {
        Place(0, -45);
        Me.Damage = 50;
        Other.Facing = 1;
        Run(15, Bong);
        Run(60, Idle, new InputFrame(0, 0, Buttons.Attack));
        Assert.Equal(50 + Moves.Get(MoveId.Jab).Hits[0].Damage, Me.Damage);
        Assert.Equal(0, Me.RepackTicks);
    }

    [Theory, InlineData(-40, -1), InlineData(40, 1)]
    public void TheCoughPushesAwayOnBothSides(int offset, int side)
    {
        Place(0, offset);
        Run(1, Bong);
        for (int i = 0; i < 60 && Other.Damage == 0; i++) Run(1, Idle);
        Assert.Equal(Data(MoveId.DownSpecial).Hits[0].Damage, Other.Damage);
        Assert.Equal(side, Other.Vel.X > default(Fix) ? 1 : -1);
    }

    [Fact]
    public void TheKickGoesThroughPeopleAndThenLeavesHimOpen()
    {
        Place(-150, -40);
        Run(1, new InputFrame(100, 0, Buttons.Special));
        Run(50, Idle);
        Assert.Equal(Data(MoveId.SideSpecial).Hits[0].Damage, Other.Damage);
        Assert.True(Me.Pos.X > F(0));
        Assert.Equal(MoveId.SideSpecial, Me.Move);
    }

    [Theory]
    [InlineData(-600, -150, 1)]
    [InlineData(600, -300, -1)]
    [InlineData(-440, -250, 1)]
    public void TheVinePullsHimToTheLedge(int x, int y, int facing)
    {
        Place(x, 0, y);
        Me.Facing = (sbyte)facing;
        Run(1, new InputFrame(0, 100, Buttons.Special));
        bool wasReeling = false;
        for (int i = 0; i < 60 && !Movement.IsOnLedge(Me); i++)
        {
            Run(1, Idle);
            wasReeling |= Combat.IsReeling(Me);
        }
        Assert.True(wasReeling);
        Assert.Equal((Motion.LedgeHang, MoveId.None, 0), (Me.Motion, Me.Move, Me.Falls));
        Assert.Equal((sbyte)facing, Me.Facing);
    }

    /// <summary>From the floor to a side platform, from there to the top one, and from the air.</summary>
    [Theory]
    [InlineData(-290, 0, 1, 100)]
    [InlineData(290, 0, -1, 100)]
    [InlineData(-150, 0, -1, 100)]
    [InlineData(-120, 100, 1, 200)]
    [InlineData(-90, 130, 1, 200)]
    public void TheVinePullsHimUpOntoAPlatform(int x, int y, int facing, int platform)
    {
        Place(x, 380, y);
        Me.Facing = (sbyte)facing;
        Run(1, new InputFrame(0, 100, Buttons.Special));
        bool wasReeling = false;
        for (int i = 0; i < 60 && Me.Motion != Motion.AttackLanding; i++)
        {
            Run(1, Idle);
            wasReeling |= Combat.IsReeling(Me);
        }
        Assert.True(wasReeling);
        Assert.Equal((Motion.AttackLanding, MoveId.None, true), (Me.Motion, Me.Move, Me.Grounded));
        Assert.Equal(F(platform), Me.Pos.Y);
        Assert.Equal(Data(MoveId.UpSpecial).Landing, Me.LandingLag);

        Run(Data(MoveId.UpSpecial).Landing + 2, Idle);
        Assert.Equal((Motion.Stand, F(platform)), (Me.Motion, Me.Pos.Y));
    }

    [Fact]
    public void AnOpponentInTheWayComesBeforeThePlatform()
    {
        Place(-290, -250);
        Run(1, new InputFrame(0, 100, Buttons.Special));
        for (int i = 0; i < 60; i++)
        {
            Run(1, Idle);
            Assert.False(Combat.IsReeling(Me));
        }
        Assert.True(Other.Damage > 0);
        Assert.Equal(default, Me.Pos.Y);
    }

    [Theory, InlineData(0, 1), InlineData(-290, -1)]
    public void WithoutAPlatformAheadHeStaysWhereHeIs(int x, int facing)
    {
        Place(x, 380);
        Me.Facing = (sbyte)facing;
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(Data(MoveId.UpSpecial).Ticks + 1, Idle);
        Assert.Equal((F(x), default(Fix), true), (Me.Pos.X, Me.Pos.Y, Me.Grounded));
    }

    [Fact]
    public void AVineThatFindsNothingLeavesHimHelpless()
    {
        Place(-780, 0, -100);
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(Data(MoveId.UpSpecial).Ticks, Idle);
        Assert.Equal((Motion.Helpless, MoveId.None), (Me.Motion, Me.Move));
    }

    [Fact]
    public void AHitTearsHimOffTheVine()
    {
        Place(-650, 0, -250);
        Run(1, new InputFrame(0, 100, Buttons.Special));
        for (int i = 0; i < 30 && !Combat.IsReeling(Me); i++) Run(1, Idle);
        Assert.True(Combat.IsReeling(Me));
        Combat.Launch(ref Me, F(10), 120, 1);
        Combat.Stun(ref Me);
        Run(3, Idle);
        Assert.False(Combat.IsReeling(Me) || Movement.IsOnLedge(Me));
    }

    /// <summary>A taken ledge must not leave him hanging on the vine for ever.</summary>
    [Fact]
    public void ATakenLedgeDropsHim()
    {
        Place(-600, -420, -150);
        Other.Grounded = false;
        Other.Pos = new FixVec2(F(-420), F(-MovementRules.HangDepth));
        Movement.SetMotion(ref Other, Motion.LedgeHang);
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(60, Idle);
        Assert.False(Combat.IsReeling(Me));
        Assert.False(Movement.IsOnLedge(Me));
    }

    [Fact]
    public void TheVineYanksAnOpponentTowardsHim()
    {
        Place(0, 120);
        Other.Grounded = false;
        Other.Pos = new FixVec2(F(125), F(130));
        Movement.SetMotion(ref Other, Motion.Return); // Stays there until the vine arrives.
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(12, Idle);
        Movement.SetMotion(ref Other, Motion.Air);
        for (int i = 0; i < 10 && Other.Damage == 0; i++) Run(1, Idle);
        Assert.Equal(Data(MoveId.UpSpecial).Hits[2].Damage, Other.Damage);
        Assert.True(Other.Vel.X < default(Fix));
    }

    [Fact]
    public void ABotGetsHimBack()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.Moss]);
            ref BoxFighter moss = ref state.Fighters[0];
            moss.Pos = new FixVec2(F(-560), F(40));
            moss.Grounded = false;
            Movement.SetMotion(ref moss, Motion.Air);
            var bot = new BotInput(seed);
            for (int i = 0; i < 400 && !moss.Grounded && moss.Falls == 0; i++) Simulation.Step(state, [bot.Next(moss, state.Stage), Idle]);
            Assert.Equal(0, moss.Falls);
        }
    }

    [Theory]
    [InlineData("""{ "life": 9, "width": 9 }""", "slow is missing")]
    [InlineData("""{ "life": 9, "width": 9, "damage": 3, "hop": 3 }""", "every is missing")]
    public void APuddleHasToDoSomething(string puddle, string message)
    {
        string json = $$"""
            { "neutralSpecial": { "ticks": 9, "shot": { "at": 1, "x": 0, "y": 0, "speed": 0, "up": 0, "gravity": 1,
              "width": 1, "height": 1, "life": 1, "damage": 1, "angle": 1, "knockback": 1, "growth": 1, "puddle": {{puddle}} } } }
            """;
        Assert.Contains(message, Assert.Throws<FormatException>(() => Moves.Parse(json, "test.json", Moves.Base)).Message);
    }
}
