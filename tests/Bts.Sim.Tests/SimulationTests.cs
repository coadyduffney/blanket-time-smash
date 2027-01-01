using System.Text.RegularExpressions;

namespace Bts.Sim.Tests;

public class SimulationTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Jump = new(0, 0, Buttons.Jump);
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);
    private static readonly InputFrame Gone = new(0, 0, Buttons.Gone);

    /// <summary>How long a hit on an undamaged fighter freezes both sides.</summary>
    private const int FreshHitFreeze = 4;

    private static void Run(MatchState state, int ticks, params InputFrame[] inputs)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(state, inputs);
    }

    private static Fix F(int value) => Fix.FromInt(value);

    private static FixVec2 At(int x, int y = 0) => new(F(x), F(y));

    /// <summary>A match with fighters on the floor at the given positions.</summary>
    private static MatchState Placed(params int[] xs)
    {
        var state = MatchState.Create(xs.Length, 1);
        for (int i = 0; i < xs.Length; i++) state.Fighters[i].Pos = At(xs[i]);
        return state;
    }

    private static InputFrame[] RandomInputs(Random random, int players)
    {
        var inputs = new InputFrame[players];
        for (int i = 0; i < players; i++)
            inputs[i] = new InputFrame(
                (sbyte)random.Next(-100, 101),
                (sbyte)random.Next(-100, 101),
                (Buttons)random.Next(0, 4));
        return inputs;
    }

    [Fact]
    public void SpawnsAreEvenAndFaceTheCentre()
    {
        var four = MatchState.Create(4, 1);
        Assert.Equal(new[] { At(-300), At(-100), At(100), At(300) }, four.Fighters.Take(4).Select(f => f.Pos));
        Assert.Equal(new sbyte[] { 1, 1, -1, -1 }, four.Fighters.Take(4).Select(f => f.Facing));
        Assert.All(four.Fighters.Take(4), f => Assert.True(f.Active && f.Grounded));
        Assert.All(four.Fighters.Skip(4), f => Assert.False(f.Active));

        var one = MatchState.Create(1, 1);
        Assert.Equal(At(0), one.Fighters[0].Pos);
        Assert.Equal(1, one.Fighters[0].Facing);
    }

    [Fact]
    public void BadArgumentsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchState.Create(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchState.Create(9, 1));
        Assert.Throws<ArgumentException>(() => Simulation.Step(MatchState.Create(2, 1), new InputFrame[1]));
    }

    [Fact]
    public void StickMovesBox()
    {
        var state = MatchState.Create(1, 1);
        Run(state, 10, Right);
        Assert.Equal(At(60), state.Fighters[0].Pos);
        Run(state, 1, Idle);
        Assert.Equal(At(60), state.Fighters[0].Pos);
    }

    [Fact]
    public void StickIsClamped()
    {
        var state = MatchState.Create(1, 1);
        Run(state, 10, new InputFrame(-128, 0, Buttons.None));
        Assert.Equal(At(-60), state.Fighters[0].Pos);
    }

    [Fact]
    public void WalkingOffTheEdgeFalls()
    {
        var state = Placed(398);
        Run(state, 2, Right);
        Assert.False(state.Fighters[0].Grounded);
        Assert.True(state.Fighters[0].Pos.Y < F(0));
    }

    [Fact]
    public void HeldJumpOnlyJumpsOnce()
    {
        var state = MatchState.Create(1, 1);
        int takeOffs = 0;
        for (int i = 0; i < 120; i++)
        {
            bool wasGrounded = state.Fighters[0].Grounded;
            Run(state, 1, Jump);
            if (wasGrounded && !state.Fighters[0].Grounded) takeOffs++;
        }
        Assert.Equal(1, takeOffs);
        Assert.True(state.Fighters[0].Grounded);
        Assert.Equal(F(0), state.Fighters[0].Pos.Y);
    }

    [Theory]
    [InlineData(2, 0), InlineData(3, 10), InlineData(8, 10), InlineData(9, 0)]
    public void AttackIsActiveFromTickThreeToEight(int tick, int damage)
    {
        var state = Placed(-30, 200);
        Run(state, tick - 1, Attack, Idle);
        state.Fighters[1].Pos = At(30);
        Run(state, 1, Attack, Idle);
        Assert.Equal(damage, state.Fighters[1].Damage);
    }

    [Fact]
    public void ReachStopsAtTouchingEdges()
    {
        var touching = Placed(0, 90);
        Run(touching, 3, Attack, Idle);
        Assert.Equal(0, touching.Fighters[1].Damage);

        var inside = Placed(0, 89);
        Run(inside, 3, Attack, Idle);
        Assert.Equal(10, inside.Fighters[1].Damage);
    }

    [Fact]
    public void AttackHitsOncePerSwing()
    {
        var state = Placed(-30, 30);
        for (int tick = 0; tick < 12 + FreshHitFreeze; tick++)
        {
            state.Fighters[1].Pos = At(30); // keep the target in reach for the whole swing
            Run(state, 1, Attack, Idle);
        }
        Assert.Equal(10, state.Fighters[1].Damage);
    }

    [Fact]
    public void HigherDamageLaunchesFurther()
    {
        var fresh = Placed(-30, 30);
        var hurt = Placed(-30, 30);
        hurt.Fighters[1].Damage = 100;
        Run(fresh, 3, Attack, Idle);
        Run(hurt, 3, Attack, Idle);
        Assert.Equal(new FixVec2(F(7), F(8) + Fix.Ratio(1, 2)), fresh.Fighters[1].Vel);
        Assert.True(Fix.Abs(hurt.Fighters[1].Vel.X) > Fix.Abs(fresh.Fighters[1].Vel.X));
    }

    [Fact]
    public void HitstunIgnoresInputForFifteenTicks()
    {
        var state = Placed(-30, 30);
        Run(state, 3, Attack, Idle);
        Fix launch = state.Fighters[1].Vel.X;
        var left = new InputFrame(-100, 0, Buttons.Attack);
        Run(state, FreshHitFreeze + 15, Idle, left);
        Assert.Equal(launch, state.Fighters[1].Vel.X);
        Assert.Equal(0, state.Fighters[1].AttackTicks);
        Assert.True(state.Fighters[1].AttackHeld);
        Run(state, 1, Idle, left);
        Assert.Equal(F(-6), state.Fighters[1].Vel.X);
    }

    [Fact]
    public void HitFreezesBothSidesThenLaunches()
    {
        var state = Placed(-30, 30);
        Run(state, 3, Attack, Idle);
        Assert.Equal(FreshHitFreeze, state.Fighters[0].FreezeTicks);
        Assert.Equal(FreshHitFreeze, state.Fighters[1].FreezeTicks);

        Run(state, FreshHitFreeze, Right, Idle);
        Assert.Equal(At(-30), state.Fighters[0].Pos);
        Assert.Equal(At(30), state.Fighters[1].Pos);
        Assert.Equal(3, state.Fighters[0].AttackTicks);

        Run(state, 1, Right, Idle);
        Assert.Equal(At(-24), state.Fighters[0].Pos);
        Assert.Equal(F(37), state.Fighters[1].Pos.X);
        Assert.True(state.Fighters[1].Pos.Y > F(0));
    }

    [Theory, InlineData(0, 4), InlineData(90, 9), InlineData(300, 12)]
    public void StrongerHitsFreezeLonger(int damageBefore, int freeze)
    {
        var state = Placed(-30, 30);
        state.Fighters[1].Damage = damageBefore;
        Run(state, 3, Attack, Idle);
        Assert.Equal(freeze, state.Fighters[0].FreezeTicks);
        Assert.Equal(freeze, state.Fighters[1].FreezeTicks);
    }

    [Fact]
    public void BystandersKeepMovingDuringAFreeze()
    {
        var state = Placed(-30, 30, 200);
        Run(state, 3, Attack, Idle, Right);
        Run(state, 2, Idle, Idle, Right);
        Assert.Equal(At(230), state.Fighters[2].Pos);
    }

    [Fact]
    public void JumpPressedDuringAFreezeHappensAfterIt()
    {
        var state = Placed(-30, 30);
        Run(state, 3, Attack, Idle);
        Run(state, FreshHitFreeze, Jump, Idle);
        Assert.True(state.Fighters[0].Grounded);
        Run(state, 1, Jump, Idle);
        Assert.False(state.Fighters[0].Grounded);
    }

    [Fact]
    public void TicksOfEventsAreRecorded()
    {
        var state = Placed(-30, 30);
        Assert.All(state.Fighters, f => Assert.Equal(
            (-1, -1, -1, -1, -1), (f.SwingTick, f.HitTick, f.JumpTick, f.LandTick, f.FallTick)));

        Run(state, 3, Attack, Jump);
        Assert.Equal(0, state.Fighters[0].SwingTick);
        Assert.Equal(-1, state.Fighters[0].HitTick);
        Assert.Equal(0, state.Fighters[1].JumpTick);
        Assert.Equal(2, state.Fighters[1].HitTick);
        Assert.Equal(0, state.Fighters[1].HitBy);

        while (!state.Fighters[1].Grounded) Run(state, 1, Idle, Idle);
        Assert.Equal(state.Tick - 1, state.Fighters[1].LandTick);

        state.Fighters[1].Pos = At(901);
        Run(state, 1, Idle, Idle);
        Assert.Equal(state.Tick - 1, state.Fighters[1].FallTick);
    }

    [Fact]
    public void SimultaneousAttacksTrade()
    {
        var state = Placed(-30, 30);
        Run(state, 3, Attack, Attack);
        Assert.Equal(10, state.Fighters[0].Damage);
        Assert.Equal(10, state.Fighters[1].Damage);
        Assert.Equal(0, state.Fighters[0].AttackTicks);
        Assert.Equal(0, state.Fighters[1].AttackTicks);
    }

    [Fact]
    public void SeveralAttackersSumDamageAndTheLowestIndexLaunches()
    {
        var state = Placed(-50, 0, 50);
        Run(state, 3, Attack, Idle, Attack);
        Assert.Equal(20, state.Fighters[1].Damage);
        Assert.Equal(new FixVec2(F(8), F(9)), state.Fighters[1].Vel);
    }

    [Fact]
    public void CrossingBoundaryRespawns()
    {
        var state = MatchState.Create(2, 1);
        ref BoxFighter fighter = ref state.Fighters[0];
        fighter.Pos = At(901);
        fighter.Damage = 50;
        fighter.HitstunTicks = 5;
        fighter.AttackTicks = 4;
        fighter.HitMask = 2;
        Run(state, 1, Idle, Idle);
        Assert.Equal(1, fighter.Falls);
        Assert.Equal(0, fighter.Damage);
        Assert.Equal(At(-300), fighter.Pos);
        Assert.Equal(At(0), fighter.Vel);
        Assert.Equal(0, fighter.HitstunTicks);
        Assert.Equal(0, fighter.AttackTicks);
        Assert.Equal(0, fighter.HitMask);
    }

    [Fact]
    public void GonePlayerIsRemovedForGood()
    {
        var state = MatchState.Create(2, 1);
        Run(state, 1, Gone, Idle);
        var position = state.Fighters[0].Pos;
        Run(state, 10, Right, Idle);
        Assert.False(state.Fighters[0].Active);
        Assert.Equal(position, state.Fighters[0].Pos);
    }

    [Fact]
    public void LeftAndRightAreExactMirrors()
    {
        var random = new Random(1234);
        var state = Placed(-40, 20);
        var mirror = Placed(-20, 40);
        int hits = 0;
        for (int tick = 0; tick < 3600; tick++)
        {
            var inputs = new InputFrame[2];
            for (int i = 0; i < 2; i++)
            {
                int toward = state.Fighters[1 - i].Pos.X > state.Fighters[i].Pos.X ? 1 : -1;
                inputs[i] = new InputFrame((sbyte)(toward * random.Next(1, 101)), 0, (Buttons)random.Next(0, 4));
            }
            var mirrored = new[]
            {
                inputs[1] with { StickX = (sbyte)-inputs[1].StickX },
                inputs[0] with { StickX = (sbyte)-inputs[0].StickX },
            };

            int before = state.Fighters[0].Damage + state.Fighters[1].Damage;
            Simulation.Step(state, inputs);
            Simulation.Step(mirror, mirrored);
            if (state.Fighters[0].Damage + state.Fighters[1].Damage > before) hits++;

            for (int i = 0; i < 2; i++)
            {
                BoxFighter a = state.Fighters[i], b = mirror.Fighters[1 - i];
                Assert.Equal(new FixVec2(-a.Pos.X, a.Pos.Y), b.Pos);
                Assert.Equal(new FixVec2(-a.Vel.X, a.Vel.Y), b.Vel);
                Assert.Equal(a.Damage, b.Damage);
                Assert.Equal(a.Falls, b.Falls);
            }
        }
        Assert.True(hits > 10, $"only {hits} hits");
    }

    [Theory, InlineData(1), InlineData(4), InlineData(8)]
    public void SameInputsGiveSameChecksum(int players)
    {
        var random = new Random(1234);
        var first = MatchState.Create(players, 7);
        var second = MatchState.Create(players, 7);
        for (int tick = 0; tick < 3600; tick++)
        {
            var inputs = RandomInputs(random, players);
            Simulation.Step(first, inputs);
            Simulation.Step(second, inputs);
            Assert.Equal(first.Checksum(), second.Checksum());
        }
    }

    [Fact]
    public void CopyRestoresExactly()
    {
        var random = new Random(1234);
        var state = MatchState.Create(4, 7);
        for (int tick = 0; tick < 100; tick++) Simulation.Step(state, RandomInputs(random, 4));
        var saved = MatchState.Create(1, 0);
        saved.CopyFrom(state);
        Assert.Equal(state.Checksum(), saved.Checksum());

        var inputs = Enumerable.Range(0, 30).Select(_ => RandomInputs(random, 4)).ToArray();
        foreach (var frame in inputs) Simulation.Step(state, frame);
        ulong expected = state.Checksum();
        Assert.NotEqual(expected, saved.Checksum());

        state.CopyFrom(saved);
        foreach (var frame in inputs) Simulation.Step(state, frame);
        Assert.Equal(expected, state.Checksum());
    }

    private delegate void Change(ref BoxFighter fighter);

    [Fact]
    public void ChecksumSeesEveryField()
    {
        Change[] changes =
        {
            (ref BoxFighter f) => f.Pos = f.Pos with { X = f.Pos.X + Fix.FromRaw(1) },
            (ref BoxFighter f) => f.Pos = f.Pos with { Y = f.Pos.Y + Fix.FromRaw(1) },
            (ref BoxFighter f) => f.Vel = f.Vel with { X = f.Vel.X + Fix.FromRaw(1) },
            (ref BoxFighter f) => f.Vel = f.Vel with { Y = f.Vel.Y + Fix.FromRaw(1) },
            (ref BoxFighter f) => f.Facing++,
            (ref BoxFighter f) => f.Active = !f.Active,
            (ref BoxFighter f) => f.Grounded = !f.Grounded,
            (ref BoxFighter f) => f.JumpHeld = !f.JumpHeld,
            (ref BoxFighter f) => f.AttackHeld = !f.AttackHeld,
            (ref BoxFighter f) => f.AttackTicks++,
            (ref BoxFighter f) => f.HitstunTicks++,
            (ref BoxFighter f) => f.Damage++,
            (ref BoxFighter f) => f.Falls++,
            (ref BoxFighter f) => f.HitMask++,
            (ref BoxFighter f) => f.FreezeTicks++,
            (ref BoxFighter f) => f.SwingTick++,
            (ref BoxFighter f) => f.HitTick++,
            (ref BoxFighter f) => f.HitBy++,
            (ref BoxFighter f) => f.JumpTick++,
            (ref BoxFighter f) => f.LandTick++,
            (ref BoxFighter f) => f.FallTick++,
        };
        // Pos and Vel have two entries each.
        Assert.Equal(typeof(BoxFighter).GetFields().Length + 2, changes.Length);

        var original = MatchState.Create(2, 1);
        var changed = MatchState.Create(2, 1);
        for (int slot = 0; slot < 8; slot++)
            foreach (var change in changes)
            {
                changed.CopyFrom(original);
                change(ref changed.Fighters[slot]);
                Assert.NotEqual(original.Checksum(), changed.Checksum());
            }

        foreach (Action<MatchState> change in new Action<MatchState>[] { s => s.Tick++, s => s.Rng++, s => s.PlayerCount++ })
        {
            changed.CopyFrom(original);
            change(changed);
            Assert.NotEqual(original.Checksum(), changed.Checksum());
        }
    }

    [Fact]
    public void SimulationSourceAvoidsNonDeterministicTypes()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "BlanketTimeSmash.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);

        var files = Directory.GetFiles(Path.Combine(directory.FullName, "src", "Bts.Sim"), "*.cs");
        Assert.NotEmpty(files);
        var banned = new Regex(@"\b(float|double|decimal|DateTime|Dictionary|HashSet)\b");
        Assert.All(files, file => Assert.DoesNotMatch(banned, File.ReadAllText(file)));
    }
}
