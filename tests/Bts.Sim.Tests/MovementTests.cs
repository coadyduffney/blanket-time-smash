namespace Bts.Sim.Tests;

public class MovementTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Left = new(-100, 0, Buttons.None);
    private static readonly InputFrame Up = new(0, 100, Buttons.None);
    private static readonly InputFrame Down = new(0, -100, Buttons.None);
    private static readonly InputFrame Jump = new(0, 0, Buttons.Jump);
    private static readonly InputFrame Shield = new(0, 0, Buttons.Shield);

    private readonly MatchState _state = MatchState.Create(1, 1);

    private ref BoxFighter Fighter => ref _state.Fighters[0];

    private void Run(int ticks, InputFrame input)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [input]);
    }

    private void RunUntil(Func<BoxFighter, bool> isDone, InputFrame input)
    {
        for (int i = 0; i < 200; i++)
        {
            if (isDone(Fighter)) return;
            Run(1, input);
        }
        Assert.Fail($"still {Fighter.Motion} at {Fighter.Pos}");
    }

    private static Fix F(int value) => Fix.FromInt(value);

    private void PutInAir(int x, int y)
    {
        Fighter.Pos = new FixVec2(F(x), F(y));
        Fighter.Vel = default;
        Fighter.Grounded = false;
        Fighter.Motion = Motion.Air;
        Fighter.MotionTicks = 0;
    }

    private void Hang()
    {
        PutInAir(425, -20);
        RunUntil(f => f.Motion == Motion.LedgeHang, Idle);
        Run(MovementRules.HangMinTicks, Idle);
    }

    [Fact]
    public void AFlickDashesAndHoldingOnRuns()
    {
        Run(1, Right);
        Assert.Equal(Motion.Dash, Fighter.Motion);
        Assert.Equal(F(MovementRules.DashSpeed), Fighter.Pos.X);
        Run(MovementRules.DashTicks, Right);
        Assert.Equal(Motion.Run, Fighter.Motion);
        Assert.Equal(F(MovementRules.RunSpeed), Fighter.Vel.X);
    }

    [Fact]
    public void AGentleTiltWalks()
    {
        Run(30, new InputFrame(50, 0, Buttons.None));
        Assert.Equal(Motion.Walk, Fighter.Motion);
        Assert.True(Fighter.Vel.X > F(1) && Fighter.Vel.X < F(3));
    }

    [Fact]
    public void ADashCanTurnAroundAtOnce()
    {
        Run(3, Right);
        Run(1, Left);
        Assert.Equal(Motion.Dash, Fighter.Motion);
        Assert.Equal(F(-MovementRules.DashSpeed), Fighter.Vel.X);
    }

    [Fact]
    public void ATappedDashIsShortAndComesToAStop()
    {
        Run(1, Right);
        Run(30, Idle);
        Assert.Equal(Motion.Stand, Fighter.Motion);
        Assert.Equal(F(0), Fighter.Vel.X);
        Assert.True(Fighter.Pos.X < F(90));
    }

    [Fact]
    public void TurningWhileRunningSkidsFirst()
    {
        Run(20, Right);
        Run(1, Left);
        Assert.Equal(Motion.Skid, Fighter.Motion);
        Run(MovementRules.SkidTicks + 1, Left);
        Assert.Equal(Motion.Run, Fighter.Motion);
        Assert.Equal(-1, Fighter.Facing);
    }

    [Fact]
    public void RunningOffTheEdgeFallsButStoppingDoesNot()
    {
        Fighter.Pos = new FixVec2(F(390), default);
        Run(3, Right);
        Assert.False(Fighter.Grounded);

        _state.CopyFrom(MatchState.Create(1, 1));
        Fighter.Pos = new FixVec2(F(395), default);
        Fighter.Vel = new FixVec2(F(6), default);
        Run(10, Idle);
        Assert.True(Fighter.Grounded);
        Assert.Equal(F(400), Fighter.Pos.X);
    }

    [Fact]
    public void CrouchingLetsHighAttacksPassAndStandsUpAgain()
    {
        Run(1, Down);
        Assert.Equal(Motion.Crouch, Fighter.Motion);
        Assert.Equal(BoxRules.CrouchHeight, Movement.HeightOf(Fighter));
        Run(1, Idle);
        Assert.Equal(Motion.Stand, Fighter.Motion);
    }

    private int HopHeight(int heldTicks)
    {
        _state.CopyFrom(MatchState.Create(1, 1));
        Run(heldTicks, Jump);
        Fix top = default;
        for (int i = 0; i < 60; i++)
        {
            Run(1, Idle);
            top = Fix.Max(top, Fighter.Pos.Y);
        }
        Assert.True(Fighter.Grounded);
        return top.ToIntFloor();
    }

    [Fact]
    public void LettingGoOfJumpEarlyGivesAShortHop()
    {
        Assert.InRange(HopHeight(heldTicks: 2), 40, 60);
        Assert.InRange(HopHeight(heldTicks: 10), 110, 140);
    }

    [Fact]
    public void AHeldJumpButtonJumpsOnce()
    {
        Run(120, Jump);
        Assert.True(Fighter.Grounded);
        Assert.Equal(MovementRules.JumpSquatTicks, Fighter.JumpTick);
        Assert.Equal(BoxRules.Never, Fighter.AirJumpTick);
    }

    [Fact]
    public void ThereIsOneJumpInTheAirAndLandingGivesItBack()
    {
        Run(10, Jump);
        Run(5, Idle);
        Run(1, Jump);
        Assert.Equal(_state.Tick - 1, Fighter.AirJumpTick);
        Assert.True(Fighter.Vel.Y > F(10));
        Run(5, Idle);
        int first = Fighter.AirJumpTick;
        Run(1, Jump);
        Assert.Equal(first, Fighter.AirJumpTick);
        RunUntil(f => f.Grounded, Idle);
        Assert.Equal(0, Fighter.AirJumpsUsed);
    }

    [Fact]
    public void AJumpPressedJustBeforeLandingStillHappens()
    {
        PutInAir(0, 30);
        Fighter.AirJumpsUsed = MovementRules.AirJumps;
        Fighter.Vel = new FixVec2(default, F(-10));
        Run(1, Jump);
        Assert.False(Fighter.Grounded);
        Run(12, Jump);
        Assert.False(Fighter.Grounded);
        Assert.NotEqual(BoxRules.Never, Fighter.JumpTick);
    }

    [Fact]
    public void AJumpTappedDuringAFreezeHappensAfterIt()
    {
        Fighter.FreezeTicks = 10;
        Run(2, Jump);
        Run(8, Idle);
        Assert.True(Fighter.Grounded);
        Run(1, Idle);
        Assert.Equal(Motion.JumpSquat, Fighter.Motion);
    }

    [Fact]
    public void TheAirHasMomentum()
    {
        PutInAir(0, 300);
        Run(5, Right);
        Fix speed = Fighter.Vel.X;
        Assert.InRange(speed.Raw, F(2).Raw, F(3).Raw);
        Run(5, Idle);
        Assert.True(Fighter.Vel.X > F(1));
        Run(10, Left);
        Assert.True(Fighter.Vel.X < F(0));
    }

    [Fact]
    public void FlickingDownFallsFastButOnlyOnTheWayDown()
    {
        PutInAir(0, 300);
        Fighter.Vel = new FixVec2(default, F(10));
        Run(1, Down);
        Assert.False(Fighter.FastFalling);
        Run(20, Idle);
        Run(1, Down);
        Assert.Equal(F(-MovementRules.FastFallSpeed), Fighter.Vel.Y);
    }

    [Fact]
    public void PlatformsAreOpenFromBelowAndHoldFromAbove()
    {
        Fighter.Pos = new FixVec2(F(220), default);
        Run(5, Jump);
        RunUntil(f => f.Grounded, Jump);
        Assert.Equal(F(100), Fighter.Pos.Y);
    }

    [Fact]
    public void FlickingDownDropsThroughAPlatformWithoutFallingFast()
    {
        Fighter.Pos = new FixVec2(F(220), F(100));
        Run(3, Down);
        Assert.False(Fighter.Grounded);
        Assert.False(Fighter.FastFalling);
        RunUntil(f => f.Grounded, Idle);
        Assert.Equal(F(0), Fighter.Pos.Y);
    }

    [Theory, InlineData(100, 0), InlineData(100, 100), InlineData(0, 100), InlineData(-60, 80)]
    public void AirDodgesGoEveryWayAtTheSameSpeed(int x, int y)
    {
        PutInAir(0, 400);
        Run(1, new InputFrame((sbyte)x, (sbyte)y, Buttons.Shield));
        Assert.Equal(Motion.AirDodge, Fighter.Motion);
        long vx = Fighter.Vel.X.Raw / 256, vy = Fighter.Vel.Y.Raw / 256;
        long wanted = (long)MovementRules.AirDodgeSpeed * 256;
        Assert.InRange(vx * vx + vy * vy, wanted * wanted * 99 / 100, wanted * wanted * 101 / 100);
    }

    [Fact]
    public void AnAirDodgeIsSafeAtFirstAndEndsHelpless()
    {
        PutInAir(0, 400);
        Run(5, Shield);
        Assert.True(Movement.IsInvulnerable(Fighter));
        Run(MovementRules.AirDodgeTicks, Idle);
        Assert.Equal(Motion.Helpless, Fighter.Motion);
        Assert.False(Movement.IsInvulnerable(Fighter));
        Run(1, Jump);
        Assert.Equal(BoxRules.Never, Fighter.AirJumpTick);
    }

    [Fact]
    public void AnAirDodgeIntoTheGroundSlides()
    {
        Run(3, Jump);
        Run(1, new InputFrame(100, -100, Buttons.Jump | Buttons.Shield));
        Assert.Equal(Motion.HeavyLanding, Fighter.Motion);
        Run(MovementRules.HeavyLandingTicks, Idle);
        Assert.InRange(Fighter.Pos.X.ToIntFloor(), 55, 110);
        Assert.Equal(Motion.Stand, Fighter.Motion);
    }

    [Fact]
    public void AFallingFighterGrabsTheLedge()
    {
        Hang();
        Assert.Equal(new FixVec2(F(420), F(-MovementRules.HangDepth)), Fighter.Pos);
        Assert.Equal(-1, Fighter.Facing);
        Assert.True(Movement.IsInvulnerable(Fighter));
    }

    [Fact]
    public void WalkingOffWithTheStickHeldDoesNotGrab()
    {
        Fighter.Pos = new FixVec2(F(390), default);
        RunUntil(f => f.Pos.Y < F(-150), Right);
        Assert.Equal(Motion.Air, Fighter.Motion);
    }

    [Fact]
    public void OnlyOneFighterHoldsALedge()
    {
        var two = MatchState.Create(2, 1);
        for (int i = 0; i < 2; i++)
        {
            two.Fighters[i].Pos = new FixVec2(F(425), F(-20 - i));
            two.Fighters[i].Grounded = false;
            two.Fighters[i].Motion = Motion.Air;
        }
        Simulation.Step(two, [Idle, Idle]);
        Assert.Equal(Motion.LedgeHang, two.Fighters[0].Motion);
        Assert.Equal(Motion.Air, two.Fighters[1].Motion);
    }

    [Fact]
    public void TheStickThatLedToTheLedgeDoesNotClimb()
    {
        PutInAir(425, 0);
        RunUntil(f => f.Motion == Motion.LedgeHang, Left);
        Run(60, Left);
        Assert.Equal(Motion.LedgeHang, Fighter.Motion);
        Run(1, Idle);
        Run(1, Left);
        Assert.Equal(Motion.LedgeClimb, Fighter.Motion);
    }

    [Fact]
    public void ClimbAndRollEndOnTheFloor()
    {
        Hang();
        Run(MovementRules.ClimbTicks + 1, Up);
        Assert.True(Fighter.Grounded);
        Assert.Equal(new FixVec2(F(400 - MovementRules.ClimbDistance), default), Fighter.Pos);

        Hang();
        Run(MovementRules.LedgeRollTicks + 1, Shield);
        Assert.True(Fighter.Grounded);
        Assert.Equal(new FixVec2(F(400 - MovementRules.LedgeRollDistance), default), Fighter.Pos);
    }

    [Fact]
    public void JumpingFromTheLedgeKeepsTheAirJump()
    {
        Hang();
        Run(1, Jump);
        Assert.True(Fighter.Vel.Y > F(10));
        Assert.Equal(0, Fighter.AirJumpsUsed);
    }

    [Fact]
    public void LettingGoFallsPastTheLedge()
    {
        Hang();
        Run(1, Down);
        Assert.Equal(Motion.Air, Fighter.Motion);
        RunUntil(f => f.Pos.Y < F(-150), Idle);
    }

    [Fact]
    public void GrabbingAgainWithoutLandingIsNotSafe()
    {
        Hang();
        Run(1, Down);
        Fighter.LedgeCooldown = 0;
        Fighter.Pos = new FixVec2(F(425), F(-20));
        RunUntil(f => f.Motion == Motion.LedgeHang, Idle);
        Assert.False(Movement.IsInvulnerable(Fighter));
    }

    [Theory, InlineData(380, 1), InlineData(-380, -1), InlineData(0, 1)]
    public void TheFloorIsSolidFromBelow(int x, int side)
    {
        PutInAir(x, -300);
        Fighter.Vel = new FixVec2(F(side), F(20));
        for (int i = 0; i < 30; i++)
        {
            Run(1, Idle);
            Assert.True(Fighter.Pos.Y + F(BoxRules.BoxHeight) <= F(-Stage.FloorDepth) || Fix.Abs(Fighter.Pos.X) >= F(400));
        }
    }

    [Fact]
    public void TheSideOfTheFloorStopsAFighterComingIn()
    {
        PutInAir(440, -70);
        Fighter.LedgeCooldown = 100;
        Fighter.Vel = new FixVec2(F(-30), F(5));
        Run(3, Left);
        Assert.Equal(F(420), Fighter.Pos.X);
    }

    /// <summary>Nobody may end up inside the floor or stuck, whatever they press.</summary>
    [Fact]
    public void RandomPlayNeverGetsInsideTheFloor()
    {
        var random = new Random(99);
        var state = MatchState.Create(8, 1, default, [FighterKind.John, FighterKind.Meatball, FighterKind.Anne, FighterKind.Moss, FighterKind.Drill]);
        var seen = new HashSet<Motion>();
        var inputs = new InputFrame[8];
        for (int tick = 0; tick < 36_000; tick++)
        {
            for (int i = 0; i < 8; i++)
            {
                if (random.Next(8) == 0)
                    inputs[i] = new InputFrame(
                        (sbyte)(random.Next(-2, 3) * 50), (sbyte)(random.Next(-2, 3) * 50), (Buttons)random.Next(64));
            }
            if (tick < 400) inputs[7] = Shield; // Random play never holds a shield for long enough to break it.
            Simulation.Step(state, inputs);
            foreach (var fighter in state.Fighters)
            {
                seen.Add(fighter.Motion);
                bool isInside = fighter.Pos.Y < F(0) && fighter.Pos.Y > F(-Stage.FloorDepth - Bodies.Get(fighter.Kind).Height)
                    && Fix.Abs(fighter.Pos.X) < F(400);
                Assert.False(isInside, $"{fighter.Motion} at {fighter.Pos}");
                Assert.True(!fighter.Grounded || Stage.Surfaces.Any(s => F(s.Y) == fighter.Pos.Y && s.IsUnder(fighter.Pos.X)));
            }
        }
        Assert.Equal(Enum.GetValues<Motion>().Order(), seen.Order());
    }
}
