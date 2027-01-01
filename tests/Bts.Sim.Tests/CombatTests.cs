namespace Bts.Sim.Tests;

public class CombatTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);

    private static InputFrame Stick(int x, int y, Buttons buttons = Buttons.None) => new((sbyte)x, (sbyte)y, buttons);

    private static void Run(MatchState state, int ticks, params InputFrame[] inputs)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(state, inputs);
    }

    private static Fix F(int value) => Fix.FromInt(value);

    /// <summary>Fighters on the floor at the given positions, all facing right.</summary>
    private static MatchState Placed(params int[] xs)
    {
        var state = MatchState.Create(xs.Length, 1);
        for (int i = 0; i < xs.Length; i++)
        {
            state.Fighters[i].Pos = new FixVec2(F(xs[i]), default);
            state.Fighters[i].Facing = 1;
        }
        return state;
    }

    private static MoveId MoveAfter(MatchState state, params InputFrame[] inputs)
    {
        foreach (var input in inputs) Simulation.Step(state, [input]);
        return state.Fighters[0].Move;
    }

    private static MatchState InAir(int facing = 1)
    {
        var state = Placed(0);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = new FixVec2(default, F(400));
        fighter.Grounded = false;
        fighter.Motion = Motion.Air;
        fighter.Facing = (sbyte)facing;
        return state;
    }

    [Fact]
    public void TheStickChoosesTheMoveOnTheGround()
    {
        const Buttons attack = Buttons.Attack, smash = Buttons.Smash;
        Assert.Equal(MoveId.Jab, MoveAfter(Placed(0), Attack));
        Assert.Equal(MoveId.ForwardTilt, MoveAfter(Placed(0), Stick(50, 0, attack)));
        Assert.Equal(MoveId.UpTilt, MoveAfter(Placed(0), Stick(0, 50, attack)));
        Assert.Equal(MoveId.DownTilt, MoveAfter(Placed(0), Stick(0, -70), Idle, Stick(0, -70, attack)));
        Assert.Equal(MoveId.ForwardSmash, MoveAfter(Placed(0), Stick(100, 0, attack)));
        Assert.Equal(MoveId.ForwardSmash, MoveAfter(Placed(0), Stick(100, 0), Stick(100, 0), Stick(100, 0, attack)));
        Assert.Equal(MoveId.UpSmash, MoveAfter(Placed(0), Stick(0, 100, attack)));
        Assert.Equal(MoveId.DownSmash, MoveAfter(Placed(0), Stick(0, -100, attack)));
        Assert.Equal(MoveId.ForwardSmash, MoveAfter(Placed(0), Stick(0, 0, smash)));
        Assert.Equal(MoveId.UpSmash, MoveAfter(Placed(0), Stick(0, 50, smash)));
    }

    [Fact]
    public void RunningMakesItADashAttack()
    {
        var state = Placed(-300);
        Run(state, 20, Stick(100, 0));
        Assert.Equal(MoveId.DashAttack, MoveAfter(state, Stick(100, 0, Buttons.Attack)));
        Fix start = state.Fighters[0].Pos.X;
        Run(state, 15, Idle);
        Assert.True(state.Fighters[0].Pos.X > start + F(80));
    }

    [Theory]
    [InlineData(0, 0, 1, MoveId.NeutralAir), InlineData(100, 0, 1, MoveId.ForwardAir)]
    [InlineData(-100, 0, 1, MoveId.BackAir), InlineData(-100, 0, -1, MoveId.ForwardAir)]
    [InlineData(0, 100, 1, MoveId.UpAir), InlineData(0, -100, 1, MoveId.DownAir)]
    public void TheStickChoosesTheMoveInTheAir(int x, int y, int facing, MoveId move)
    {
        var state = InAir(facing);
        Assert.Equal(move, MoveAfter(state, Stick(x, y, Buttons.Attack)));
        Assert.Equal(facing, state.Fighters[0].Facing);
    }

    /// <summary>Starts a move by hand, with someone standing right where its first hit area is.</summary>
    private static MatchState Swinging(MoveId id, int facing, FighterKind kind = FighterKind.John)
    {
        HitArea hit = Moves.Get(id, kind).Hits[0];
        var state = Placed(0, facing * (hit.X + hit.Width / 2));
        state.Fighters[0].Kind = kind;
        state.Fighters[0].Facing = (sbyte)facing;
        state.Fighters[0].Move = id;
        state.Fighters[0].AttackTicks = 1;
        for (int i = 0; i < 2; i++) state.Fighters[i].Pos += new FixVec2(default, F(300));
        state.Fighters[1].Pos += new FixVec2(default, F(hit.Y + hit.Height / 2 - BoxRules.BoxHeight / 2));
        return state;
    }

    public static TheoryData<MoveId, FighterKind> AllMoves
    {
        get
        {
            var data = new TheoryData<MoveId, FighterKind>();
            foreach (FighterKind kind in Enum.GetValues<FighterKind>())
                foreach (MoveId id in Enum.GetValues<MoveId>().Where(id => Moves.Get(id, kind).Hits.Length > 0))
                    data.Add(id, kind);
            return data;
        }
    }

    [Theory, MemberData(nameof(AllMoves))]
    public void EveryMoveHitsWhenAndWhereItsDataSays(MoveId id, FighterKind kind)
    {
        Move move = Moves.Get(id, kind);
        HitArea hit = move.Hits[0];
        foreach (int facing in new[] { 1, -1 })
        {
            var state = Swinging(id, facing, kind);
            FixVec2[] places = [state.Fighters[0].Pos, state.Fighters[1].Pos];
            int ticks = 0;
            while (state.Fighters[1].HitTick == BoxRules.Never && ticks++ < 60)
            {
                for (int i = 0; i < 2; i++) // Hold both in place, in the air.
                {
                    state.Fighters[i].Pos = places[i];
                    state.Fighters[i].Vel = default;
                    state.Fighters[i].Grounded = false;
                    state.Fighters[i].Motion = Motion.Air;
                }
                Run(state, 1, Idle, Idle);
            }

            Assert.Equal(hit.From - 1, ticks);
            Assert.Equal(hit.Damage, state.Fighters[1].Damage);
            bool isForward = Combat.Sin(hit.Angle + 90) > default(Fix);
            // The get-up attack launches to the side that the target is on, and its first hit is behind.
            bool goesRight = id == MoveId.GetUpAttack ? places[1].X > places[0].X : isForward == facing > 0;
            if (Math.Abs(hit.Angle) is < 80 or > 100)
                Assert.Equal(goesRight, state.Fighters[1].Vel.X > default(Fix));
            Assert.Equal(hit.Angle > 0, state.Fighters[1].Vel.Y > default(Fix));
        }
    }

    [Fact]
    public void JabHitsOnceAndOnlyWithinReach()
    {
        HitArea jab = Moves.Get(MoveId.Jab).Hits[0];
        int reach = jab.X + jab.Width + BoxRules.BoxWidth / 2;
        var outside = Placed(0, reach);
        Run(outside, 20, Attack, Idle);
        Assert.Equal(0, outside.Fighters[1].Damage);

        var inside = Placed(0, reach - 1);
        for (int i = 0; i < 20; i++)
        {
            inside.Fighters[1].Pos = new FixVec2(F(reach - 1), default);
            Run(inside, 1, Attack, Idle);
        }
        Assert.Equal(jab.Damage, inside.Fighters[1].Damage);
    }

    private static MatchState SmashHit(int damageBefore, int holdTicks = 1)
    {
        var state = Placed(0, 50);
        state.Fighters[1].Damage = damageBefore;
        Run(state, holdTicks, Stick(0, 0, Buttons.Smash), Idle);
        while (state.Fighters[1].HitTick == BoxRules.Never) Run(state, 1, Idle, Idle);
        return state;
    }

    [Fact]
    public void DamageMakesHitsLaunchFurtherFreezeLongerAndStunLonger()
    {
        BoxFighter fresh = SmashHit(0).Fighters[1], hurt = SmashHit(100).Fighters[1];
        Assert.True(hurt.Vel.X > fresh.Vel.X);
        Assert.True(hurt.HitPower > fresh.HitPower + 10);
        Assert.True(hurt.FreezeTicks > fresh.FreezeTicks);
        Assert.True(hurt.HitstunTicks > fresh.HitstunTicks);
        Assert.InRange(SmashHit(900).Fighters[1].FreezeTicks, 1, BoxRules.FreezeMax);
    }

    [Fact]
    public void HoldingTheButtonChargesASmash()
    {
        int full = SmashHit(0, holdTicks: 200).Fighters[1].Damage;
        int half = SmashHit(0, holdTicks: 38).Fighters[1].Damage;
        int damage = Moves.Get(MoveId.ForwardSmash).Hits[0].Damage;
        Assert.Equal(damage, SmashHit(0).Fighters[1].Damage);
        Assert.Equal(damage * 140 / 100, full);
        Assert.InRange(half, damage + 1, full - 1);
    }

    [Fact]
    public void AHitFreezesBothSidesThenLaunches()
    {
        var state = Placed(0, 50);
        Run(state, 3, Attack, Idle);
        int freeze = state.Fighters[1].FreezeTicks;
        Assert.True(freeze >= BoxRules.FreezeBase);
        Assert.Equal(freeze, state.Fighters[0].FreezeTicks);

        Run(state, freeze, Idle, Idle);
        Assert.Equal(new FixVec2(F(50), default), state.Fighters[1].Pos);
        Assert.Equal(3, state.Fighters[0].AttackTicks);

        Run(state, 1, Idle, Idle);
        Assert.Equal(4, state.Fighters[0].AttackTicks);
        Assert.True(state.Fighters[1].Pos.Y > default(Fix));
    }

    [Fact]
    public void BystandersKeepMovingDuringAFreeze()
    {
        var state = Placed(0, 50, 200);
        Run(state, 3, Attack, Idle, Stick(100, 0));
        Fix before = state.Fighters[2].Pos.X;
        Run(state, 2, Idle, Idle, Stick(100, 0));
        Assert.Equal(before + F(2 * MovementRules.DashSpeed), state.Fighters[2].Pos.X);
    }

    [Fact]
    public void AStunnedFighterCannotAct()
    {
        var state = SmashHit(50);
        Run(state, state.Fighters[1].FreezeTicks, Idle, Idle);
        int stun = state.Fighters[1].HitstunTicks;
        Fix speed = state.Fighters[1].Vel.X;
        for (int i = 0; i < stun; i++) Run(state, 1, Idle, Stick(-100, 0, i % 2 == 0 ? Buttons.Attack : Buttons.Jump));
        Assert.Equal(speed, state.Fighters[1].Vel.X);
        Assert.Equal(0, state.Fighters[1].AttackTicks);
        Run(state, 2, Idle, Stick(-100, 0, Buttons.Attack));
        Assert.True(state.Fighters[1].AttackTicks > 0);
    }

    [Fact]
    public void HoldingTheStickBendsTheFlight()
    {
        FixVec2 Launch(int x, int y)
        {
            var state = SmashHit(50);
            Run(state, state.Fighters[1].FreezeTicks, Idle, Stick(x, y));
            return state.Fighters[1].Vel;
        }

        FixVec2 straight = Launch(0, 0), higher = Launch(-100, 100), lower = Launch(100, -100);
        Assert.True(higher.Y > straight.Y && higher.X < straight.X);
        Assert.True(lower.Y < straight.Y && lower.X > straight.X);
        long Length(FixVec2 v) => (v.X.Raw / 256) * (v.X.Raw / 256) + (v.Y.Raw / 256) * (v.Y.Raw / 256);
        Assert.InRange(Length(higher), Length(straight) * 98 / 100, Length(straight) * 102 / 100);
    }

    [Fact]
    public void AttacksAtTheSameTimeTrade()
    {
        var state = Placed(-25, 25);
        state.Fighters[1].Facing = -1;
        Run(state, 3, Attack, Attack);
        Assert.All(state.Fighters.Take(2), f => Assert.Equal((4, 0), (f.Damage, f.AttackTicks)));
        Assert.Equal(-state.Fighters[0].Vel.X, state.Fighters[1].Vel.X);
    }

    [Fact]
    public void HitsAtTheSameTimeAddUpAndTheStrongestLaunches()
    {
        var state = Placed(-50, 0, 50);
        state.Fighters[2].Facing = -1;
        state.Fighters[0].Move = MoveId.Jab;
        state.Fighters[0].AttackTicks = 2;
        state.Fighters[2].Move = MoveId.ForwardTilt;
        state.Fighters[2].AttackTicks = 6;
        Run(state, 1, Idle, Idle, Idle);
        Assert.Equal(13, state.Fighters[1].Damage);
        Assert.Equal(2, state.Fighters[1].HitBy);
        Assert.True(state.Fighters[1].Vel.X < default(Fix));
    }

    [Fact]
    public void LandingDuringAnAirAttackTakesLonger()
    {
        var state = InAir();
        Run(state, 1, Stick(0, -100, Buttons.Attack));
        state.Fighters[0].Pos = new FixVec2(default, F(20));
        while (!state.Fighters[0].Grounded) Run(state, 1, Idle);
        Assert.Equal(Motion.AttackLanding, state.Fighters[0].Motion);
        Assert.Equal(MoveId.None, state.Fighters[0].Move);
        Run(state, Moves.Get(MoveId.DownAir).Landing - 1, Attack);
        Assert.Equal(Motion.AttackLanding, state.Fighters[0].Motion);
        Run(state, 2, Idle);
        Assert.Equal(Motion.Stand, state.Fighters[0].Motion);
    }

    [Fact]
    public void SineIsCloseEnough()
    {
        for (int degrees = -360; degrees <= 360; degrees++)
            Assert.Equal(Math.Sin(degrees * Math.PI / 180), Combat.Sin(degrees).Raw / 65536.0, 0.002);
    }

    private static string BaseData() =>
        new StreamReader(typeof(Moves).Assembly.GetManifestResourceStream("base-moves.json")!).ReadToEnd();

    [Theory]
    [InlineData("\"ticks\": 16", "\"ticks\": \"long\"", "test.json: jab: ticks")]
    [InlineData("\"ticks\": 16", "\"ticks\": 16, \"tikcs\": 3", "test.json: jab: tikcs is not a known field")]
    [InlineData("\"jab\"", "\"jabb\"", "test.json: jab is missing")]
    [InlineData("\"from\": 3, \"to\": 5", "\"from\": 3, \"to\": 2", "test.json: jab: hits[0]: to")]
    [InlineData("\"from\": 3, \"to\": 5, ", "\"to\": 5, ", "test.json: jab: hits[0]: from is missing")]
    [InlineData("\"chargeAt\": 8", "\"chargeAt\": 30", "test.json: forwardSmash: chargeAt")]
    [InlineData("\"at\": 6", "\"at\": 60", "test.json: pummel: pummel: at")]
    [InlineData("\"y\": 52", "\"y\": -5", "test.json: upThrow: throw: y")]
    [InlineData("\"life\": 60", "\"life\": 0", "test.json: neutralSpecial: shot: life")]
    [InlineData("\"ticks\": 6, \"width\": 120", "\"ticks\": 6, \"width\": 0", "test.json: downSpecial: shot: burst: width")]
    [InlineData("\"x\": 13", "\"x\": 99", "test.json: sideSpecial: rush[1]: x")]
    [InlineData("{", "", "test.json: ")]
    public void MistakesInTheDataAreNamed(string text, string mistake, string message)
    {
        string data = BaseData();
        int at = data.IndexOf(text, StringComparison.Ordinal);
        Assert.True(at >= 0);
        data = data[..at] + mistake + data[(at + text.Length)..];
        Assert.Contains(message, Assert.Throws<FormatException>(() => Moves.Parse(data, "test.json")).Message);
    }
}
