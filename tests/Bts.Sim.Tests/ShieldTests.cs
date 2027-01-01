namespace Bts.Sim.Tests;

public class ShieldTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Shield = new(0, 0, Buttons.Shield);
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);
    private static readonly InputFrame Smash = new(0, 0, Buttons.Smash);

    private readonly MatchState _state = MatchState.Create(2, 1);

    private ref BoxFighter Attacker => ref _state.Fighters[0];
    private ref BoxFighter Fighter => ref _state.Fighters[1];

    public ShieldTests()
    {
        Attacker.Pos = new FixVec2(Fix.FromInt(0), default);
        Fighter.Pos = new FixVec2(Fix.FromInt(50), default);
        Attacker.Facing = 1;
        Fighter.Facing = -1;
    }

    private void Run(int ticks, InputFrame attacker, InputFrame fighter)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [attacker, fighter]);
    }

    private static InputFrame Hold(int x, int y) => new((sbyte)x, (sbyte)y, Buttons.Shield);

    /// <summary>Starts a forward smash at a fighter who keeps an input, and runs it until it is over.</summary>
    private void SmashAt(InputFrame fighter)
    {
        Run(1, Smash, fighter);
        Run(Moves.Get(MoveId.ForwardSmash).Ticks + 15, Idle, fighter);
    }

    [Fact]
    public void HoldingTheButtonShieldsAndLettingGoTakesAMoment()
    {
        Run(5, Idle, Shield);
        Assert.Equal(Motion.Shield, Fighter.Motion);
        Assert.True(Fighter.ShieldHealth < BoxRules.ShieldMax);
        Run(1, Idle, Idle);
        Assert.Equal(Motion.ShieldDrop, Fighter.Motion);
        Run(MovementRules.ShieldDropTicks - 1, Idle, Attack);
        Assert.Equal(0, Fighter.AttackTicks);
        Run(1, Idle, Idle);
        Assert.Equal(Motion.Stand, Fighter.Motion);
        Run(20, Idle, Idle);
        Assert.Equal(BoxRules.ShieldMax, Fighter.ShieldHealth);
    }

    [Fact]
    public void AShieldTakesTheHitAndPushesBack()
    {
        Run(3, Idle, Shield);
        SmashAt(Shield);
        Assert.Equal(0, Fighter.Damage);
        Assert.Equal(BoxRules.Never, Fighter.HitTick);
        Assert.NotEqual(BoxRules.Never, Fighter.BlockTick);
        Assert.Equal(0, Fighter.BlockBy);
        Assert.Equal(Motion.Shield, Fighter.Motion);
        Assert.True(Fighter.Pos.X > Fix.FromInt(60));
        Assert.True(Fighter.ShieldHealth < BoxRules.ShieldMax - 16 * BoxRules.ShieldCostPerDamage);
    }

    [Fact]
    public void ABlockFreezesBothAndHoldsTheShieldUp()
    {
        Run(2, Idle, Shield);
        Run(3, Attack, Shield);
        Assert.Equal(_state.Tick - 1, Fighter.BlockTick);
        Assert.True(Attacker.FreezeTicks > 0);
        Assert.Equal(Attacker.FreezeTicks, Fighter.FreezeTicks);
        int stuck = Fighter.FreezeTicks + Fighter.ShieldStun;
        Run(stuck, Idle, Idle);
        Assert.Equal(Motion.Shield, Fighter.Motion);
        Run(1, Idle, Idle);
        Assert.Equal(Motion.ShieldDrop, Fighter.Motion);
    }

    [Fact]
    public void ASmallShieldLetsHitsPast()
    {
        Run(2, Idle, Shield);
        Fighter.ShieldHealth = 400;
        Fighter.Pos = new FixVec2(Fix.FromInt(0), default);
        Attacker.Pos = new FixVec2(Fix.FromInt(0), Fix.FromInt(54)); // A hit at the very top of the head.
        Attacker.Grounded = false;
        Attacker.Motion = Motion.Air;
        Attacker.Move = MoveId.NeutralAir;
        Attacker.AttackTicks = Moves.Get(MoveId.NeutralAir).Hits[0].From - 1;
        Run(1, Idle, Shield);
        Assert.True(Fighter.Damage > 0);
        Assert.Equal(Motion.Air, Fighter.Motion);
    }

    [Fact]
    public void AFullShieldCoversTheWholeBody()
    {
        int half = BoxRules.BoxWidth / 2, middle = BoxRules.BoxHeight / 2;
        Assert.True(BoxRules.ShieldRadiusFull * BoxRules.ShieldRadiusFull > half * half + middle * middle);
        Assert.Equal(BoxRules.ShieldRadiusFull, Combat.ShieldRadius(Fighter));
    }

    [Fact]
    public void ABrokenShieldLeavesItsOwnerDizzy()
    {
        Run(2, Idle, Shield);
        Fighter.ShieldHealth = 1000;
        Run(1, Smash, Shield);
        while (Fighter.BreakTick == BoxRules.Never) Run(1, Idle, Shield);
        Assert.Equal(Motion.Broken, Fighter.Motion);
        Assert.Equal(0, Fighter.Damage);
        Assert.True(Movement.IsInvulnerable(Fighter));
        Run(80, Idle, Attack);
        Assert.True(Fighter.Grounded);
        Assert.Equal((Motion.Broken, 0), (Fighter.Motion, Fighter.AttackTicks));
        Assert.False(Movement.IsInvulnerable(Fighter));
        Run(BoxRules.BrokenTicks, Idle, Idle);
        Assert.Equal(Motion.Stand, Fighter.Motion);
        Assert.True(Fighter.ShieldHealth > 0);
    }

    [Fact]
    public void HoldingAShieldTooLongBreaksIt()
    {
        Run(BoxRules.ShieldMax / BoxRules.ShieldDrain + 1, Idle, Shield);
        Assert.Equal(Motion.Broken, Fighter.Motion);
    }

    [Theory, InlineData(100, 1), InlineData(100, -1), InlineData(-100, 1), InlineData(-100, -1)]
    public void FlickingSidewaysRollsAndEndsFacingBack(int x, int facing)
    {
        Fighter.Pos = default;
        Fighter.Facing = (sbyte)facing;
        Run(5, Idle, Shield);
        Run(MovementRules.RollTicks + 1, Idle, Hold(x, 0));
        int distance = MovementRules.RollSpeed * (MovementRules.RollMoveTo - MovementRules.RollMoveFrom + 1);
        Assert.Equal(Fix.FromInt(Math.Sign(x) * distance), Fighter.Pos.X);
        Assert.Equal(-Math.Sign(x), Fighter.Facing);
        Run(1, Idle, Hold(x, 0));
        Assert.Equal(Motion.Shield, Fighter.Motion); // Still holding the stick does not roll again.
    }

    [Fact]
    public void ARollStopsAtTheEdge()
    {
        Fighter.Pos = new FixVec2(Fix.FromInt(350), default);
        Run(5, Idle, Shield);
        Run(40, Idle, Hold(100, 0));
        Assert.True(Fighter.Grounded);
        Assert.Equal(Fix.FromInt(_state.Stage.FloorHalfWidth), Fighter.Pos.X);
    }

    [Theory, InlineData(0, -100, Motion.SpotDodge), InlineData(100, 0, Motion.Roll)]
    public void DodgesAvoidAHitInTheMiddleButNotAtTheEnd(int x, int y, Motion motion)
    {
        int last = motion == Motion.Roll ? MovementRules.RollSafeTo : MovementRules.SpotDodgeSafeTo;
        foreach (bool isSafe in new[] { true, false })
        {
            Run(3, Idle, Shield);
            Run(1, Idle, Hold(x, y));
            Assert.Equal(motion, Fighter.Motion);
            Run(isSafe ? last - 1 : last + 1, Idle, Idle);
            Attacker.Pos = Fighter.Pos - new FixVec2(Fix.FromInt(40), default);
            Attacker.Facing = 1;
            Attacker.Move = MoveId.Jab;
            Attacker.AttackTicks = 2;
            Attacker.HitMask = 0;
            Run(1, Idle, Idle);
            Assert.Equal(isSafe, Fighter.Damage == 0);
            Combat.Stop(ref Attacker);
            Run(60, Idle, Idle);
            Fighter.Pos = new FixVec2(Fix.FromInt(50), default);
        }
    }

    [Fact]
    public void JumpingCancelsTheShieldWithoutAnAirDodge()
    {
        Run(2, Idle, Shield);
        Run(1, Idle, new InputFrame(0, 0, Buttons.Shield | Buttons.Jump));
        Assert.Equal(Motion.JumpSquat, Fighter.Motion);
        Run(MovementRules.JumpSquatTicks + 1, Idle, Shield);
        Assert.Equal(Motion.Air, Fighter.Motion);
    }

    [Fact]
    public void FallingGivesAFreshShield()
    {
        Fighter.ShieldHealth = 10;
        Fighter.Pos = new FixVec2(Fix.FromInt(_state.Stage.BoundaryX + 50), default);
        Run(1, Idle, Idle);
        Assert.Equal(BoxRules.ShieldMax, Fighter.ShieldHealth);
    }
}
