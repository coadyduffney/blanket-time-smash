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

    [Theory]
    [InlineData(Buttons.Attack)]
    [InlineData(Buttons.Smash)]
    [InlineData(Buttons.Special)]
    public void LedgeAttackTriggersFromHangAndEndsOnTheFloor(Buttons button)
    {
        Hang();
        Run(1, new InputFrame(0, 0, button));
        Assert.Equal(Motion.LedgeAttack, Fighter.Motion);
        Assert.Equal(MoveId.LedgeAttack, Fighter.Move);
        Assert.True(Movement.IsInvulnerable(Fighter));

        // Still climbing and invulnerable before the climb finishes.
        Run(MovementRules.LedgeAttackClimbTicks - 1, Idle);
        Assert.Equal(Motion.LedgeAttack, Fighter.Motion);
        Assert.True(Movement.IsInvulnerable(Fighter));

        // Lands on the floor when the climb finishes, and becomes vulnerable while the attack plays out.
        Run(1, Idle);
        Assert.True(Fighter.Grounded);
        Assert.Equal(Motion.Stand, Fighter.Motion);
        Assert.Equal(MoveId.LedgeAttack, Fighter.Move);
        Assert.False(Movement.IsInvulnerable(Fighter));
        Assert.Equal(new FixVec2(F(400 - MovementRules.LedgeAttackDistance), default), Fighter.Pos);

        // Cannot move during recovery, then finishes cleanly.
        Run(Moves.Get(MoveId.LedgeAttack).Ticks - MovementRules.LedgeAttackClimbTicks - 1, Left);
        Assert.Equal(MoveId.LedgeAttack, Fighter.Move);
        Assert.Equal(new FixVec2(F(400 - MovementRules.LedgeAttackDistance), default), Fighter.Pos);

        Run(1, Idle);
        Assert.Equal(MoveId.None, Fighter.Move);
        Assert.Equal(0, Fighter.AirJumpsUsed);
    }

    [Fact]
    public void LedgeAttackDoesNotTriggerBeforeHangMinTicks()
    {
        PutInAir(425, -20);
        RunUntil(f => f.Motion == Motion.LedgeHang, Idle);
        Run(1, new InputFrame(0, 0, Buttons.Attack));
        Assert.Equal(Motion.LedgeHang, Fighter.Motion);
        Assert.Equal(MoveId.None, Fighter.Move);
    }

    [Fact]
    public void LedgeAttackHitsAnOpponentNearTheEdge()
    {
        var two = MatchState.Create(2, 1);
        two.Fighters[0].Pos = new FixVec2(F(425), F(-20));
        two.Fighters[0].Grounded = false;
        two.Fighters[0].Motion = Motion.Air;
        two.Fighters[1].Pos = new FixVec2(F(320), default);
        two.Fighters[1].Facing = 1;

        for (int i = 0; i < 40 && two.Fighters[0].Motion != Motion.LedgeHang; i++)
            Simulation.Step(two, [Idle, Idle]);
        for (int i = 0; i < MovementRules.HangMinTicks; i++)
            Simulation.Step(two, [Idle, Idle]);

        Simulation.Step(two, [new InputFrame(0, 0, Buttons.Attack), Idle]);
        for (int i = 0; i < Moves.Get(MoveId.LedgeAttack).Ticks; i++)
            Simulation.Step(two, [Idle, Idle]);

        HitArea hit = Moves.Get(MoveId.LedgeAttack).Hits[0];
        Assert.Equal(hit.Damage, two.Fighters[1].Damage);
        Assert.True(two.Fighters[1].Pos.X < F(320));
    }

    [Fact]
    public void LedgeAttackCanBeBlockedAndInterruptedDuringRecovery()
    {
        var two = MatchState.Create(2, 1);
        two.Fighters[0].Pos = new FixVec2(F(425), F(-20));
        two.Fighters[0].Grounded = false;
        two.Fighters[0].Motion = Motion.Air;
        two.Fighters[1].Pos = new FixVec2(F(320), default);
        two.Fighters[1].Facing = 1;

        for (int i = 0; i < 40 && two.Fighters[0].Motion != Motion.LedgeHang; i++)
            Simulation.Step(two, [Idle, Idle]);
        for (int i = 0; i < MovementRules.HangMinTicks; i++)
            Simulation.Step(two, [Idle, Idle]);

        // Opponent shields the ledge attack.
        Simulation.Step(two, [new InputFrame(0, 0, Buttons.Attack), Shield]);
        int activeEnd = Moves.Get(MoveId.LedgeAttack).Hits[0].To;
        for (int i = 0; i < activeEnd + 2; i++)
            Simulation.Step(two, [Idle, Shield]);

        Assert.Equal(0, two.Fighters[1].Damage);
        Assert.True(two.Fighters[1].ShieldHealth < BoxRules.ShieldMax);

        // Opponent drops shield? Instead, test interruption on a clean setup where opponent jabs during recovery.
        two.Fighters[1].Pos = new FixVec2(F(330), default);
        two.Fighters[1].Motion = Motion.Stand;
        two.Fighters[1].MotionTicks = 0;
        two.Fighters[1].ShieldStun = 0;
        Simulation.Step(two, [Idle, new InputFrame(0, 0, Buttons.Attack)]);
        for (int i = 0; i < 6; i++)
            Simulation.Step(two, [Idle, Idle]);

        Assert.Equal(MoveId.None, two.Fighters[0].Move);
        Assert.True(two.Fighters[0].HitstunTicks > 0);
    }

    [Fact]
    public void LedgeAttackIsMirroredOnTheLeftLedge()
    {
        PutInAir(-425, -20);
        RunUntil(f => f.Motion == Motion.LedgeHang, Idle);
        Run(MovementRules.HangMinTicks, Idle);

        Run(1, new InputFrame(0, 0, Buttons.Attack));
        Assert.Equal(Motion.LedgeAttack, Fighter.Motion);
        Assert.Equal(1, Fighter.Facing);

        Run(MovementRules.LedgeAttackClimbTicks, Idle);
        Assert.True(Fighter.Grounded);
        Assert.Equal(new FixVec2(F(-400 + MovementRules.LedgeAttackDistance), default), Fighter.Pos);
    }

    [Fact]
    public void LedgeIsOccupiedDuringLedgeAttackClimbAndFreeAfter()
    {
        var two = MatchState.Create(2, 1);
        two.Fighters[0].Pos = new FixVec2(F(425), F(-20));
        two.Fighters[0].Grounded = false;
        two.Fighters[0].Motion = Motion.Air;

        for (int i = 0; i < 40 && two.Fighters[0].Motion != Motion.LedgeHang; i++)
            Simulation.Step(two, [Idle, Idle]);
        for (int i = 0; i < MovementRules.HangMinTicks; i++)
            Simulation.Step(two, [Idle, Idle]);

        // Start ledge attack and put fighter 1 next to the same ledge during climb-up.
        Simulation.Step(two, [new InputFrame(0, 0, Buttons.Attack), Idle]);
        two.Fighters[1].Pos = new FixVec2(F(425), F(-20));
        two.Fighters[1].Vel = default;
        two.Fighters[1].Grounded = false;
        two.Fighters[1].Motion = Motion.Air;
        Simulation.Step(two, [Idle, Idle]);
        Assert.Equal(Motion.Air, two.Fighters[1].Motion);

        // Once fighter 0 finishes climbing onto the floor, fighter 1 can grab the ledge.
        for (int i = 0; i < MovementRules.LedgeAttackClimbTicks; i++)
            Simulation.Step(two, [Idle, Idle]);
        two.Fighters[1].Pos = new FixVec2(F(425), F(-20));
        two.Fighters[1].Vel = default;
        two.Fighters[1].Grounded = false;
        two.Fighters[1].Motion = Motion.Air;
        Simulation.Step(two, [Idle, Idle]);
        Assert.Equal(Motion.LedgeHang, two.Fighters[1].Motion);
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
    [Theory, InlineData(StageId.Fort, 36_000), InlineData(StageId.DriveThru, 9_000), InlineData(StageId.Bog, 9_000),
        InlineData(StageId.Sauce, 9_000), InlineData(StageId.ThreeAm, 9_000),
        InlineData(StageId.Garage, 9_000), InlineData(StageId.PowShed, 9_000), InlineData(StageId.Arena, 9_000),
        InlineData(StageId.Colosseum, 9_000), InlineData(StageId.RingOfLaw, 9_000), InlineData(StageId.LumbyCastle, 9_000),
        InlineData(StageId.Wildy, 9_000), InlineData(StageId.PartyRoom, 9_000)]
    public void RandomPlayNeverGetsInsideTheFloor(StageId stage, int ticks)
    {
        var random = new Random(99);
        var state = MatchState.Create(8, 1, default, [FighterKind.John, FighterKind.Meatball, FighterKind.Anne, FighterKind.Moss, FighterKind.Drill], stage);
        var seen = new HashSet<Motion>();
        var inputs = new InputFrame[8];
        for (int tick = 0; tick < ticks; tick++)
        {
            for (int i = 0; i < 8; i++)
            {
                if (random.Next(8) == 0)
                    inputs[i] = new InputFrame(
                        (sbyte)(random.Next(-2, 3) * 50), (sbyte)(random.Next(-2, 3) * 50), (Buttons)random.Next(64));
            }
            if (tick < 400) inputs[7] = Shield; // Random play never holds a shield for long enough to break it.
            // Whoever presses shield all the time never techs, so these only do it while they tumble down.
            for (int i = 4; i < 8; i++) // Hurt enough to be knocked down often.
                state.Fighters[i].Damage = Math.Max(state.Fighters[i].Damage, 80);
            for (int i = 4; i < 7; i++)
            {
                ref BoxFighter fighter = ref state.Fighters[i];
                bool techs = fighter.Motion == Motion.Tumble && fighter.Pos.Y < F(80) && fighter.Vel.Y < F(0);
                if (techs) inputs[i] = inputs[i] with { StickX = (sbyte)(50 * (i - 5)) }; // One on the spot, the others roll.
                inputs[i] = inputs[i] with
                {
                    Buttons = inputs[i].Buttons & ~Buttons.Shield | (techs ? Buttons.Shield : Buttons.None),
                };
            }
            // Random presses nearly always roll or attack off the floor, so one of them just gets up.
            if (state.Fighters[4].Motion == Motion.Down) inputs[4] = new InputFrame(0, 100, Buttons.None);
            Simulation.Step(state, inputs);
            foreach (var fighter in state.Fighters)
            {
                seen.Add(fighter.Motion);
                bool isInside = fighter.Pos.Y < F(0) && fighter.Pos.Y > F(-Stage.FloorDepth - Bodies.Get(fighter.Kind).Height)
                    && Fix.Abs(fighter.Pos.X) < state.Stage.FloorEdge;
                Assert.False(isInside, $"{fighter.Motion} at {fighter.Pos}");
                Assert.True(!fighter.Grounded || state.Stage.Surfaces.Any(s => F(s.Y) == fighter.Pos.Y && s.IsUnder(fighter.Pos.X)));
            }
        }
        if (stage == StageId.Fort) // The long run, in which everything happens.
            Assert.Equal(Enum.GetValues<Motion>().Order(), seen.Order());
    }
}
