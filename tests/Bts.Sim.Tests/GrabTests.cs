namespace Bts.Sim.Tests;

public class GrabTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Shield = new(0, 0, Buttons.Shield);
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);
    private static readonly InputFrame Grab = new(0, 0, Buttons.Grab);

    private MatchState _state = Facing(1);

    private ref BoxFighter Holder => ref _state.Fighters[0];
    private ref BoxFighter Held => ref _state.Fighters[1];

    /// <summary>Player 0 faces player 1 from close by. Player 2 is out of the way.</summary>
    private static MatchState Facing(int facing)
    {
        var state = MatchState.Create(3, 1);
        state.Fighters[0].Pos = default;
        state.Fighters[0].Facing = (sbyte)facing;
        state.Fighters[1].Pos = new FixVec2(Fix.FromInt(facing * 45), default);
        state.Fighters[1].Facing = (sbyte)-facing;
        state.Fighters[2].Pos = new FixVec2(Fix.FromInt(-facing * 300), default);
        return state;
    }

    private void Run(int ticks, InputFrame holder, InputFrame held)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [holder, held, Idle]);
    }

    private static InputFrame Stick(int x, int y) => new((sbyte)x, (sbyte)y, Buttons.None);

    private void Catch(InputFrame held = default)
    {
        Run(1, Grab, held);
        Run(Moves.Get(MoveId.Grab).Grab!.From - 1, Idle, held);
        Assert.Equal((Motion.Hold, Motion.Held), (Holder.Motion, Held.Motion));
    }

    [Fact]
    public void AGrabGoesThroughAShield()
    {
        Run(3, Idle, Shield);
        Catch(Shield);
        Assert.Equal((1, 0), (Holder.Partner, Held.Partner));
        Assert.Equal(0, Held.Damage);
        Run(2, Idle, Shield);
        Assert.Equal(Motion.Held, Held.Motion);
        Assert.Equal(-Holder.Facing, Held.Facing);
    }

    [Fact]
    public void AttackingFromAShieldGrabs()
    {
        Run(3, Shield, Idle);
        Run(1, new InputFrame(0, 0, Buttons.Shield | Buttons.Attack), Idle);
        Assert.Equal(MoveId.Grab, Holder.Move);
        Run(8, Shield, Idle);
        Assert.Equal(Motion.Hold, Holder.Motion);
    }

    [Fact]
    public void RunningMakesItADashGrab()
    {
        Holder.Pos = new FixVec2(Fix.FromInt(-200), default);
        Run(15, Stick(100, 0), Idle);
        Run(1, new InputFrame(100, 0, Buttons.Grab), Idle);
        Assert.Equal(MoveId.DashGrab, Holder.Move);
    }

    [Fact]
    public void AMissLeavesTheGrabberOpen()
    {
        Held.Pos = new FixVec2(Fix.FromInt(200), default);
        Run(1, Grab, Idle);
        Run(Moves.Get(MoveId.Grab).Ticks - 2, Attack, Idle);
        Assert.Equal(MoveId.Grab, Holder.Move);
        Assert.Equal(Motion.Stand, Held.Motion);
    }

    [Theory, InlineData(Motion.SpotDodge), InlineData(Motion.Roll)]
    public void DodgesAvoidAGrab(Motion motion)
    {
        Run(5, Grab, Idle);
        Held.Motion = motion;
        Held.MotionTicks = 5;
        Run(4, Idle, Idle);
        Assert.Equal(Grabs.None, Holder.Partner);
    }

    public static TheoryData<int, int, int, MoveId> Throws => new()
    {
        { 1, 100, 0, MoveId.ForwardThrow }, { 1, -100, 0, MoveId.BackThrow },
        { -1, -100, 0, MoveId.ForwardThrow }, { -1, 100, 0, MoveId.BackThrow },
        { 1, 0, 100, MoveId.UpThrow }, { -1, 0, -100, MoveId.DownThrow },
    };

    [Theory, MemberData(nameof(Throws))]
    public void TheStickChoosesTheThrow(int facing, int x, int y, MoveId id)
    {
        _state = Facing(facing);
        Catch();
        Run(3, Idle, Idle);
        Run(1, Stick(x, y), Idle);
        Assert.Equal(id, Holder.Move);
        Throw data = Moves.Get(id).Throw!;
        Run(data.At - 2, Idle, Idle);
        Assert.Equal(Motion.Held, Held.Motion);
        Run(1, Idle, Idle);

        Assert.Equal(data.Damage, Held.Damage);
        Assert.Equal((Grabs.None, Grabs.None), (Holder.Partner, Held.Partner));
        Assert.Equal(new FixVec2(Fix.FromInt(facing * data.X), Fix.FromInt(data.Y)), Held.Pos);
        Assert.True(Held.HitstunTicks > 0 && Held.Vel.Y > default(Fix));
        if (x != 0) Assert.Equal(Math.Sign(x), Held.Vel.X > default(Fix) ? 1 : -1);

        Run(60, Idle, Idle);
        Assert.Equal(Motion.Stand, Holder.Motion);
        Assert.Equal(data.Damage, Held.Damage);
    }

    [Fact]
    public void AStickHeldSinceBeforeTheCatchDoesNotThrow()
    {
        Run(3, Stick(50, 0), Idle);
        Held.Pos = Holder.Pos + new FixVec2(Fix.FromInt(40), default);
        Run(1, new InputFrame(50, 0, Buttons.Grab), Idle);
        Run(20, Stick(50, 0), Idle);
        Assert.Equal((Motion.Hold, 0), (Holder.Motion, Holder.AttackTicks));
    }

    [Fact]
    public void APummelHurtsOnceWithoutLettingGo()
    {
        Catch();
        Run(1, Attack, Idle);
        Assert.Equal(MoveId.Pummel, Holder.Move);
        Run(30, Idle, Idle);
        Assert.Equal(Moves.Get(MoveId.Pummel).Pummel!.Damage, Held.Damage);
        Assert.Equal(Motion.Held, Held.Motion);
    }

    private int TicksUntilFree(int damage, bool struggles)
    {
        _state = Facing(1);
        Catch();
        Held.Damage = damage;
        Held.HeldTicks = Grabs.HoldTicks + damage;
        int ticks = 0;
        while (Held.Motion == Motion.Held && ticks < 1000)
            Run(1, Idle, struggles && ticks++ % 4 < 2 ? Attack : struggles ? Idle : Waited(ref ticks));
        Assert.Equal(Motion.Release, Holder.Motion);
        Assert.Equal(damage, Held.Damage);
        return ticks;
    }

    private static InputFrame Waited(ref int ticks)
    {
        ticks++;
        return Idle;
    }

    [Fact]
    public void StrugglingEndsAHoldSoonerAndDamageMakesItLonger()
    {
        int waiting = TicksUntilFree(0, struggles: false);
        Assert.Equal(Grabs.HoldTicks, waiting);
        Assert.True(TicksUntilFree(0, struggles: true) < waiting / 2);
        Assert.Equal(waiting + 50, TicksUntilFree(50, struggles: false));
    }

    [Theory, InlineData(0), InlineData(1)]
    public void HittingEitherSideEndsTheHold(int target)
    {
        Catch();
        ref BoxFighter other = ref _state.Fighters[2];
        int side = target == 0 ? -1 : 1;
        other.Pos = _state.Fighters[target].Pos + new FixVec2(Fix.FromInt(side * 42), default);
        other.Pos = other.Pos with { Y = default };
        other.Facing = (sbyte)-side;
        other.Move = MoveId.Jab;
        other.AttackTicks = 2;
        Run(1, Idle, Idle);
        Assert.True(_state.Fighters[target].Damage > 0);
        Assert.Equal((Grabs.None, Grabs.None), (Holder.Partner, Held.Partner));
        Assert.NotEqual(Motion.Held, Held.Motion);
        Run(40, Idle, Idle);
        Assert.NotEqual(Motion.Hold, Holder.Motion);
    }

    [Fact]
    public void AHoldEndsWhenTheHolderLeaves()
    {
        Catch();
        Run(1, new InputFrame(0, 0, Buttons.Gone), Idle);
        Assert.Equal((Motion.Air, Grabs.None), (Held.Motion, Held.Partner));
    }

    [Fact]
    public void TwoWhoGrabEachOtherBothStumble()
    {
        Run(Moves.Get(MoveId.Grab).Grab!.From, Grab, Grab);
        Assert.Equal((Motion.Release, Motion.Release), (Holder.Motion, Held.Motion));
        Assert.Equal(-Holder.Vel.X, Held.Vel.X);
    }

    [Fact]
    public void NobodyIsCaughtWhileStunned()
    {
        Held.HitstunTicks = 30;
        Run(12, Grab, Idle);
        Assert.Equal(Grabs.None, Holder.Partner);
    }
}
