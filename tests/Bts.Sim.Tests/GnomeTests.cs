using Bts.Game;

namespace Bts.Sim.Tests;

/// <summary>What sets the Dank Gnome apart: a ball that comes back, a dash that snaps back, and a spell that gives a hit back.</summary>
public class GnomeTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Attack = new(0, 0, Buttons.Attack);
    private static readonly InputFrame Ball = new(0, 0, Buttons.Special);
    private static readonly InputFrame Dagger = new(100, 0, Buttons.Special);
    private static readonly InputFrame Vengeance = new(0, -100, Buttons.Special);

    private MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Gnome]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Gnome);

    private static ShotData BallData => Data(MoveId.NeutralSpecial).Shot!;

    private static Counter Counter => Data(MoveId.DownSpecial).Counter!;

    private bool IsBallOut => _state.Shots.Any(shot => shot.Move != MoveId.None);

    private static int GivenBack(int damage) => Math.Max(1, damage * Counter.Percent / 100);

    private void Place(int mine, int others, int height = 0)
    {
        Put(ref Me, mine, height, 1);
        Put(ref Other, others, 0, -1);
    }

    private static void Put(ref BoxFighter fighter, int x, int height, int facing)
    {
        fighter.Pos = new FixVec2(F(x), F(height));
        fighter.Vel = default;
        fighter.Facing = (sbyte)facing;
        fighter.Grounded = height == 0;
        Movement.SetMotion(ref fighter, height == 0 ? Motion.Stand : Motion.Air);
    }

    private void Run(int ticks, InputFrame mine, InputFrame others = default)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [mine, others]);
    }

    private void ThrowBall()
    {
        Run(1, Ball);
        for (int i = 0; i < 30 && !IsBallOut; i++) Run(1, Idle);
        Assert.True(IsBallOut);
    }

    [Fact]
    public void TheBallComesBackAndIsCaught()
    {
        Place(-200, 400);
        ThrowBall();
        Fix furthest = default;
        int ticks = 0;
        for (; ticks < BallData.Life && IsBallOut; ticks++)
        {
            Run(1, Idle);
            foreach (Shot shot in _state.Shots) furthest = Fix.Max(furthest, shot.Pos.X - Me.Pos.X);
        }
        Assert.True(furthest > F(200), $"{furthest}");
        Assert.InRange(ticks, BallData.Return, BallData.Life - 20);
        Assert.Equal(0, Me.Damage);
    }

    [Fact]
    public void TheBallHitsOnBothWays()
    {
        Place(-200, -50);
        ThrowBall();
        var sides = new List<int>();
        for (int i = 0; i < 90; i++)
        {
            Run(1, Idle);
            if (Other.HitTick == _state.Tick - 1) sides.Add(Other.Vel.X > default(Fix) ? 1 : -1);
            // Kept in its way, so that only the ball decides.
            if (Other.FreezeTicks == 0) Put(ref Other, -50, 0, -1);
            Other.HitstunTicks = 0;
        }
        Assert.Equal([1, -1], sides);
        Assert.Equal(2 * BallData.Damage, Other.Damage);
    }

    [Fact]
    public void AShieldDoesNotStopTheBall()
    {
        Place(-200, -50);
        Run(1, Ball, new InputFrame(0, 0, Buttons.Shield));
        int blocks = 0;
        for (int i = 0; i < 90; i++)
        {
            Run(1, Idle, new InputFrame(0, 0, Buttons.Shield));
            if (Other.BlockTick == _state.Tick - 1) blocks++;
        }
        Assert.Equal((2, 0), (blocks, Other.Damage));
    }

    [Fact]
    public void TheBallFindsHimWhereverHeIsByThen()
    {
        Place(-200, 400);
        ThrowBall();
        Run(5, Idle);
        for (int i = 0; i < 100 && IsBallOut; i++)
        {
            Put(ref Me, 100, 180, 1);
            Run(1, Idle);
        }
        Assert.False(IsBallOut);
        Assert.True(Me.Pos.Y > F(150));
    }

    [Theory, InlineData(3), InlineData(40)]
    public void TheBallIsGoneWhenItsOwnerFalls(int after)
    {
        Place(-400, 400);
        ThrowBall();
        Run(after - 2, Idle);
        Assert.True(IsBallOut);
        Me.Pos = Me.Pos with { Y = F(BoxRules.BoundaryBottom - 1) };
        Run(1, Idle);
        Assert.Equal((1, false), (Me.Falls, IsBallOut));
    }

    [Theory]
    [InlineData(FighterKind.John), InlineData(FighterKind.Meatball), InlineData(FighterKind.Anne)]
    [InlineData(FighterKind.Moss), InlineData(FighterKind.Drill), InlineData(FighterKind.Gnome)]
    public void TheDaggerStabsTwiceAndSnapsBack(FighterKind kind)
    {
        foreach (int distance in new[] { 45, 70, 100 })
        {
            _state = MatchState.Create(2, 1, default, [FighterKind.Gnome, kind]);
            Place(-200, -200 + distance);
            Run(1, Dagger);
            Fix furthest = default;
            for (int i = 0; i < 80; i++)
            {
                Run(1, Idle);
                furthest = Fix.Max(furthest, Me.Pos.X - F(-200));
            }
            Assert.True(furthest > F(100));
            Assert.Equal(Data(MoveId.SideSpecial).Hits.Sum(hit => hit.Damage), Other.Damage);
            Assert.Equal((F(-200), default(Fix), true), (Me.Pos.X, Me.Pos.Y, Me.Grounded));
        }
    }

    [Fact]
    public void HeIsOpenWhereHeStarted()
    {
        Place(-200, 400);
        Run(1, Dagger);
        for (int i = 0; i < 50 && Me.AttackTicks < Data(MoveId.SideSpecial).Recall!.At; i++) Run(1, Idle);
        Run(15, Idle);
        Assert.Equal((MoveId.SideSpecial, F(-200)), (Me.Move, Me.Pos.X));
    }

    /// <summary>On the ground he stops at the edge, like everyone who rushes.</summary>
    [Theory, InlineData(0), InlineData(60)]
    public void HeSnapsBackFromTheEdgeAndFromBeyondIt(int height)
    {
        int edge = _state.Stage.FloorHalfWidth;
        Place(edge - 20, -300, height);
        Run(1, Dagger);
        Fix start = Me.Pos.Y;
        bool wasOutside = false;
        for (int i = 0; i < 50 && Me.AttackTicks < Data(MoveId.SideSpecial).Recall!.At; i++)
        {
            Run(1, new InputFrame(-100, 0, Buttons.None));
            wasOutside |= Me.Pos.X > F(edge);
            Assert.False(Movement.IsOnLedge(Me));
        }
        Assert.Equal(height > 0, wasOutside);
        Assert.True(Fix.Abs(Me.Pos.X - F(edge - 20)) <= F(1));
        Assert.True(Fix.Abs(Me.Pos.Y - start) <= F(2));
        Assert.Equal(height == 0, Me.Grounded);
        Run(60, Idle);
        Assert.Equal((0, true, MoveId.None), (Me.Falls, Me.Grounded, Me.Move));
    }

    [Fact]
    public void AHitOnTheWayKeepsHimFromSnappingBack()
    {
        Place(-200, 400);
        Run(12, Dagger);
        Combat.Launch(ref Me, F(10), 60, 1);
        Combat.Stun(ref Me);
        Run(40, Idle);
        Assert.True(Me.Pos.X > F(-150));
    }

    private static int JabDamage => Moves.Get(MoveId.Jab).Hits[0].Damage;

    /// <summary>Casts it with nobody near, and waits until he can move again.</summary>
    private void Cast()
    {
        Place(0, 400);
        Run(1, Vengeance);
        Run(Data(MoveId.DownSpecial).Ticks, Idle);
        Assert.Equal((MoveId.None, true), (Me.Move, Me.CounterTicks > 0));
    }

    private void GetJabbed()
    {
        Me.HitstunTicks = Other.HitstunTicks = Me.FreezeTicks = Other.FreezeTicks = 0;
        Place(0, 45);
        Run(1, Idle, Attack);
        int before = Me.HitTick;
        for (int i = 0; i < 10 && Me.HitTick == before; i++) Run(1, Idle);
        Assert.NotEqual(before, Me.HitTick);
    }

    [Fact]
    public void VengeanceGivesTheNextHitBack()
    {
        Cast();
        GetJabbed();
        Assert.Equal((JabDamage, GivenBack(JabDamage)), (Me.Damage, Other.Damage));
        Assert.Equal((_state.Tick - 1, 0, Other.Damage), (Me.AnswerTick, Other.HitBy, Other.HitDamage));
        Assert.True(Other.Vel.X > default(Fix) && Me.Vel.X < default(Fix));

        int answered = Me.AnswerTick;
        GetJabbed();
        Assert.Equal((2 * JabDamage, GivenBack(JabDamage)), (Me.Damage, Other.Damage)); // Only the next one.
        Assert.Equal((0, answered), (Me.CounterTicks, Me.AnswerTick));
    }

    [Fact]
    public void HeCanFightWhileItWaits()
    {
        Cast();
        Place(0, 45);
        Run(1, Attack);
        Run(10, Idle);
        Assert.True(Other.Damage > 0);
        Assert.Equal((0, true), (Me.Damage, Me.CounterTicks > 0));
    }

    [Fact]
    public void ItWearsOff()
    {
        Place(0, 400);
        Run(1, Vengeance);
        for (int i = 0; i < 60 && Me.CounterTicks == 0; i++) Run(1, Idle);
        Run(Counter.Lasts - 1, Idle);
        Assert.Equal(1, Me.CounterTicks);
        Run(1, Idle);
        GetJabbed();
        Assert.Equal((JabDamage, 0, BoxRules.Never), (Me.Damage, Other.Damage, Me.AnswerTick));
    }

    [Fact]
    public void ItCannotBeCastAgainTooSoon()
    {
        Cast();
        GetJabbed();
        Me.HitstunTicks = Me.FreezeTicks = Other.FreezeTicks = 0;
        Place(0, 400);
        Run(1, Idle);
        Run(1, Vengeance);
        Assert.Equal(MoveId.DownSpecial, Me.Move);
        Run(60, Idle);
        Assert.Equal(0, Me.CounterTicks);
        Run(Me.RepackTicks, Idle);
        Run(1, Vengeance);
        Run(60, Idle);
        Assert.True(Me.CounterTicks > 0);
    }

    [Fact]
    public void AHitWhileHeCastsStopsTheSpell()
    {
        Place(0, 45);
        Run(8, Vengeance);
        Run(1, Idle, Attack);
        Run(60, Idle);
        Assert.Equal((JabDamage, 0), (Me.Damage, Other.Damage));
        Assert.Equal((0, 0), (Me.CounterTicks, Me.RepackTicks)); // So he can try again at once.
    }

    [Fact]
    public void VengeanceReachesWhoeverThrewSomething()
    {
        Cast();
        Place(-100, 50);
        Run(1, Idle, Ball); // John's pillow.
        for (int i = 0; i < 60 && Me.Damage == 0; i++) Run(1, Idle);
        int thrown = Moves.Get(MoveId.NeutralSpecial).Shot!.Damage;
        Assert.Equal((thrown, GivenBack(thrown)), (Me.Damage, Other.Damage));
    }

    [Fact]
    public void AShieldKeepsTheSpell()
    {
        Cast();
        Place(0, 45);
        var shield = new InputFrame(0, 0, Buttons.Shield);
        Run(5, shield);
        Run(1, shield, Attack);
        Run(12, shield);
        Assert.Equal((0, 0), (Me.Damage, Other.Damage));
        Assert.True(Me.BlockTick != BoxRules.Never && Me.CounterTicks > 0);
    }

    [Fact]
    public void ThrowsDoNotSetItOff()
    {
        Cast();
        Place(0, 35);
        Run(1, Idle, new InputFrame(0, 0, Buttons.Grab));
        for (int i = 0; i < 15 && Me.Motion != Motion.Held; i++) Run(1, Idle);
        Assert.Equal(Motion.Held, Me.Motion);
        Run(3, Idle);
        for (int i = 0; i < 40 && Me.Damage == 0; i++) Run(1, Idle, new InputFrame(-100, 0, Buttons.None));
        Assert.True(Me.Damage > 0 && Me.CounterTicks > 0);
        Assert.Equal(0, Other.Damage);
    }

    [Fact]
    public void ALostLifeLosesTheSpell()
    {
        Cast();
        Me.Pos = Me.Pos with { Y = F(BoxRules.BoundaryBottom - 1) };
        Run(1, Idle);
        Assert.Equal((1, 0, 0), (Me.Falls, Me.CounterTicks, Me.RepackTicks));
    }

    [Fact]
    public void EveryoneWhoHitsAtOnceGetsTheirOwnBack()
    {
        _state = MatchState.Create(3, 1, default, [FighterKind.Gnome]);
        Put(ref _state.Fighters[0], 0, 0, 1);
        Put(ref _state.Fighters[1], 45, 0, -1);
        Put(ref _state.Fighters[2], -45, 0, 1);
        Me.CounterTicks = 100;
        for (int i = 0; i < 12; i++) Simulation.Step(_state, [Idle, i == 0 ? Attack : Idle, i == 0 ? Attack : Idle]);
        int back = GivenBack(JabDamage);
        Assert.Equal((2 * JabDamage, back, back), (Me.Damage, _state.Fighters[1].Damage, _state.Fighters[2].Damage));
        Assert.True(_state.Fighters[1].Vel.X > default(Fix) && _state.Fighters[2].Vel.X < default(Fix));
    }

    /// <summary>A ball between two of them who both cast it must not go back and forth for ever.</summary>
    [Fact]
    public void WhatWasGivenBackCannotBeGivenBack()
    {
        _state = MatchState.Create(2, 1, default, [FighterKind.Gnome, FighterKind.Gnome]);
        Place(-150, 50);
        ThrowBall();
        Me.CounterTicks = Other.CounterTicks = 200;
        for (int i = 0; i < 60 && Me.Damage == 0; i++) Run(1, Idle);
        Assert.Equal((GivenBack(BallData.Damage), BallData.Damage), (Me.Damage, Other.Damage));
        Assert.True(Me.CounterTicks > 0);
        Assert.Equal(0, Other.CounterTicks);
    }

    [Fact]
    public void HeIsTheLightestAndTheWhipIsHisLongestPoke()
    {
        Assert.All(
            Enum.GetValues<FighterKind>().Where(kind => kind != FighterKind.Gnome),
            kind => Assert.True(Bodies.Get(kind).Weight > Bodies.Get(FighterKind.Gnome).Weight));
        int whip = Reach(MoveId.ForwardTilt);
        foreach (MoveId id in new[] { MoveId.Jab, MoveId.DownTilt, MoveId.NeutralAir, MoveId.ForwardAir })
            Assert.True(Reach(id) < whip);

        static int Reach(MoveId id) => Data(id).Hits.Max(hit => hit.X + hit.Width);
    }

    /// <summary>A keyboard has no easy way to do a forward tilt, so he whips out of a run as well.</summary>
    [Fact]
    public void HeWhipsOutOfARun()
    {
        Place(-200, 40);
        var run = new InputFrame(100, 0, Buttons.None);
        Run(12, run);
        Run(1, run with { Buttons = Buttons.Attack });
        Assert.Equal(MoveId.DashAttack, Me.Move);
        for (int i = 0; i < 30 && Other.Damage == 0; i++) Run(1, Idle);
        Assert.Equal(Data(MoveId.ForwardTilt).Hits[0].Damage, Other.Damage);
        Assert.Equal(Data(MoveId.ForwardTilt).Hits[0], Data(MoveId.DashAttack).Hits[0]);
        Assert.True(Other.Pos.X - Me.Pos.X > F(50)); // From further away than his arms reach.
    }

    [Fact]
    public void ABotGetsHimBack()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.Gnome]);
            ref BoxFighter gnome = ref state.Fighters[0];
            Put(ref gnome, -560, 40, 1);
            var bot = new BotInput(seed);
            for (int i = 0; i < 400 && !gnome.Grounded && gnome.Falls == 0; i++) Simulation.Step(state, [bot.Next(gnome, state.Stage), Idle]);
            Assert.Equal(0, gnome.Falls);
        }
    }

    [Theory]
    [InlineData("""{ "ticks": 9, "recall": { "at": 3 } }""", "it needs")]
    [InlineData("""{ "ticks": 9, "counter": { "at": 2, "lasts": 50, "cooldown": 40, "percent": 1, "angle": 1, "knockback": 1, "growth": 1 } }""", "cooldown has to be")]
    [InlineData("""{ "ticks": 9, "shot": { "at": 1, "x": 0, "y": 0, "speed": 1, "up": 0, "gravity": 0, "width": 1, "height": 1, "life": 9, "damage": 1, "angle": 1, "knockback": 1, "growth": 1, "return": 3, "bounce": 2 } }""", "what returns cannot")]
    public void MistakesInTheDataAreFound(string move, string message)
    {
        string json = $$"""{ "downSpecial": {{move}} }""";
        Assert.Contains(message, Assert.Throws<FormatException>(() => Moves.Parse(json, "test.json", Moves.Base)).Message);
    }
}
