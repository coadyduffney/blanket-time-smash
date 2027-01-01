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

    /// <summary>Moves the attack on by a tick, unless it is being charged.</summary>
    internal static void Advance(ref BoxFighter fighter)
    {
        if (fighter.AttackTicks == 0) return;

        Move move = Moves.Get(fighter.Move);
        if (fighter.AttackTicks == move.ChargeAt
            && fighter.ChargeTicks < BoxRules.MaxChargeTicks
            && (fighter.AttackHeld || fighter.SmashHeld))
        {
            fighter.ChargeTicks++;
            return;
        }

        if (++fighter.AttackTicks > move.Ticks) Stop(ref fighter);
    }

    internal static void Stop(ref BoxFighter fighter)
    {
        fighter.Move = MoveId.None;
        fighter.AttackTicks = 0;
        fighter.ChargeTicks = 0;
    }

    /// <summary>Finds every hit before applying any, so player order never decides a trade.</summary>
    internal static void ResolveHits(MatchState state)
    {
        Span<int> damage = stackalloc int[BoxRules.MaxPlayers];
        Span<int> strongest = stackalloc int[BoxRules.MaxPlayers]; // The attacker whose hit launches, by target.
        Span<int> launch = stackalloc int[BoxRules.MaxPlayers]; // That hit's place in the move's list.
        Span<Fix> speed = stackalloc Fix[BoxRules.MaxPlayers];
        Span<int> freeze = stackalloc int[BoxRules.MaxPlayers];
        Span<int> blocked = stackalloc int[BoxRules.MaxPlayers]; // Damage that the shield takes, by target.
        Span<int> hitThisTick = stackalloc int[BoxRules.MaxPlayers]; // By attacker, one bit per target.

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

                HitArea hit = Moves.Get(attacker.Move).Hits[found];
                attacker.HitMask |= (byte)(1 << t);
                hitThisTick[a] |= 1 << t;
                int dealt = hit.Damage
                    + hit.Damage * BoxRules.ChargeDamagePercent * attacker.ChargeTicks / (100 * BoxRules.MaxChargeTicks);
                if (isBlocked)
                {
                    blocked[t] += dealt;
                    target.BlockTick = state.Tick;
                    target.BlockBy = (sbyte)a;
                    continue;
                }

                Fix hitSpeed = Fix.FromInt(hit.Knockback) + Fix.Ratio(hit.Growth * (target.Damage + dealt), 100);
                if (damage[t] == 0 || hitSpeed > speed[t])
                {
                    strongest[t] = a;
                    launch[t] = found;
                    speed[t] = hitSpeed;
                }
                damage[t] += dealt;
            }
        }

        for (int t = 0; t < state.PlayerCount; t++)
        {
            if (damage[t] == 0) continue;

            ref BoxFighter target = ref state.Fighters[t];
            ref readonly BoxFighter attacker = ref state.Fighters[strongest[t]];
            // Everyone is launched only after this loop, so the attacker's own move is still known.
            freeze[t] = FreezeFor(damage[t], speed[t]);
            target.Damage += damage[t];
            target.HitTick = state.Tick;
            target.HitBy = (sbyte)strongest[t];
            int angle = Moves.Get(attacker.Move).Hits[launch[t]].Angle;
            Launch(ref target, speed[t], angle, attacker.Facing);
        }

        for (int t = 0; t < state.PlayerCount; t++)
        {
            ref BoxFighter target = ref state.Fighters[t];
            if (blocked[t] > 0)
            {
                target.ShieldHealth -= blocked[t] * BoxRules.ShieldCostPerDamage;
                target.ShieldStun = 2 + blocked[t] / 2;
                freeze[t] = Math.Max(freeze[t], Math.Min(BoxRules.FreezeBase + blocked[t] / 4, BoxRules.FreezeMax));
                int away = state.Fighters[target.BlockBy].Pos.X > target.Pos.X ? -1 : 1;
                if (damage[t] == 0)
                    target.Vel = target.Vel with { X = Fix.Ratio(away * (6 + blocked[t]), 3) };
                if (target.ShieldHealth <= 0 && damage[t] == 0) Movement.BreakShield(ref target, state.Tick);
                target.ShieldHealth = Math.Max(target.ShieldHealth, 0);
            }
            if (damage[t] == 0) continue;

            Stun(ref target);
        }

        // Everyone in a hit stops for as long as the longest of their hits.
        for (int a = 0; a < state.PlayerCount; a++)
        {
            ref BoxFighter fighter = ref state.Fighters[a];
            for (int t = 0; t < state.PlayerCount; t++)
            {
                if (t == a || (hitThisTick[a] & (1 << t)) != 0)
                    fighter.FreezeTicks = Math.Max(fighter.FreezeTicks, freeze[t]);
            }
        }
    }

    /// <param name="facing">The side that the attacker faces, which an angle of 0 launches to.</param>
    internal static void Launch(ref BoxFighter target, Fix speed, int angle, int facing)
    {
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
        Movement.LeaveGround(ref target);
        Stop(ref target);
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
        Fix half = Fix.FromInt(BoxRules.BoxWidth / 2);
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
        HitArea[] hits = Moves.Get(attacker.Move).Hits;
        if (target.Motion == Motion.Shield)
        {
            // Distance to the target in the direction the attacker faces, so both directions share one test.
            Fix ahead = target.Pos.X - attacker.Pos.X;
            if (attacker.Facing < 0) ahead = -ahead;
            Fix above = target.Pos.Y - attacker.Pos.Y;
            Fix middle = above + Fix.FromInt(BoxRules.BoxHeight / 2);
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
