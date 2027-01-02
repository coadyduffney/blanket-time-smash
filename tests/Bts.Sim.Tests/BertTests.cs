using Bts.Game;

namespace Bts.Sim.Tests;

/// <summary>What sets Bert BaldBeard apart: a guard that gives Rage, a slam that spends it, and a charge that stops.</summary>
public class BertTests
{
    private static readonly InputFrame Idle = InputFrame.Neutral;
    private static readonly InputFrame Jab = new(0, 0, Buttons.Attack);
    private static readonly InputFrame ShieldSlam = new(0, 0, Buttons.Special);
    private static readonly InputFrame ChargeAhead = new(100, 0, Buttons.Special);
    private static readonly InputFrame ShieldBlock = new(0, -100, Buttons.Special);

    private MatchState _state = MatchState.Create(2, 1, default, [FighterKind.Bert]);

    private ref BoxFighter Me => ref _state.Fighters[0];
    private ref BoxFighter Other => ref _state.Fighters[1];

    private static Fix F(int value) => Fix.FromInt(value);

    private static Move Data(MoveId id) => Moves.Get(id, FighterKind.Bert);

    private static Guard Guard => Data(MoveId.DownSpecial).Guard!;

    private static readonly int SlamDamage = Data(MoveId.NeutralSpecial).Hits[0].Damage;

    /// <summary>They face each other, on the floor.</summary>
    private void Place(int mine, int others)
    {
        Me.Pos = new FixVec2(F(mine), default);
        Me.Facing = 1;
        Other.Pos = new FixVec2(F(others), default);
        Other.Facing = -1;
    }

    private void Run(int ticks, InputFrame mine, InputFrame others = default)
    {
        for (int i = 0; i < ticks; i++) Simulation.Step(_state, [mine, others]);
    }

    /// <summary>A Shield Slam from close by. Says how fast it launched.</summary>
    private int Slam()
    {
        Run(1, ShieldSlam);
        for (int i = 0; i < 30 && Other.Damage == 0; i++) Run(1, Idle);
        return Other.HitPower;
    }

    [Fact]
    public void ABlockedHitDoesNothingButGiveRage()
    {
        Place(0, 40);
        Run(1, ShieldBlock);
        Run(Guard.From + 2, Idle);
        Run(1, Idle, Jab);
        for (int i = 0; i < 10 && Me.Bonus == 0; i++) Run(1, Idle);

        Assert.Equal((0, 0, Guard.Bonus), (Me.Damage, Me.HitstunTicks, Me.Bonus));
        Assert.Equal((_state.Tick - 1, (sbyte)1, BoxRules.ShieldMax), (Me.BlockTick, Me.BlockBy, Me.ShieldHealth));
        Assert.Equal((F(0), Guard.Done), (Me.Pos.X, Me.AttackTicks));
        Assert.True(Me.FreezeTicks > 0 && Me.FreezeTicks == Other.FreezeTicks);
        Run(30, Idle);
        Assert.Equal((0, Guard.Bonus), (Me.AttackTicks, Me.Bonus));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void AHitBeforeOrAfterTheGuardLands(int early)
    {
        Place(0, 40);
        Run(1, ShieldBlock);
        Me.AttackTicks = early == 1 ? Guard.From - 2 : Guard.To + 1;
        Other.Move = MoveId.Jab;
        Other.AttackTicks = Moves.Get(MoveId.Jab).Hits[0].From - 1;
        Run(1, Idle);
        Assert.Equal((Moves.Get(MoveId.Jab).Hits[0].Damage, 0), (Me.Damage, Me.Bonus));
    }

    [Fact]
    public void WithoutAHitThereIsNoRage()
    {
        Place(0, 300);
        Run(1, ShieldBlock);
        Run(Data(MoveId.DownSpecial).Ticks - 2, Idle);
        Assert.NotEqual(0, Me.AttackTicks);
        Run(3, Idle);
        Assert.Equal((0, 0), (Me.AttackTicks, Me.Bonus));
    }

    /// <summary>The drill would otherwise hit him right after the first block.</summary>
    [Fact]
    public void EveryHitOfADrillIsBlocked()
    {
        _state = MatchState.Create(2, 1, default, [FighterKind.Bert, FighterKind.Drill]);
        Place(0, 45);
        int first = Moves.Get(MoveId.SideSpecial, FighterKind.Drill).Hits[0].From;
        Run(1, Idle, new InputFrame(-100, 0, Buttons.Special));
        Run(first - Guard.From - 4, Idle);
        Run(1, ShieldBlock);
        int blocks = 0;
        for (int i = 0; i < 70; i++)
        {
            Run(1, Idle);
            if (Me.BlockTick == _state.Tick - 1) blocks++;
        }
        Assert.True(blocks > 1, $"{blocks}");
        Assert.Equal((0, Guard.Bonus), (Me.Damage, Me.Bonus));
    }

    [Fact]
    public void AThrownPillowIsBlockedAndGone()
    {
        Place(0, 90);
        Run(1, Idle, new InputFrame(0, 0, Buttons.Special));
        Run(Moves.Get(MoveId.NeutralSpecial).Shot!.At - 4, Idle);
        Run(1, ShieldBlock);
        Run(25, Idle);
        Assert.Equal((0, Guard.Bonus), (Me.Damage, Me.Bonus));
        Assert.All(_state.Shots, shot => Assert.Equal(MoveId.None, shot.Move));
    }

    [Fact]
    public void AnAlarmClockIsBlocked()
    {
        // Once without a guard, to see when it goes off.
        int boom = Clock(-1);
        Assert.True(Me.Damage > 0);
        _state = MatchState.Create(2, 1, default, [FighterKind.Bert]);
        Clock(boom - Guard.From - 8);
        Assert.Equal((0, Guard.Bonus), (Me.Damage, Me.Bonus));

        int Clock(int blockAt)
        {
            Place(0, 50);
            Run(1, Idle, new InputFrame(0, -100, Buttons.Special));
            int ticks = 0;
            while (ticks < 250 && Me.Damage == 0 && Me.Bonus == 0) Run(1, ticks++ == blockAt ? ShieldBlock : Idle);
            return ticks;
        }
    }

    [Fact]
    public void AGrabGetsPastTheGuard()
    {
        Place(0, 40);
        Run(1, ShieldBlock);
        Run(Guard.From, Idle);
        Run(1, Idle, new InputFrame(0, 0, Buttons.Grab));
        Run(12, Idle);
        Assert.Equal((Motion.Held, 0), (Me.Motion, Me.Bonus));
    }

    [Fact]
    public void BurningCoffeeGetsPastTheGuard()
    {
        _state = MatchState.Create(2, 1, default, [FighterKind.Bert, FighterKind.Anne]);
        Place(0, 300);
        Run(1, ShieldBlock);
        Run(Guard.From, Idle);
        _state.Shots[Shots.PerPlayer] = new Shot { Kind = FighterKind.Anne, Move = MoveId.NeutralSpecial, Spilled = true, Facing = 1 };
        Run(3, Idle);
        Assert.True(Me.Damage > 0);
        Assert.Equal(0, Me.Bonus);
    }

    [Fact]
    public void WhatVengeanceGivesBackDoesNotBreakTheRules()
    {
        _state = MatchState.Create(2, 1, default, [FighterKind.Bert, FighterKind.Gnome]);
        Place(0, 40);
        Other.CounterTicks = 200;
        Run(1, ShieldBlock);
        Run(Guard.From, Idle);
        Run(1, Idle, Jab); // A blocked hit of the gnome's own does not set off his spell.
        Run(10, Idle);
        Assert.Equal((0, Guard.Bonus), (Me.Damage, Me.Bonus));
        Assert.True(Other.CounterTicks > 0);
    }

    [Fact]
    public void RageMakesOnlyTheNextSlamStronger()
    {
        Place(0, 45);
        int usual = Slam();
        Assert.Equal(SlamDamage, Other.Damage);

        _state = MatchState.Create(2, 1, default, [FighterKind.Bert]);
        Place(0, 45);
        Me.Bonus = Guard.Bonus;
        int strong = Slam();
        Assert.Equal(SlamDamage * (100 + Guard.Bonus) / 100, Other.Damage);
        Assert.True(strong >= usual + 4, $"{strong} against {usual}");
        Run(60, Idle);
        Assert.Equal(0, Me.Bonus);
    }

    [Fact]
    public void AMissUsesItUpButASmashDoesNot()
    {
        Place(0, 60);
        Me.Bonus = Guard.Bonus;
        Run(1, new InputFrame(0, 0, Buttons.Smash));
        Run(Data(MoveId.ForwardSmash).Ticks + 20, Idle);
        Assert.Equal((Data(MoveId.ForwardSmash).Hits[0].Damage, Guard.Bonus), (Other.Damage, Me.Bonus));

        Place(0, 380);
        Run(1, ShieldSlam);
        Run(Data(MoveId.NeutralSpecial).Ticks + 1, Idle);
        Assert.Equal((0, 0), (Me.AttackTicks, Me.Bonus));
    }

    [Fact]
    public void BeingLaunchedLosesIt()
    {
        Place(0, 40);
        Me.Bonus = Guard.Bonus;
        Run(1, Idle, Jab);
        Run(8, Idle);
        Assert.True(Me.Damage > 0);
        Assert.Equal(0, Me.Bonus);
    }

    [Fact]
    public void TheChargeStopsAtWhoeverItHitsAndHeCanActFirst()
    {
        Place(-200, -60);
        Run(1, ChargeAhead);
        for (int i = 0; i < 40 && Other.Damage == 0; i++) Run(1, Idle);
        Assert.Equal(Data(MoveId.SideSpecial).Hits[0].Damage, Other.Damage);
        Assert.True(Me.Pos.X < Other.Pos.X);
        for (int i = 0; i < 40 && Me.AttackTicks > 0; i++) Run(1, Idle);
        Assert.True(Other.HitstunTicks > 0);
        Assert.True(Fix.Abs(Other.Pos.X - Me.Pos.X) < F(75), $"{Other.Pos.X - Me.Pos.X}");
    }

    [Fact]
    public void AShieldStopsTheChargeToo()
    {
        Place(-200, -60);
        Run(1, ChargeAhead, new InputFrame(0, 0, Buttons.Shield));
        for (int i = 0; i < 60; i++) Run(1, Idle, new InputFrame(0, 0, Buttons.Shield));
        Assert.NotEqual(BoxRules.Never, Other.BlockTick);
        Assert.True(Me.Pos.X < Other.Pos.X);
    }

    [Fact]
    public void WithoutAnyoneInTheWayTheChargeEndsByItself()
    {
        Place(-300, 380);
        Run(1, ChargeAhead);
        Run(Data(MoveId.SideSpecial).Ticks + 1, Idle);
        Assert.Equal((0, true), (Me.AttackTicks, Me.Grounded));
        Assert.InRange(Me.Pos.X.ToIntFloor(), -140, 0);
    }

    [Fact]
    public void ABotGetsHimBack()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var state = MatchState.Create(2, 1, default, [FighterKind.Bert]);
            ref BoxFighter bert = ref state.Fighters[0];
            bert.Pos = new FixVec2(F(-540), F(40));
            bert.Grounded = false;
            Movement.SetMotion(ref bert, Motion.Air);
            var bot = new BotInput(seed);
            for (int i = 0; i < 400 && !bert.Grounded && bert.Falls == 0; i++) Simulation.Step(state, [bot.Next(bert, state.Stage), Idle]);
            Assert.Equal(0, bert.Falls);
        }
    }

    [Theory]
    [InlineData("""{ "ticks": 9, "guard": { "from": 5, "to": 4, "done": 9, "bonus": 5 } }""", "to has to be")]
    [InlineData("""{ "ticks": 9, "guard": { "from": 2, "to": 4, "done": 3, "bonus": 5 } }""", "done has to be")]
    [InlineData("""{ "ticks": 9, "guard": { "from": 2, "to": 4, "done": 10, "bonus": 5 } }""", "done has to be")]
    public void MistakesInTheDataAreFound(string move, string message)
    {
        string json = $$"""{ "downSpecial": {{move}} }""";
        Assert.Contains(message, Assert.Throws<FormatException>(() => Moves.Parse(json, "test.json", Moves.Base)).Message);
    }
}
