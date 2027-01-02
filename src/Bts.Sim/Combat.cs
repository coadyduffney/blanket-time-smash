namespace Bts.Sim;

/// <summary>Starting attacks, and what happens when they hit.</summary>
public static class Combat
{
    /// <summary>Notes the attack and its direction. On the ground, a flicked stick or the smash button smashes.</summary>
    internal static void StartOnGround(ref BoxFighter fighter, int x, int y, bool smash, int tick)
    {
        bool isVertical = Math.Abs(y) >= MovementRules.TiltZone && Math.Abs(y) >= Math.Abs(x);
        bool isSideways = !isVertical && Math.Abs(x) >= MovementRules.TiltZone;
        bool isMoving = fighter.Motion is Motion.Dash or Motion.Run;
        smash |= isVertical ? IsSmashFlick(fighter.TiltY, y) : IsSmashFlick(fighter.TiltX, x);

        if (isSideways) fighter.Facing = (sbyte)Math.Sign(x);
        MoveId move = (isVertical, y > 0, smash) switch
        {
            (true, true, true) => MoveId.UpSmash,
            (true, false, true) => MoveId.DownSmash,
            (true, true, false) => MoveId.UpTilt,
            (true, false, false) => MoveId.DownTilt,
            (false, _, true) => MoveId.ForwardSmash,
            _ when isMoving => MoveId.DashAttack,
            _ => isSideways ? MoveId.ForwardTilt : MoveId.Jab,
        };
        Start(ref fighter, move, tick);
    }

    internal static void StartInAir(ref BoxFighter fighter, int x, int y, int tick)
    {
        bool isVertical = Math.Abs(y) >= MovementRules.TiltZone && Math.Abs(y) >= Math.Abs(x);
        MoveId move = isVertical ? (y > 0 ? MoveId.UpAir : MoveId.DownAir)
            : Math.Abs(x) < MovementRules.TiltZone ? MoveId.NeutralAir
            : Math.Sign(x) == fighter.Facing ? MoveId.ForwardAir : MoveId.BackAir;
        Start(ref fighter, move, tick);
    }

    /// <summary>
    /// The stick chooses the special. One that rushes works once in the air, until a landing or a hit. In the air,
    /// it goes the way the stick was last pushed, even if the stick points straight up or down by now.
    /// </summary>
    internal static void StartSpecial(ref BoxFighter fighter, int x, int y, int tick)
    {
        bool isVertical = Math.Abs(y) >= MovementRules.TiltZone && Math.Abs(y) >= Math.Abs(x);
        bool isSideways = Math.Abs(x) >= MovementRules.TiltZone;
        MoveId move = isVertical ? (y > 0 ? MoveId.UpSpecial : MoveId.DownSpecial)
            : isSideways ? MoveId.SideSpecial : MoveId.NeutralSpecial;
        Move data = Moves.Get(move, fighter.Kind);
        if (!fighter.Grounded && data.Rest is not null) return;
        if (!fighter.Grounded && data.Rushes.Length > 0)
        {
            byte bit = BitOf(move);
            if ((fighter.AirSpecials & bit) != 0) return;
            fighter.AirSpecials |= bit;
        }
        if (isSideways) fighter.Facing = (sbyte)Math.Sign(x);
        else if (!fighter.Grounded && fighter.AirSide != 0) fighter.Facing = fighter.AirSide;
        Start(ref fighter, move, tick);
        if (!fighter.Grounded && data.Slam is { } slam) fighter.AttackTicks = slam.Air;
        if (data.Recall is not null)
        {
            fighter.RecallAt = fighter.Pos;
            fighter.RecallsToGround = fighter.Grounded;
        }
    }

    /// <summary>Whether a special that rushes is used up until the fighter lands.</summary>
    public static bool IsUsedUp(in BoxFighter fighter, MoveId special) => (fighter.AirSpecials & BitOf(special)) != 0;

    private static byte BitOf(MoveId special) => (byte)(1 << (special - MoveId.NeutralSpecial));

    private static bool IsSmashFlick(int tilt, int stick) =>
        Math.Abs(stick) >= MovementRules.FullZone && Math.Abs(tilt) <= BoxRules.SmashFlickTicks;

    internal static void Start(ref BoxFighter fighter, MoveId move, int tick)
    {
        fighter.Move = move;
        fighter.AttackTicks = 1;
        fighter.ChargeTicks = 0;
        fighter.HitMask = 0;
        fighter.SwingTick = tick;
    }

    /// <summary>Whether the fighter is dropping in a slam, which goes on until there is ground.</summary>
    internal static bool IsSlamming(in BoxFighter fighter) =>
        !fighter.Grounded && Moves.Of(fighter).Slam is { } slam && fighter.AttackTicks == slam.From;

    /// <summary>Whether the slam takes the fighter straight down, and not just as they would fall anyway.</summary>
    internal static bool IsDiving(in BoxFighter fighter) => IsSlamming(fighter) && Moves.Of(fighter).Slam!.Speed > 0;

    /// <summary>Whether the fighter is in a run that only a hit or an edge can end.</summary>
    public static bool IsCharging(in BoxFighter fighter) =>
        fighter.Grounded && fighter.HitMask == 0 && Moves.Of(fighter).Charge is { Ends: false } charge
        && fighter.AttackTicks == charge.From;

    /// <summary>Whether a vine is pulling the fighter to a ledge or a platform.</summary>
    public static bool IsReeling(in BoxFighter fighter) =>
        fighter.ChargeTicks > 0 && !fighter.Grounded && Moves.Of(fighter).Vine is { } vine
        && fighter.AttackTicks == vine.Pull;

    /// <summary>Whether hits do nothing to the fighter: while they guard, and for the rest of the move once it worked.</summary>
    public static bool IsGuarding(in BoxFighter fighter) =>
        fighter.AttackTicks > 0 && Moves.Of(fighter).Guard is { } guard
        && (fighter.ChargeTicks > 0 || fighter.AttackTicks >= guard.From && fighter.AttackTicks <= guard.To);

    /// <summary>Whether the fighter sits and heals.</summary>
    public static bool IsResting(in BoxFighter fighter) =>
        fighter.Grounded && fighter.SpecialHeld && Moves.Of(fighter).Rest is { } rest && fighter.AttackTicks == rest.From;

    /// <summary>Moves the attack on by a tick, unless it is being charged or waits for something.</summary>
    internal static void Advance(Stage stage, ref BoxFighter fighter)
    {
        if (fighter.AttackTicks == 0 || IsSlamming(fighter) || IsCharging(fighter) || IsReeling(fighter)) return;

        Move move = Moves.Of(fighter);
        if (IsResting(fighter))
        {
            if (++fighter.ChargeTicks % move.Rest!.Every == 0) fighter.Damage = Math.Max(0, fighter.Damage - 1);
            return;
        }
        if (move.Charge is { } charge && fighter.HitMask != 0
            && (charge.Ends ? fighter.AttackTicks >= charge.From && fighter.AttackTicks < charge.Stop : fighter.AttackTicks == charge.From))
        {
            fighter.AttackTicks = charge.Stop;
            return;
        }
        if (fighter.AttackTicks == move.ChargeAt
            && fighter.ChargeTicks < BoxRules.MaxChargeTicks
            && (fighter.AttackHeld || fighter.SmashHeld))
        {
            fighter.ChargeTicks++;
            return;
        }

        if (move.Vine is { } vine && Movement.TryHook(stage, ref fighter, vine))
        {
            fighter.AttackTicks = vine.Pull;
            fighter.ChargeTicks = 1;
            return;
        }

        fighter.AttackTicks++;
        if (move.Recall is { } recall && fighter.AttackTicks == recall.At) Movement.GoBack(ref fighter);
        if (Array.IndexOf(move.Again, fighter.AttackTicks) >= 0) fighter.HitMask = 0;
        if (move.Measure is { } measure && fighter.AttackTicks == measure.At) fighter.Bonus = measure.Bonus;
        if (move.Smack is { } smack && fighter.AttackTicks == smack.At && fighter.RepackTicks == 0)
        {
            fighter.Damage = Math.Max(0, fighter.Damage - smack.Heal);
            fighter.RepackTicks = smack.Cooldown;
        }
        if (move.Boost is { } boost && fighter.AttackTicks == boost.At && fighter.RepackTicks == 0)
        {
            fighter.BoostTicks = boost.Lasts + boost.Crash;
            fighter.RepackTicks = boost.Cooldown;
        }
        if (move.Counter is { } counter && fighter.AttackTicks == counter.At && fighter.RepackTicks == 0)
        {
            fighter.CounterTicks = counter.Lasts;
            fighter.RepackTicks = counter.Cooldown;
        }
        if (fighter.AttackTicks <= move.Ticks) return;
        Stop(ref fighter);
        if (move.IsHelpless && !fighter.Grounded) Movement.SetMotion(ref fighter, Motion.Helpless);
    }

    /// <summary>How fast the fighter walks, dashes and runs, in percent of their usual speed.</summary>
    public static int SpeedOf(in BoxFighter fighter)
    {
        if (fighter.BoostTicks == 0 || Moves.BoostOf(fighter.Kind) is not { } boost) return 100;
        return fighter.BoostTicks > boost.Crash ? 100 + boost.Percent : 100 - boost.Slow;
    }

    private static bool IsSmash(MoveId move) => move is MoveId.ForwardSmash or MoveId.UpSmash or MoveId.DownSmash;

    /// <summary>Whether the attack uses <see cref="BoxFighter.Bonus"/>: a special that spends it, or else any smash.</summary>
    private static bool UsesBonus(in BoxFighter fighter) =>
        Moves.Of(fighter).Spends || IsSmash(fighter.Move) && !Moves.HasSpender(fighter.Kind);

    internal static void Stop(ref BoxFighter fighter)
    {
        if (UsesBonus(fighter)) fighter.Bonus = 0;
        fighter.Move = MoveId.None;
        fighter.AttackTicks = 0;
        fighter.ChargeTicks = 0;
    }

    /// <summary>What hits one target in one tick. The strongest hit launches, and all of them hurt.</summary>
    private struct Tally
    {
        public int Damage;
        public Fix Speed;
        public int By;
        public int Angle;
        public int Side;
        public int Blocked;
        public int BlockedFrom;
        public int Guarded;
        public int Freeze;

        public void AddHit(int dealt, int by, int angle, int side, int knockback, int growth, int damageSoFar)
        {
            Fix speed = Fix.FromInt(knockback) + Fix.Ratio(growth * (damageSoFar + dealt), 100);
            if (Damage == 0 || speed > Speed)
            {
                By = by;
                Angle = angle;
                Side = side;
                Speed = speed;
            }
            Damage += dealt;
        }

        /// <summary>A hit that a <see cref="Guard"/> takes. It counts as a block for sounds and effects.</summary>
        public void AddGuarded(ref BoxFighter target, int dealt, int by, int tick)
        {
            Guarded += dealt;
            target.BlockTick = tick;
            target.BlockBy = (sbyte)by;
        }

        /// <param name="from">The side that the attack comes from.</param>
        public void AddBlock(ref BoxFighter target, int dealt, int by, int from, int tick)
        {
            Blocked += dealt;
            BlockedFrom = from;
            target.BlockTick = tick;
            target.BlockBy = (sbyte)by;
        }
    }

    /// <summary>
    /// Attacks launch to where the attacker faces. The one for getting up goes round them, and someone standing over
    /// them can be in reach of either half, so it launches to the side the target is on.
    /// </summary>
    private static int SideOf(in BoxFighter attacker, in BoxFighter target) =>
        attacker.Move != MoveId.GetUpAttack || target.Pos.X == attacker.Pos.X ? attacker.Facing
        : target.Pos.X > attacker.Pos.X ? 1 : -1;

    /// <summary>Finds every hit before applying any, so player order never decides a trade.</summary>
    internal static void ResolveHits(MatchState state)
    {
        Span<Tally> tallies = stackalloc Tally[BoxRules.MaxPlayers];
        tallies.Clear();
        Span<int> hitThisTick = stackalloc int[BoxRules.MaxPlayers]; // By attacker, one bit per target.
        hitThisTick.Clear();
        int answers = 0; // One bit for everyone who gives something back.

        for (int a = 0; a < state.PlayerCount; a++)
        {
            ref BoxFighter attacker = ref state.Fighters[a];
            if (!attacker.Active || attacker.AttackTicks == 0 || attacker.FreezeTicks > 0) continue;

            for (int t = 0; t < state.PlayerCount; t++)
            {
                ref BoxFighter target = ref state.Fighters[t];
                if (t == a || !target.Active || (attacker.HitMask & (1 << t)) != 0) continue;
                if (Movement.IsInvulnerable(target)) continue;

                int found = FindHit(attacker, target, out bool isBlocked);
                if (found < 0) continue;

                HitArea hit = Moves.Of(attacker).Hits[found];
                attacker.HitMask |= (byte)(1 << t);
                hitThisTick[a] |= 1 << t;
                int dealt = hit.Damage
                    + hit.Damage * BoxRules.ChargeDamagePercent * attacker.ChargeTicks / (100 * BoxRules.MaxChargeTicks);
                int percent = UsesBonus(attacker) ? 100 + attacker.Bonus : 100;
                dealt = dealt * percent / 100;
                if (isBlocked)
                {
                    tallies[t].AddBlock(ref target, dealt, a, attacker.Pos.X > target.Pos.X ? 1 : -1, state.Tick);
                    continue;
                }
                if (IsGuarding(target))
                {
                    tallies[t].AddGuarded(ref target, dealt, a, state.Tick);
                    continue;
                }
                if (target.CounterTicks > 0)
                {
                    answers |= 1 << t;
                    hitThisTick[t] |= 1 << a;
                    GiveBack(state, tallies, t, a, dealt);
                }
                tallies[t].AddHit(dealt, a, hit.Angle, SideOf(attacker, target), hit.Knockback * percent / 100, hit.Growth, target.Damage);
            }
        }
        AddShots(state, tallies, hitThisTick, ref answers);
        for (int i = 0; i < state.PlayerCount; i++)
        {
            if ((answers & (1 << i)) == 0) continue;
            ref BoxFighter fighter = ref state.Fighters[i];
            fighter.CounterTicks = 0;
            fighter.AnswerTick = state.Tick;
        }

        for (int t = 0; t < state.PlayerCount; t++)
        {
            ref Tally tally = ref tallies[t];
            ref BoxFighter target = ref state.Fighters[t];
            if (tally.Guarded > 0)
            {
                Guard guard = Moves.Of(target).Guard!;
                target.AttackTicks = guard.Done;
                target.ChargeTicks = 1;
                target.Bonus = guard.Bonus;
                tally.Freeze = Math.Min(BoxRules.FreezeBase + tally.Guarded / 4, BoxRules.FreezeMax);
            }
            bool launches = tally.Damage > 0 && !Knockdown.OnlyForcesUp(target, tally.Damage);
            if (tally.Damage > 0)
            {
                tally.Freeze = Math.Max(tally.Freeze, FreezeFor(tally.Damage, tally.Speed));
                target.Damage += tally.Damage;
                target.HitTick = state.Tick;
                target.HitBy = (sbyte)tally.By;
                target.HitDamage = tally.Damage;
                if (launches) Launch(ref target, tally.Speed, tally.Angle, tally.Side);
                else Knockdown.ForceUp(ref target);
            }
            if (tally.Blocked > 0)
            {
                target.ShieldHealth -= tally.Blocked * BoxRules.ShieldCostPerDamage;
                target.ShieldStun = 2 + tally.Blocked / 2;
                tally.Freeze = Math.Max(
                    tally.Freeze, Math.Min(BoxRules.FreezeBase + tally.Blocked / 4, BoxRules.FreezeMax));
                if (tally.Damage == 0)
                {
                    target.Vel = target.Vel with { X = Fix.Ratio(-tally.BlockedFrom * (6 + tally.Blocked), 3) };
                    if (target.ShieldHealth <= 0) Movement.BreakShield(ref target, state.Tick);
                }
                target.ShieldHealth = Math.Max(target.ShieldHealth, 0);
            }
            if (launches) Stun(ref target);
        }

        // Everyone in a hit stops for as long as the longest of their hits. Whoever threw something plays on.
        for (int a = 0; a < state.PlayerCount; a++)
        {
            ref BoxFighter fighter = ref state.Fighters[a];
            for (int t = 0; t < state.PlayerCount; t++)
            {
                if (t == a || (hitThisTick[a] & (1 << t)) != 0)
                    fighter.FreezeTicks = Math.Max(fighter.FreezeTicks, tallies[t].Freeze);
            }
        }
    }

    /// <summary>Hits someone with what they are doing to a fighter with a <see cref="Counter"/>.</summary>
    private static void GiveBack(MatchState state, Span<Tally> tallies, int by, int to, int dealt)
    {
        ref BoxFighter target = ref state.Fighters[to];
        if (!target.Active || Movement.IsInvulnerable(target)) return;

        ref readonly BoxFighter fighter = ref state.Fighters[by];
        Counter counter = Moves.Get(MoveId.DownSpecial, fighter.Kind).Counter!;
        int damage = Math.Max(1, dealt * counter.Percent / 100);
        int side = target.Pos.X == fighter.Pos.X ? fighter.Facing : target.Pos.X > fighter.Pos.X ? 1 : -1;
        if (target.Motion == Motion.Shield) tallies[to].AddBlock(ref target, damage, by, -side, state.Tick);
        else if (IsGuarding(target)) tallies[to].AddGuarded(ref target, damage, by, state.Tick);
        else tallies[to].AddHit(damage, by, counter.Angle, side, counter.Knockback, counter.Growth, target.Damage);
    }

    private static void AddShots(MatchState state, Span<Tally> tallies, Span<int> hitThisTick, ref int answers)
    {
        for (int i = 0; i < state.PlayerCount * Shots.PerPlayer; i++)
        {
            ref Shot shot = ref state.Shots[i];
            if (shot.Move == MoveId.None || shot.Spilled && Moves.Of(shot).Puddle!.Damage == 0) continue;

            int owner = Shots.OwnerOf(i);
            ShotData data = Moves.Of(shot);
            (int damage, int angle, int knockback, int growth) = shot.Spilled && data.Puddle is { } puddle
                ? (puddle.Damage, 90, puddle.Hop, 0)
                : (data.Damage, data.Angle, data.Knockback, data.Growth);
            bool isBursting = Shots.IsBursting(shot);
            bool isTouched = false;
            for (int t = 0; t < state.PlayerCount; t++)
            {
                ref BoxFighter target = ref state.Fighters[t];
                if (t == owner || !target.Active || (shot.HitMask & (1 << t)) != 0) continue;
                if (Movement.IsInvulnerable(target) || !Shots.Touches(shot, target, out bool isBlocked)) continue;

                isTouched = true;
                if (data.Burst is not null && !isBursting) continue; // The touch only sets it off.

                shot.HitMask |= (byte)(1 << t);
                int side = Shots.SideOf(shot, target);
                if (isBlocked)
                {
                    tallies[t].AddBlock(ref target, damage, owner, -side, state.Tick);
                    continue;
                }
                if (!shot.Spilled && IsGuarding(target))
                {
                    tallies[t].AddGuarded(ref target, damage, owner, state.Tick);
                    continue;
                }
                if (!shot.Spilled && target.CounterTicks > 0)
                {
                    answers |= 1 << t;
                    hitThisTick[t] |= 1 << owner;
                    GiveBack(state, tallies, t, owner, damage);
                }
                tallies[t].AddHit(damage, owner, angle, side, knockback, growth, target.Damage);
            }

            if (!isTouched || isBursting || shot.Spilled || data.Return > 0) continue;
            if (data.Burst is null) shot = default;
            else if (shot.Ticks >= Shots.ArmTicks) shot.Ticks = data.Life;
        }
    }

    /// <param name="speed">For someone of normal weight.</param>
    /// <param name="facing">The side that the attacker faces, which an angle of 0 launches to.</param>
    internal static void Launch(ref BoxFighter target, Fix speed, int angle, int facing)
    {
        speed = speed * Fix.Ratio(100, Bodies.Get(target.Kind).Weight);
        Fix x = speed * Cos(angle);
        Fix y = speed * Sin(angle);
        if (target.Grounded && y < default(Fix)) y = -y; // Nobody can be knocked into the ground: they bounce.
        target.Vel = new FixVec2(facing < 0 ? -x : x, y);
        target.HitPower = speed.ToIntFloor();
    }

    /// <summary>Takes control away from someone who was launched, for longer after a stronger launch.</summary>
    internal static void Stun(ref BoxFighter target)
    {
        target.ShieldStun = 0;
        target.AirSpecials = 0;
        Movement.LeaveGround(ref target);
        if (target.HitPower >= Knockdown.TumblePower) Movement.SetMotion(ref target, Motion.Tumble);
        Stop(ref target);
        target.Bonus = 0;
        target.MustGetUp = false;
        target.HitstunTicks = BoxRules.HitstunBase + target.HitPower * 13 / 10;
    }

    internal static int FreezeFor(int damage, Fix speed) =>
        Math.Min(BoxRules.FreezeBase + damage / 4 + speed.ToIntFloor() / 5, BoxRules.FreezeMax);

    /// <summary>Whether an area reaches the target's body. It is given as in <see cref="HitArea"/>.</summary>
    internal static bool Overlaps(in BoxFighter attacker, in BoxFighter target, int x, int y, int width, int height)
    {
        // Distance to the target in the direction the attacker faces, so both directions share one test.
        Fix ahead = target.Pos.X - attacker.Pos.X;
        if (attacker.Facing < 0) ahead = -ahead;
        Fix above = target.Pos.Y - attacker.Pos.Y;
        Fix half = Fix.FromInt(Bodies.Get(target.Kind).Width / 2);
        return ahead + half > Fix.FromInt(x)
            && ahead - half < Fix.FromInt(x + width)
            && above < Fix.FromInt(y + height)
            && above + Fix.FromInt(Movement.HeightOf(target)) > Fix.FromInt(y);
    }

    /// <summary>How big the bubble around a fighter who holds their shield is.</summary>
    public static int ShieldRadius(in BoxFighter fighter) =>
        BoxRules.ShieldRadiusEmpty
        + (BoxRules.ShieldRadiusFull - BoxRules.ShieldRadiusEmpty) * fighter.ShieldHealth / BoxRules.ShieldMax;

    /// <summary>The first hit area that reaches the target, or -1. Anything that touches the shield is blocked.</summary>
    private static int FindHit(in BoxFighter attacker, in BoxFighter target, out bool isBlocked)
    {
        isBlocked = false;
        HitArea[] hits = Moves.Of(attacker).Hits;
        if (target.Motion == Motion.Shield)
        {
            // Distance to the target in the direction the attacker faces, so both directions share one test.
            Fix ahead = target.Pos.X - attacker.Pos.X;
            if (attacker.Facing < 0) ahead = -ahead;
            Fix above = target.Pos.Y - attacker.Pos.Y;
            Fix middle = above + Fix.FromInt(Bodies.Get(target.Kind).Height / 2);
            Fix radius = Fix.FromInt(ShieldRadius(target));
            for (int i = 0; i < hits.Length; i++)
            {
                HitArea hit = hits[i];
                if (attacker.AttackTicks < hit.From || attacker.AttackTicks > hit.To) continue;
                Fix x = ahead - Fix.Clamp(ahead, Fix.FromInt(hit.X), Fix.FromInt(hit.X + hit.Width));
                Fix y = middle - Fix.Clamp(middle, Fix.FromInt(hit.Y), Fix.FromInt(hit.Y + hit.Height));
                if (x * x + y * y >= radius * radius) continue;
                isBlocked = true;
                return i;
            }
        }

        for (int i = 0; i < hits.Length; i++)
        {
            HitArea hit = hits[i];
            if (attacker.AttackTicks >= hit.From
                && attacker.AttackTicks <= hit.To
                && Overlaps(attacker, target, hit.X, hit.Y, hit.Width, hit.Height))
                return i;
        }
        return -1;
    }

    /// <summary>As the freeze ends, lets the target bend their flight a little by holding the stick across it.</summary>
    internal static void Influence(ref BoxFighter fighter, int x, int y)
    {
        if (fighter.HitstunTicks == 0 || fighter.HitPower == 0) return;

        // How much of the stick points across the flight: 100 when it is fully to the left of it.
        Fix across = (fighter.Vel.X * Fix.FromInt(y) - fighter.Vel.Y * Fix.FromInt(x)) / Fix.FromInt(fighter.HitPower);
        long percent = Math.Clamp(across.Raw / Fix.FromInt(1).Raw, -100, 100);
        int degrees = (int)(percent * BoxRules.InfluenceDegrees / 100);
        Fix cos = Cos(degrees), sin = Sin(degrees);
        fighter.Vel = new FixVec2(
            fighter.Vel.X * cos - fighter.Vel.Y * sin, fighter.Vel.X * sin + fighter.Vel.Y * cos);
    }

    private static Fix Cos(int degrees) => Sin(degrees + 90);

    /// <summary>Bhaskara's formula, which is within 0.2% and needs only whole numbers.</summary>
    internal static Fix Sin(int degrees)
    {
        degrees %= 360;
        if (degrees < 0) degrees += 360;
        if (degrees > 180) return -Sin(degrees - 180);
        int product = degrees * (180 - degrees);
        return Fix.Ratio(4 * product, 40500 - product);
    }
}
