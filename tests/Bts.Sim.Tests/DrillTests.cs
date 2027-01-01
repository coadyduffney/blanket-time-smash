using Bts.Game;

namespace Bts.Sim.Tests;

/// <summary>What sets Drill Bit apart: a prepared smash, a drill that hits again and again, a nail and a long grab.</summary>
public class DrillTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame MeasureTwice = new(0, -100, Buttons.Special);
    private static readonly InputFrame Smash = new(0, 0, Buttons.Smash);

    private readonly MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Drill]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Drill);

    private static Measure Measure => Data(MoveId.DownSpecial).Measure!;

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

    /// <summary>A forward smash without charging, until well after it hits. Says how fast it launched.</summary>
    private int Swing()
    {
        Place(0, 60);
        Other.Vel = default;
        Other.HitstunTicks = Other.SafeTicks = 0;
        Other.Grounded = true;
        Movement.SetMotion(ref Other, Motion.Stand);
        Other.Damage = 0;
        Run(1, Smash);
        for (int i = 0; i < 40 && Other.Damage == 0; i++) Run(1, Idle);
        int power = Other.HitPower;
        Run(80, Idle);
        return power;
    }

    [Fact]
    public void MeasuringMakesOnlyTheNextSmashStronger()
    {
        int usual = Swing();
        Assert.Equal(Data(MoveId.ForwardSmash).Hits[0].Damage, Other.Damage);

        Place(0, 380);
        Run(1, MeasureTwice);
        Run(Measure.At - 2, Idle);
        Assert.Equal(0, Me.Bonus);
        Run(20, Idle);
        Assert.Equal((Measure.Bonus, 0), (Me.Bonus, Me.AttackTicks));

        int cut = Swing();
        Assert.Equal(Data(MoveId.ForwardSmash).Hits[0].Damage * (100 + Measure.Bonus) / 100, Other.Damage);
        Assert.True(cut >= usual + 4, $"{cut} against {usual}");
        Assert.Equal(0, Me.Bonus);

        Assert.Equal(usual, Swing());
    }

    [Fact]
    public void AMissUsesItUpButOtherAttacksDoNot()
    {
        Place(0, 380);
        Me.Bonus = 40;
        Run(1, new InputFrame(0, 0, Buttons.Attack));
        Run(30, Idle);
        Assert.Equal((40, 0), (Me.Bonus, Me.AttackTicks));
        Run(1, Smash);
        Run(Data(MoveId.ForwardSmash).Ticks + 1, Idle);
        Assert.Equal((0, 0), (Me.Bonus, Me.AttackTicks));
    }

    [Fact]
    public void OtherAttacksAreAsStrongAsEver()
    {
        Place(0, 40);
        Me.Bonus = 40;
        Run(1, new InputFrame(0, 0, Buttons.Attack));
        Run(25, Idle);
        Assert.Equal(Data(MoveId.Jab).Hits.Sum(hit => hit.Damage), Other.Damage);
    }

    [Fact]
    public void BeingLaunchedLosesIt()
    {
        Place(0, 40);
        Other.Facing = -1;
        Me.Bonus = 40;
        Run(1, Idle, new InputFrame(0, 0, Buttons.Attack));
        Run(8, Idle);
        Assert.True(Me.Damage > 0);
        Assert.Equal(0, Me.Bonus);
    }

    [Fact]
    public void FallingLosesIt()
    {
        Place(0, 200);
        Me.Bonus = 40;
        Me.Pos = new FixVec2(default, F(BoxRules.BoundaryBottom - 50));
        Me.Grounded = false;
        Movement.SetMotion(ref Me, Motion.Air);
        Run(1, Idle);
        Assert.Equal((1, 0), (Me.Falls, Me.Bonus));
    }

    [Fact]
    public void AHitBeforeTheEndOfMeasuringStopsIt()
    {
        Place(0, 40);
        Other.Facing = -1;
        Run(1, MeasureTwice);
        Run(20, Idle);
        Run(1, Idle, new InputFrame(0, 0, Buttons.Attack));
        Run(60, Idle);
        Assert.True(Me.Damage > 0);
        Assert.Equal(0, Me.Bonus);
    }

    /// <summary>Whoever they are and wherever they first touch it, the drill keeps hold of them until it launches them.</summary>
    [Theory]
    [InlineData(FighterKind.John), InlineData(FighterKind.Meatball), InlineData(FighterKind.Anne)]
    [InlineData(FighterKind.Moss), InlineData(FighterKind.Drill)]
    public void TheDrillHitsAgainAndAgainAndThenLaunches(FighterKind kind)
    {
        foreach (int distance in new[] { 45, 65, 90 })
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.Drill, kind]);
            ref BoxFighter target = ref state.Fighters[1];
            state.Fighters[0].Pos = new FixVec2(F(-200), default);
            target.Pos = new FixVec2(F(-200 + distance), default);
            int hits = 0;
            for (int i = 0; i < 110; i++)
            {
                Simulation.Step(state, [i == 0 ? new InputFrame(100, 0, Buttons.Special) : Idle, Idle]);
                if (target.HitTick == state.Tick - 1) hits++;
            }

            HitArea[] areas = Data(MoveId.SideSpecial).Hits;
            Assert.Equal(5, hits);
            Assert.Equal(4 * areas[0].Damage + areas[1].Damage, target.Damage);
        }
    }

    [Theory]
    [InlineData(FighterKind.John), InlineData(FighterKind.Meatball), InlineData(FighterKind.Anne)]
    public void TheSawKeepsHoldOfWhoeverIsAbove(FighterKind kind)
    {
        var state = MatchState.Create(2, 1, default, [FighterKind.Drill, kind]);
        ref BoxFighter target = ref state.Fighters[1];
        state.Fighters[0].Pos = default;
        target.Pos = new FixVec2(F(10), F(75));
        target.Grounded = false;
        Movement.SetMotion(ref target, Motion.Return);
        Simulation.Step(state, [new InputFrame(0, 100, Buttons.Smash), Idle]);
        for (int i = 0; i < 12; i++) Simulation.Step(state, [Idle, Idle]);
        Movement.SetMotion(ref target, Motion.Air);
        target.SafeTicks = 0;
        for (int i = 0; i < 40; i++) Simulation.Step(state, [Idle, Idle]);
        HitArea[] areas = Data(MoveId.UpSmash).Hits;
        Assert.Equal(3 * areas[0].Damage + areas[1].Damage, target.Damage);
    }

    [Fact]
    public void ANailFliesFastAndStraight()
    {
        Place(-200, 100);
        Run(1, new InputFrame(0, 0, Buttons.Special));
        for (int i = 0; i < 20 && _state.Shots.All(shot => shot.Move == MoveId.None); i++) Run(1, Idle);
        FixVec2 start = Nail().Pos;
        Run(5, Idle);
        Assert.Equal(start + new FixVec2(F(5 * Data(MoveId.NeutralSpecial).Shot!.Speed), default), Nail().Pos);
        Run(20, Idle);
        Assert.Equal(Data(MoveId.NeutralSpecial).Shot!.Damage, Other.Damage);
        Assert.All(_state.Shots, shot => Assert.Equal(MoveId.None, shot.Move));

        Shot Nail() => _state.Shots.Single(shot => shot.Move != MoveId.None);
    }

    [Fact]
    public void TheTapeCatchesFromFurtherAwayThanAnyoneAndReelsIn()
    {
        int reach = ReachOf(FighterKind.Drill);
        foreach (FighterKind kind in Enum.GetValues<FighterKind>())
            Assert.True(kind == FighterKind.Drill || ReachOf(kind) <= reach - 20);

        Place(0, 100);
        Run(1, new InputFrame(0, 0, Buttons.Grab));
        for (int i = 0; i < 20 && Me.Motion != Motion.Hold; i++) Run(1, Idle);
        Assert.Equal(Motion.Held, Other.Motion);
        Fix before = Other.Pos.X;
        Run(1, Idle);
        Assert.True(Other.Pos.X < before && Other.Pos.X > F(45), $"{before} to {Other.Pos.X}");
        Run(5, Idle);
        Assert.Equal(Me.Pos.X + F(Bodies.Get(FighterKind.Drill).HoldDistance), Other.Pos.X);

        static int ReachOf(FighterKind kind)
        {
            GrabArea grab = Moves.Get(MoveId.Grab, kind).Grab!;
            return grab.X + grab.Width;
        }
    }

    [Fact]
    public void TheLadderLiftsThemAndThenLeavesThemHelpless()
    {
        Place(385, -300); // It carries them past the edge, so that they do not land on a platform.
        Run(1, new InputFrame(0, 100, Buttons.Special));
        Run(25, Idle);
        Assert.True(Me.Pos.Y > F(150), $"{Me.Pos.Y}");
        Run(16, Idle);
        Assert.Equal(Motion.Helpless, Me.Motion);
    }

    [Fact]
    public void ABotGetsThemBack()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.Drill]);
            ref BoxFighter drill = ref state.Fighters[0];
            drill.Pos = new FixVec2(F(-560), F(40));
            drill.Grounded = false;
            Movement.SetMotion(ref drill, Motion.Air);
            var bot = new BotInput(seed);
            for (int i = 0; i < 400 && !drill.Grounded && drill.Falls == 0; i++) Simulation.Step(state, [bot.Next(drill, state.Stage), Idle]);
            Assert.Equal(0, drill.Falls);
        }
    }

    [Theory]
    [InlineData("""{ "ticks": 9 }""", "it needs")]
    [InlineData("""{ "ticks": 9, "measure": { "at": 10, "bonus": 5 } }""", "at has to be")]
    [InlineData("""{ "ticks": 9, "measure": { "at": 3, "bonus": 5 }, "again": [12] }""", "again[0]")]
    public void MistakesInTheDataAreFound(string move, string message)
    {
        string json = $$"""{ "downSpecial": {{move}} }""";
        Assert.Contains(message, Assert.Throws<FormatException>(() => Moves.Parse(json, "test.json", Moves.Base)).Message);
    }
}
