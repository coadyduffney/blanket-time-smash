using System.Text.RegularExpressions;

namespace Bts.Sim.Tests;

public class SimulationTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Right = new(100, 0, Buttons.None);
    private static readonly InputFrame Jump = new(0, 0, Buttons.Jump);
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);
    private static readonly InputFrame Gone = new(0, 0, Buttons.Gone);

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
                (Buttons)random.Next(0, 64));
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
    public void TicksOfEventsAreRecorded()
    {
        var state = Placed(-30, 30);
        Assert.All(state.Fighters, f => Assert.Equal(
            (-1, -1, -1, -1, -1), (f.SwingTick, f.HitTick, f.JumpTick, f.LandTick, f.FallTick)));

        Run(state, 3, Attack, Idle);
        Assert.Equal(0, state.Fighters[0].SwingTick);
        Assert.Equal(-1, state.Fighters[0].HitTick);
        Assert.Equal(2, state.Fighters[1].HitTick);
        Assert.Equal(0, state.Fighters[1].HitBy);

        while (!state.Fighters[1].Grounded) Run(state, 1, Idle, Idle);
        Assert.Equal(state.Tick - 1, state.Fighters[1].LandTick);

        state.Fighters[1].Pos = At(901);
        Run(state, 1, Idle, Idle);
        Assert.Equal(state.Tick - 1, state.Fighters[1].FallTick);
    }

    [Fact]
    public void CrossingBoundaryBringsFightersBackAboveTheStage()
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
        Assert.Equal(At(-150, state.Stage.ReturnHeight), fighter.Pos);
        Assert.Equal(Motion.Return, fighter.Motion);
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
        for (int tick = 0; tick < 14_400; tick++)
        {
            var inputs = new InputFrame[2];
            for (int i = 0; i < 2; i++)
            {
                int toward = state.Fighters[1 - i].Pos.X > state.Fighters[i].Pos.X ? 1 : -1;
                inputs[i] = new InputFrame((sbyte)(toward * random.Next(1, 101)), 0, (Buttons)random.Next(0, 64));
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
            (ref BoxFighter f) => f.ShieldHeld = !f.ShieldHeld,
            (ref BoxFighter f) => f.JumpBuffer++,
            (ref BoxFighter f) => f.AttackBuffer++,
            (ref BoxFighter f) => f.ShieldBuffer++,
            (ref BoxFighter f) => f.TiltX++,
            (ref BoxFighter f) => f.TiltY++,
            (ref BoxFighter f) => f.AirSide++,
            (ref BoxFighter f) => f.Motion++,
            (ref BoxFighter f) => f.MotionTicks++,
            (ref BoxFighter f) => f.AirJumpsUsed++,
            (ref BoxFighter f) => f.FastFalling = !f.FastFalling,
            (ref BoxFighter f) => f.LedgeCooldown++,
            (ref BoxFighter f) => f.LedgeGrabs++,
            (ref BoxFighter f) => f.AirJumpTick++,
            (ref BoxFighter f) => f.DashTick++,
            (ref BoxFighter f) => f.DodgeTick++,
            (ref BoxFighter f) => f.LedgeTick++,
            (ref BoxFighter f) => f.SmashHeld = !f.SmashHeld,
            (ref BoxFighter f) => f.SmashBuffer++,
            (ref BoxFighter f) => f.Move++,
            (ref BoxFighter f) => f.ChargeTicks++,
            (ref BoxFighter f) => f.LandingLag++,
            (ref BoxFighter f) => f.HitPower++,
            (ref BoxFighter f) => f.ShieldHealth++,
            (ref BoxFighter f) => f.ShieldStun++,
            (ref BoxFighter f) => f.BlockTick++,
            (ref BoxFighter f) => f.BlockBy++,
            (ref BoxFighter f) => f.BreakTick++,
            (ref BoxFighter f) => f.GrabHeld = !f.GrabHeld,
            (ref BoxFighter f) => f.GrabBuffer++,
            (ref BoxFighter f) => f.Partner++,
            (ref BoxFighter f) => f.HeldTicks++,
            (ref BoxFighter f) => f.GrabTick++,
            (ref BoxFighter f) => f.OutTick++,
            (ref BoxFighter f) => f.SafeTicks++,
            (ref BoxFighter f) => f.SpecialHeld = !f.SpecialHeld,
            (ref BoxFighter f) => f.SpecialBuffer++,
            (ref BoxFighter f) => f.AirSpecials++,
            (ref BoxFighter f) => f.BurstTick++,
            (ref BoxFighter f) => f.Kind++, (ref BoxFighter f) => f.RepackTicks++, (ref BoxFighter f) => f.CounterTicks++, (ref BoxFighter f) => f.Bonus++,
            (ref BoxFighter f) => f.BoostTicks++,
            (ref BoxFighter f) => f.ShieldAge++, (ref BoxFighter f) => f.CancelTick++,
            (ref BoxFighter f) => f.TechTicks++, (ref BoxFighter f) => f.TechLockout++,
            (ref BoxFighter f) => f.TechTick++, (ref BoxFighter f) => f.DownTick++,
            (ref BoxFighter f) => f.MustGetUp = !f.MustGetUp,
            (ref BoxFighter f) => f.VineAt = new FixVec2(Fix.FromRaw(1), default),
            (ref BoxFighter f) => f.VineAt = new FixVec2(default, Fix.FromRaw(1)),
            (ref BoxFighter f) => f.RecallAt = new FixVec2(Fix.FromRaw(1), default),
            (ref BoxFighter f) => f.RecallAt = new FixVec2(default, Fix.FromRaw(1)),
            (ref BoxFighter f) => f.RecallsToGround = !f.RecallsToGround,
            (ref BoxFighter f) => f.HitDamage++, (ref BoxFighter f) => f.AnswerTick++,
        };
        // Pos, Vel, VineAt and RecallAt have two entries each.
        Assert.Equal(typeof(BoxFighter).GetFields().Length + 4, changes.Length);

        var original = MatchState.Create(2, 1);
        var changed = MatchState.Create(2, 1);
        for (int slot = 0; slot < 8; slot++)
            foreach (var change in changes)
            {
                changed.CopyFrom(original);
                change(ref changed.Fighters[slot]);
                Assert.NotEqual(original.Checksum(), changed.Checksum());
            }

        var one = Fix.FromInt(1);
        Action<MatchState>[] others =
        [
            s => s.Shots[15].Move++, s => s.Shots[0].Pos += new FixVec2(one, default), s => s.Shots[3].Pos += new FixVec2(default, one),
            s => s.Shots[1].Vel += new FixVec2(one, default), s => s.Shots[1].Vel += new FixVec2(default, one), s => s.Shots[1].Facing++,
            s => s.Shots[1].Ticks++, s => s.Shots[1].HitMask++, s => s.Shots[1].Kind++, s => s.Shots[1].Spilled = true,
            s => s.Tick++, s => s.Rng++, s => s.PlayerCount++, s => s.EndTick++,
            s => s.Rules = s.Rules with { Lives = 9 }, s => s.Rules = s.Rules with { Ticks = 9 }, s => s.StageId++,
        ];
        foreach (Action<MatchState> change in others)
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
