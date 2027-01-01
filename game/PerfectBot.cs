using Bts.Sim;

namespace Bts.Game;

/// <summary>
/// Plays a 1v1 like a tool-assisted run. Every tick it tries many short plans in copies of the match, against an
/// opponent who carries on and one who attacks at once, and follows the plan that turns out best.
/// </summary>
internal sealed class PerfectBot
{
    private const int Horizon = 40;
    private const int PlansPerTick = 20;
    private const sbyte Full = BoxRules.StickRange;

    /// <summary>How much better a new plan has to be, so that the bot does not dither between equal ones.</summary>
    private const float SwitchCost = 4;

    /// <summary>What it is worth to be holding the other when a plan ends.</summary>
    private const float HoldWorth = 50;

    /// <summary>A catch is worth more than the damage of the throw after it, because a shield cannot stop it.</summary>
    private const float CatchWorth = 110;

    /// <summary>A clock on the stage goes off only after a plan has ended, so it needs a worth of its own.</summary>
    private const float ClockWorth = 10;

    /// <summary>For each percent healed. Too little to sit down with the other close by.</summary>
    private const float HealWorth = 8;

    /// <summary>A prepared smash only pays off after a plan has ended, too.</summary>
    private const float BonusWorth = 8;

    private static readonly InputFrame[][] Plans = CreatePlans();

    private readonly int _self;
    private readonly int _other;
    private readonly Random _random;
    private readonly InputFrame[] _inputs = new InputFrame[2];
    private readonly MatchState _start = MatchState.Create(2, 0);
    private readonly MatchState _trial = MatchState.Create(2, 0);

    /// <summary>How far the floor of the match reaches either side of the middle.</summary>
    private int _floorHalfWidth;

    /// <summary>What was chosen but has not reached the match yet, because of the input delay.</summary>
    private readonly Queue<InputFrame> _pending = new();

    private InputFrame[] _plan = Plans[0];
    private int _planTick;

    public PerfectBot(int self, int inputDelay, int seed)
    {
        _self = self;
        _other = 1 - self;
        _random = new Random(seed);
        for (var i = 0; i < inputDelay; i++)
            _pending.Enqueue(InputFrame.Neutral);
    }

    /// <summary>The input for this tick. Call it once per tick.</summary>
    /// <param name="current">The match as the bot's session sees it. It is only read.</param>
    public InputFrame Next(MatchState current)
    {
        // What is chosen now only counts once everything pending has happened.
        _start.CopyFrom(current);
        _floorHalfWidth = current.Stage.FloorHalfWidth;
        foreach (var pending in _pending)
        {
            _inputs[_self] = pending;
            _inputs[_other] = CarryOn(_start.Fighters[_other]);
            Simulation.Step(_start, _inputs);
        }

        var best = Score(_plan, _planTick) + SwitchCost;
        for (var i = 0; i < PlansPerTick; i++)
        {
            var plan = Plans[_random.Next(Plans.Length)];
            var score = Score(plan, 0) + _random.NextSingle() * 3;
            if (score <= best)
                continue;

            best = score;
            _plan = plan;
            _planTick = 0;
        }

        var input = At(_plan, _planTick++, _start.Fighters[_self]);
        _pending.Dequeue();
        _pending.Enqueue(input);
        return input;
    }

    private float Score(InputFrame[] plan, int from) =>
        0.5f * (Try(plan, from, otherAttacks: false) + Try(plan, from, otherAttacks: true));

    /// <summary>Plays the plan out and says how well it went.</summary>
    private float Try(InputFrame[] plan, int from, bool otherAttacks)
    {
        _trial.CopyFrom(_start);
        ref var self = ref _trial.Fighters[_self];
        ref var other = ref _trial.Fighters[_other];
        var selfFalls = self.Falls;
        var otherFalls = other.Falls;
        var selfHit = self.HitTick;
        var otherHit = other.HitTick;
        var selfCatch = self.GrabTick;
        var otherCatch = other.GrabTick;
        var selfDamage = self.Damage;
        var carriedOn = CarryOn(other);
        float score = 0;

        for (var tick = 0; tick < Horizon; tick++)
        {
            _inputs[_self] = At(plan, from + tick, self);
            _inputs[_other] = otherAttacks ? Mash(other, self, tick) : carriedOn;
            Simulation.Step(_trial, _inputs);

            var soon = 1 - 0.5f * tick / Horizon;
            if (other.HitTick != otherHit)
                score += HitWorth(other) * soon;
            if (self.HitTick != selfHit)
                score -= (HitWorth(self) + 5) * soon;
            if (self.GrabTick != selfCatch)
                score += CatchWorth * soon;
            if (other.GrabTick != otherCatch)
                score -= CatchWorth * soon;
            if (self.Falls == selfFalls && self.Damage < selfDamage)
                score += HealWorth * (selfDamage - self.Damage);
            selfDamage = self.Damage;
            selfCatch = self.GrabTick;
            otherCatch = other.GrabTick;
            otherHit = other.HitTick;
            selfHit = self.HitTick;
            if (other.Falls != otherFalls)
                score += 800 * soon; // Play on: it is only worth it if the bot survives.
            otherFalls = other.Falls;
            if (self.Falls != selfFalls)
                return score - 1500 * soon;

            // Standing around is not what anyone came to see.
            score += Math.Min(Math.Abs(Units(self.Vel.X)), 9) * 0.06f;
        }

        score += Danger(other) * 0.6f - Distance(self, other);
        score += Weakness(other) * 0.6f - Weakness(self);
        score += ClockWorth * (Clocks(_self) - Clocks(_other));
        score += BonusWorth * ((self.Bonus > 0 ? 1 : 0) - (other.Bonus > 0 ? 1 : 0));
        if (other.Motion == Motion.Held)
            score += HoldWorth;
        if (self.Motion == Motion.Held)
            score -= HoldWorth;
        var needsCheck = IsOffStage(self)
            || (!self.Grounded && (self.AttackTicks > 0 || self.Motion is Motion.AirDodge or Motion.Helpless)
                && Math.Abs(Units(self.Pos.X)) > _floorHalfWidth - 100
                && Math.Sign(self.Pos.X.Raw) == Math.Sign(self.Vel.X.Raw));
        return needsCheck && !GetsBack() ? score - 1500 : score - Danger(self);
    }

    private int Clocks(int owner)
    {
        var count = 0;
        for (var i = 0; i < Shots.PerPlayer; i++)
        {
            if (_trial.Shots[owner * Shots.PerPlayer + i].Move == MoveId.DownSpecial)
                count++;
        }

        return count;
    }

    /// <summary>How bad a place is to be in, mostly for how hard it is to get back to the stage.</summary>
    private float Danger(in BoxFighter fighter)
    {
        var x = Math.Abs(Units(fighter.Pos.X));
        var y = Units(fighter.Pos.Y);
        if (x <= _floorHalfWidth && y >= 0)
            return x * 0.02f + (fighter.Motion == Motion.Helpless ? 15 : 0);
        if (fighter.Motion is Motion.LedgeHang or Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack)
            return 14;

        return 25
            + (x - _floorHalfWidth) * 0.05f
            + Math.Max(0, -y) * 0.1f
            + (fighter.AirJumpsUsed > 0 ? 20 : 0)
            + (fighter.Motion == Motion.Helpless ? 40 : 0);
    }

    /// <summary>A hit while being held barely matters next to the throw that could follow.</summary>
    private static float HitWorth(in BoxFighter target) =>
        target.Motion == Motion.Held ? 20 : 100 + target.Damage * 0.3f;

    /// <summary>How much of the shield is gone, or much worse, being dizzy without one.</summary>
    private static float Weakness(in BoxFighter fighter) =>
        fighter.Motion == Motion.Broken ? 150 : 40f * (BoxRules.ShieldMax - fighter.ShieldHealth) / BoxRules.ShieldMax;

    /// <summary>Just outside the other's reach is the best place to wait.</summary>
    private static float Distance(in BoxFighter self, in BoxFighter other)
    {
        var x = Math.Abs(Units(self.Pos.X) - Units(other.Pos.X));
        var y = Math.Abs(Units(self.Pos.Y) - Units(other.Pos.Y));
        return Math.Abs(x - 110) * 0.06f + y * 0.06f;
    }

    /// <summary>A fighter who keeps doing whatever they seem to be doing.</summary>
    private static InputFrame CarryOn(in BoxFighter fighter) => new(
        (sbyte)(Math.Sign(fighter.TiltX) * Full),
        (sbyte)(Math.Sign(fighter.TiltY) * Full),
        (fighter.JumpHeld ? Buttons.Jump : Buttons.None) | (fighter.AttackHeld ? Buttons.Attack : Buttons.None)
            | (fighter.ShieldHeld ? Buttons.Shield : Buttons.None) | (fighter.SmashHeld ? Buttons.Smash : Buttons.None)
            | (fighter.GrabHeld ? Buttons.Grab : Buttons.None)
            | (fighter.SpecialHeld ? Buttons.Special : Buttons.None));

    /// <summary>A fighter who attacks towards their opponent as often as they can.</summary>
    private static InputFrame Mash(in BoxFighter fighter, in BoxFighter target, int tick) => new(
        (sbyte)(target.Pos.X > fighter.Pos.X ? Full : -Full), 0, tick % 2 == 0 ? Buttons.Attack : Buttons.None);

    /// <summary>Plays on after a trial to see whether the bot makes it back to the stage if left alone.</summary>
    private bool GetsBack()
    {
        ref var self = ref _trial.Fighters[_self];
        for (var tick = 0; tick < 120; tick++)
        {
            if (self.Grounded || self.Motion is Motion.LedgeHang or Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack)
                return true;
            if (!IsOffStage(self) && self.AttackTicks == 0 && self.Motion is (Motion.Air or Motion.Tumble))
                return true;
            if (self.Pos.Y < Fix.FromInt(-250))
                return false;

            _inputs[_self] = Recover(self);
            _inputs[_other] = InputFrame.Neutral;
            Simulation.Step(_trial, _inputs);
        }

        return false;
    }

    private bool IsOffStage(in BoxFighter fighter) =>
        !fighter.Grounded
        && fighter.Motion is not (Motion.LedgeHang or Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack)
        && (Math.Abs(Units(fighter.Pos.X)) > _floorHalfWidth || fighter.Pos.Y < default(Fix));

    /// <summary>Drifts home, and saves the jump and then the leap for when they are needed.</summary>
    private static InputFrame Recover(in BoxFighter self)
    {
        var home = (sbyte)(self.Pos.X > default(Fix) ? -Full : Full);
        var isLow = self.Pos.Y < Fix.FromInt(-50) && self.Vel.Y < default(Fix);
        if (!isLow || self.Motion is not (Motion.Air or Motion.Tumble))
            return new InputFrame(home, 0, Buttons.None);
        if (self.AirJumpsUsed < MovementRules.AirJumps)
            return new InputFrame(home, 0, self.JumpHeld ? Buttons.None : Buttons.Jump);
        if (!Combat.IsUsedUp(self, MoveId.UpSpecial))
            return new InputFrame(home, Full, self.SpecialHeld ? Buttons.None : Buttons.Special);
        return new InputFrame(home, Full, self.ShieldHeld ? Buttons.None : Buttons.Shield);
    }

    /// <summary>A plan that is over keeps its last input, or heads home if the fighter is off the stage.</summary>
    private InputFrame At(InputFrame[] plan, int tick, in BoxFighter self) =>
        WithReflexes(tick < plan.Length ? plan[tick] : IsOffStage(self) ? Recover(self) : plan[^1], self);

    /// <summary>Presses shield in time to tech a landing or cut its delay short, and at no other time that could spoil it.</summary>
    private InputFrame WithReflexes(InputFrame input, in BoxFighter self)
    {
        var isTumbling = self.Motion == Motion.Tumble;
        var isAttacking = !self.Grounded && self.AttackTicks > 0 && self.Move is >= MoveId.NeutralAir and <= MoveId.DownAir;
        if (!isTumbling && !isAttacking)
            return input;

        var without = input with { Buttons = input.Buttons & ~Buttons.Shield };
        var ticks = Landing.TicksUntil(self, _start.Stage, isTumbling ? Knockdown.TechWindow - 5 : MovementRules.CancelWindow - 1);
        // The next press counts from this tick on, and the landing may come a tick later than it looks.
        var isReady = isTumbling
            ? self.TechTicks > ticks + 1 || self.TechLockout > 1
            : self.ShieldAge + ticks + 1 <= MovementRules.CancelWindow;
        return ticks == 0 || isReady || self.ShieldHeld
            ? without
            : input with { Buttons = input.Buttons | Buttons.Shield };
    }

    private static float Units(Fix value) => value.Raw / (float)Fix.FromInt(1).Raw;

    /// <summary>The moves the bot knows. Each ends with an input that it keeps if nothing better comes up.</summary>
    private static InputFrame[][] CreatePlans()
    {
        var plans = new List<InputFrame[]>();
        void Add(params (int Ticks, int X, int Y, Buttons Buttons)[] parts) =>
            plans.Add(
            [
                .. parts.SelectMany(part =>
                    Enumerable.Repeat(new InputFrame((sbyte)part.X, (sbyte)part.Y, part.Buttons), part.Ticks)),
            ]);

        const Buttons none = Buttons.None;
        const Buttons jump = Buttons.Jump;
        const Buttons attack = Buttons.Attack;
        const Buttons shield = Buttons.Shield;
        const Buttons smash = Buttons.Smash;
        const Buttons grab = Buttons.Grab;
        const Buttons special = Buttons.Special;
        const int tilt = 50; // Out far enough to aim, but too little for a smash.

        Add((1, 0, 0, none));
        Add((1, 0, 0, attack), (1, 0, 0, none));
        Add((1, 0, -Full, none), (1, 0, 0, none)); // Drop through, or fall fast.
        Add((1, 0, -Full, none), (4, 0, 0, none), (1, 0, 0, attack), (1, 0, 0, none));
        Add((1, 0, Full, none), (1, 0, 0, none)); // Climb.
        Add((1, 0, 0, shield), (1, 0, 0, none));
        foreach (var hold in new[] { 5, 12, 20 })
        {
            Add((hold, 0, 0, shield), (1, 0, 0, none));
            Add((hold, 0, 0, shield), (1, 0, -Full, shield), (1, 0, 0, none)); // Block, then dodge.
            Add((hold, 0, 0, shield), (1, 0, 0, jump), (3, 0, 0, none), (1, 0, 0, attack), (1, 0, 0, none));
            Add((hold, 0, 0, shield), (1, 0, 0, jump), (3, 0, 0, none), (1, 0, Full, attack), (1, 0, 0, none));
        }

        Add((1, 0, 0, shield), (1, 0, -Full, shield), (22, 0, 0, none), (1, 0, 0, attack), (1, 0, 0, none));
        // Every press helps to get out of a hold.
        Add([.. Enumerable.Range(0, 20).Select(i => (1, 0, 0, i % 2 == 0 ? attack | jump : shield | smash))]);
        foreach (var (x, y) in new[] { (Full, 0), (-Full, 0), (0, Full), (0, -Full) })
        {
            Add((1, 0, 0, none), (1, x, y, none), (1, 0, 0, none)); // Throw.
            Add((1, 0, 0, grab), (11, 0, 0, none), (1, x, y, none), (1, 0, 0, none));
            Add((8, 0, 0, shield), (1, 0, 0, shield | grab), (11, 0, 0, none), (1, x, y, none), (1, 0, 0, none));
        }

        foreach (var y in new[] { -1, 1 })
        {
            Add((1, 0, y * tilt, attack), (1, 0, 0, none));
            Add((1, 0, y * Full, smash), (1, 0, 0, none));
            Add((16, 0, y * Full, smash), (1, 0, 0, none)); // Charged for a moment.
        }

        foreach (var y in new[] { -Full, 0, Full })
            Add((1, 0, y, special), (1, 0, 0, none));

        Add((60, 0, -Full, special), (1, 0, 0, none)); // For a move that goes on while the button is held.

        Add((1, 0, Full, shield), (1, 0, 0, none));
        Add((1, 0, -Full, shield), (1, 0, 0, none));

        foreach (var x in new[] { -Full, Full })
        {
            Add((1, x, 0, none));
            Add((1, 0, 0, none), (1, x, 0, none)); // From neutral, which makes it a flick.
            Add((7, x, 0, none), (7, -x, 0, none), (7, x, 0, none), (1, 0, 0, none)); // Dash dance.
            Add((1, x, -Full, none), (1, x, 0, none));
            Add((1, Math.Sign(x) * tilt, 0, attack), (1, 0, 0, none));
            Add((1, x, 0, smash), (1, 0, 0, none));
            Add((16, x, 0, smash), (1, 0, 0, none));

            foreach (var wait in new[] { 0, 2, 4, 7, 11, 16 })
            {
                Add((wait, x, 0, none), (1, x, 0, attack), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, -x, 0, attack), (1, 0, 0, none)); // Turn round to attack.
                Add((wait, x, 0, none), (4, -x, 0, none), (1, x, 0, attack), (1, 0, 0, none)); // Bait, then punish.
                Add((wait, x, 0, none), (1, 0, tilt, attack), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, 0, Full, smash), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, x, 0, smash), (1, 0, 0, none));
            }

            foreach (var wait in new[] { 0, 3, 8 })
            {
                Add((wait, x, 0, none), (1, x, 0, special), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, 0, 0, special), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, 0, -Full, special), (1, 0, 0, none));
                Add((wait, x, 0, none), (1, x, Full, special), (1, x, 0, none));
            }

            foreach (var wait in new[] { 1, 5, 10 })
            {
                foreach (var throwX in new[] { -Full, Full })
                    Add((wait, x, 0, none), (1, x, 0, grab), (14, 0, 0, none), (1, throwX, 0, none), (1, 0, 0, none));
            }

            // Wavedash, and one into an attack.
            Add((1, 0, 0, jump), (1, 0, 0, none), (2, x, -Full, shield), (1, 0, 0, none));
            Add((1, 0, 0, jump), (1, 0, 0, none), (2, x, -Full, shield), (7, 0, 0, none), (1, 0, 0, attack),
                (1, 0, 0, none));
            Add((1, 0, 0, jump), (1, 0, 0, none), (2, x, -Full, shield), (7, 0, 0, none), (1, -x, 0, attack),
                (1, 0, 0, none));

            foreach (var y in new[] { -60, 0, 50, Full })
                Add((1, x, y, shield), (1, x, 0, none));

            // Roll away, or behind the opponent and into an attack.
            Add((1, 0, 0, shield), (1, x, 0, shield), (1, 0, 0, none));
            Add((1, 0, 0, shield), (1, x, 0, shield), (28, 0, 0, none), (1, -x, 0, smash), (1, 0, 0, none));

            // Let go of the ledge and jump back in.
            Add((1, 0, -Full, none), (2, x, 0, none), (1, x, 0, jump), (4, x, 0, none), (1, x, 0, attack), (1, x, 0, none));
        }

        foreach (var x in new[] { -Full, 0, Full })
        {
            foreach (var hold in new[] { 1, 6 })
            {
                Add((hold, x, 0, jump), (1, x, 0, none));
                Add((hold, x, 0, jump), (18, x, 0, none), (1, x, 0, jump), (1, x, 0, none));
                foreach (var wait in new[] { 1, 4, 8, 13 })
                {
                    Add((hold, x, 0, jump), (wait, x, 0, none), (1, x, 0, special), (1, x, 0, none));
                    Add((hold, x, 0, jump), (wait, x, 0, none), (1, x, 0, attack), (6, x, 0, none),
                        (1, x, -Full, none), (1, x, 0, none));
                    Add((hold, x, 0, jump), (wait, x, 0, none), (1, -x, 0, attack), (1, -x, 0, none));
                    foreach (var y in new[] { -Full, Full })
                        Add((hold, x, 0, jump), (wait, x, 0, none), (1, 0, y, attack), (1, x, 0, none));
                }
            }
        }

        return [.. plans];
    }
}
