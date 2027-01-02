namespace Bts.Sim.Tests;

public class SpecialTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Shield = new(0, 0, Buttons.Shield);

    private readonly MatchState _state = MatchState.Create(2, 1);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static InputFrame Special(int x = 0, int y = 0) => new((sbyte)x, (sbyte)y, Buttons.Special);

    private static Fix F(int value) => Fix.FromInt(value);

    private void Place(int mine, int others, int facing = 1, int height = 0)
    {
        Me.Pos = new FixVec2(F(mine), F(height));
        Me.Facing = (sbyte)facing;
        Me.Grounded = height == 0;
        Movement.SetMotion(ref Me, height == 0 ? Motion.Stand : Motion.Air);
        Other.Pos = new FixVec2(F(others), default);
    }

    private void Run(int ticks, InputFrame mine, InputFrame others = default)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [mine, others]);
    }

    private int ShotCount => _state.Shots.Count(shot => shot.Move != MoveId.None);

    [Theory]
    [InlineData(0, 0, MoveId.NeutralSpecial), InlineData(100, 0, MoveId.SideSpecial), InlineData(-100, 0, MoveId.SideSpecial)]
    [InlineData(0, 100, MoveId.UpSpecial), InlineData(60, 100, MoveId.UpSpecial), InlineData(0, -100, MoveId.DownSpecial)]
    public void TheStickChoosesTheSpecial(int x, int y, MoveId expected)
    {
        foreach (int height in new[] { 0, 300 })
        {
            Place(-100, 300, height: height);
            Combat.Stop(ref Me);
            Me.AirSpecials = 0;
            Me.TiltY = 0;
            Run(1, Idle);
            Run(1, Special(x, y));
            Assert.Equal(expected, Me.Move);
            if (x != 0) Assert.Equal(Math.Sign(x), Me.Facing);
        }
    }

    [Theory]
    [InlineData(1, 0), InlineData(-1, 0), InlineData(1, 100), InlineData(-1, 100), InlineData(1, -100), InlineData(-1, -100)]
    public void ASpecialInTheAirGoesTheWayTheStickWasLastPushed(int facing, int y)
    {
        Place(0, 380, facing, height: 300);
        Run(3, new InputFrame((sbyte)(-100 * facing), 0, Buttons.None));
        Assert.Equal(facing, Me.Facing); // Only the special turns, so that back airs still work.
        Run(2, Idle);
        Run(1, Special(0, y));
        Assert.NotEqual(MoveId.None, Me.Move);
        Assert.Equal(-facing, Me.Facing);
    }

    [Fact]
    public void TurningTheStickDuringAJumpTurnsTheUpSpecial()
    {
        Place(0, 380, -1);
        Run(MovementRules.JumpSquatTicks + 3, new InputFrame(0, 0, Buttons.Jump));
        Assert.False(Me.Grounded);
        Run(4, new InputFrame(100, 0, Buttons.Jump));
        Fix start = Me.Pos.X;
        Run(20, Special(0, 100));
        Assert.Equal((MoveId.UpSpecial, 1), (Me.Move, (int)Me.Facing));
        Assert.True(Me.Pos.X > start);
    }

    [Fact]
    public void APushFromBeforeLandingOrWhileStunnedDoesNotTurnASpecial()
    {
        Place(0, 380, height: 300);
        Run(3, new InputFrame(-100, 0, Buttons.None));
        Me.HitstunTicks = 3;
        Run(3, new InputFrame(-100, 0, Buttons.None));
        Run(1, Idle);
        Run(1, Special());
        Assert.Equal(1, Me.Facing);

        Combat.Stop(ref Me);
        Place(0, 380, height: 2);
        Run(1, new InputFrame(-100, 0, Buttons.None));
        Run(30, Idle);
        Assert.True(Me.Grounded);
        Run(1, Special());
        Assert.Equal((MoveId.NeutralSpecial, 1), (Me.Move, (int)Me.Facing));
    }

    [Fact]
    public void LettingGoOfTheLedgeDoesNotTurnAwayFromTheStage()
    {
        Place(425, -300, -1, height: -20);
        for (int i = 0; i < 60 && Me.Motion != Motion.LedgeHang; i++) Run(1, Idle);
        Run(MovementRules.HangMinTicks, Idle);
        Run(2, new InputFrame(100, 0, Buttons.None));
        Assert.Equal(Motion.Air, Me.Motion);
        Run(1, Idle);
        Run(1, Special(0, 100));
        Assert.Equal((MoveId.UpSpecial, -1), (Me.Move, (int)Me.Facing));
    }

    [Theory, InlineData(1), InlineData(-1)]
    public void ThePillowHitsOnceFromAfarAndVanishes(int facing)
    {
        Place(-120 * facing, 60 * facing, facing);
        Run(1, Special());
        ShotData shot = Moves.Get(MoveId.NeutralSpecial).Shot!;
        Run(shot.At - 2, Idle);
        Assert.Equal(0, ShotCount);
        Run(1, Idle);
        Assert.Equal(1, ShotCount);
        for (int i = 0; i < 40 && Other.Damage == 0; i++) Run(1, Idle);
        Assert.Equal((shot.Damage, 0, 0), (Other.Damage, Other.HitBy, ShotCount));
        Assert.Equal(facing, Other.Vel.X > default(Fix) ? 1 : -1);
        Assert.Equal(0, Me.FreezeTicks);
        Assert.True(Other.FreezeTicks > 0);
    }

    [Fact]
    public void AShieldStopsThePillowAndADodgeLetsItPass()
    {
        Place(-120, 30);
        Run(1, Special(), Shield);
        for (int i = 0; i < 40 && Other.BlockTick == BoxRules.Never; i++) Run(1, Idle, Shield);
        Assert.NotEqual(BoxRules.Never, Other.BlockTick);
        Assert.Equal((0, 0), (Other.Damage, ShotCount));
        Assert.True(Other.Vel.X > default(Fix));

        Run(60, Idle);
        Place(-120, 30);
        Other.SafeTicks = 100;
        Run(1, Special());
        Run(30, Idle);
        Assert.Equal(1, ShotCount);
        Assert.True(_state.Shots.Max(shot => shot.Pos.X.ToIntFloor()) > 50);
        Assert.Equal(0, Other.Damage);
    }

    [Fact]
    public void OnlyOneOfAKindExistsAtATime()
    {
        Place(-100, 380);
        for (int i = 0; i < 3; i++)
        {
            Run(1, Special(0, -100));
            Run(35, Idle);
            Assert.Equal(1, ShotCount);
        }
        Run(1, Special());
        Run(15, Idle);
        Assert.Equal(2, ShotCount);
    }

    [Theory, InlineData(0), InlineData(200)]
    public void TheClockLiesOnASurfaceAndGoesOffByItself(int height)
    {
        Place(0, 380, height: height);
        Me.Grounded = true;
        Movement.SetMotion(ref Me, Motion.Stand);
        Run(1, Special(0, -100));
        Run(60, Idle);
        Assert.Equal(F(height), _state.Shots.Single(shot => shot.Move != MoveId.None).Pos.Y);
        Me.Pos = new FixVec2(F(-300), default);
        Assert.Equal(BoxRules.Never, Me.BurstTick);
        Run(120, Idle);
        Assert.NotEqual(BoxRules.Never, Me.BurstTick);
        Assert.Equal((0, 0), (ShotCount, Other.Damage));
    }

    [Theory, InlineData(-20, -1), InlineData(20, 1)]
    public void TouchingTheClockSetsItOffAndThrowsAway(int offset, int side)
    {
        Place(0, 380);
        Run(1, Special(0, -100));
        Run(50, Idle);
        Fix clock = _state.Shots.Single(shot => shot.Move != MoveId.None).Pos.X;
        Other.Pos = new FixVec2(clock + F(offset), default);
        Run(3, Idle);
        Assert.Equal(Moves.Get(MoveId.DownSpecial).Shot!.Damage, Other.Damage);
        Assert.Equal(side, Other.Vel.X > default(Fix) ? 1 : -1);
        Assert.Equal(0, Me.Damage); // Its owner stood right beside it.
        Run(20, Idle);
        Assert.Equal(0, ShotCount);
        Assert.Equal(Moves.Get(MoveId.DownSpecial).Shot!.Damage, Other.Damage);
    }

    [Theory, InlineData(0), InlineData(250)]
    public void TheTackleCarriesForwardAndHits(int height)
    {
        Place(-100, 50, height: height);
        if (height > 0) Other.Pos = new FixVec2(F(50), F(height));
        Run(1, Special(100));
        for (int i = 0; i < 24 && Other.Damage == 0; i++)
        {
            if (height > 0) Other.Pos = new FixVec2(F(50), F(height));
            Run(1, Idle);
        }
        Assert.Equal(Moves.Get(MoveId.SideSpecial).Hits[0].Damage, Other.Damage);
        Assert.True(Me.Pos.X > F(-60));
    }

    [Fact]
    public void TheTackleWorksOncePerJumpButAHitGivesItBack()
    {
        Place(-300, 380, height: 700);
        Run(1, Special(100));
        Run(57, Idle);
        Assert.Equal(0, Me.AttackTicks);
        Run(1, Special(100));
        Assert.Equal(0, Me.AttackTicks);
        Combat.Launch(ref Me, F(5), 90, 1);
        Combat.Stun(ref Me);
        Me.HitstunTicks = 0;
        Run(1, Idle);
        Run(1, Special(100));
        Assert.Equal(MoveId.SideSpecial, Me.Move);
    }

    [Fact]
    public void TheLeapRisesHigherThanAJumpAndEndsHelpless()
    {
        Place(310, 0);
        Run(1, Special(0, 100));
        Fix highest = default;
        for (int i = 0; i < 45 && Me.Motion != Motion.Helpless; i++)
        {
            Run(1, Idle);
            highest = Fix.Max(highest, Me.Pos.Y);
        }
        Assert.InRange(highest.ToIntFloor(), 180, 240);
        Assert.Equal(Motion.Helpless, Me.Motion);
        Run(60, Special(0, 100));
        Assert.True(Me.Grounded);
    }

    [Fact]
    public void TheLeapReachesTheLedgeFromFarBelow()
    {
        Place(-470, 380, height: -230);
        Me.AirJumpsUsed = 1;
        Run(1, Special(60, 100));
        for (int i = 0; i < 90 && !Movement.IsOnLedge(Me) && !Me.Grounded; i++) Run(1, new InputFrame(100, 0, Buttons.None));
        Assert.True(Movement.IsOnLedge(Me) || Me.Grounded);
        Assert.Equal(0, Me.AirSpecials);
    }

    [Fact]
    public void AHitStopsALeap()
    {
        Place(0, 380);
        Run(1, Special(0, 100));
        Run(8, Idle);
        Combat.Launch(ref Me, F(10), 0, 1);
        Combat.Stun(ref Me);
        Run(3, Idle);
        Assert.Equal(MoveId.None, Me.Move);
        Assert.True(Me.Vel.Y < default(Fix) && Me.Vel.X == F(10));
    }
}
