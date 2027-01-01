namespace Bts.Sim;

/// <summary>The rules. The same state and inputs always give the same result.</summary>
public static class Simulation
{
    private static readonly Fix HalfWidth = Fix.FromInt(BoxRules.BoxWidth / 2);

    /// <summary>Advances the match by one tick. <paramref name="inputs"/> is indexed by player.</summary>
    public static void Step(MatchState state, ReadOnlySpan<InputFrame> inputs)
    {
        if (inputs.Length < state.PlayerCount)
            throw new ArgumentException("Every player needs an input.", nameof(inputs));

        for (int i = 0; i < state.PlayerCount; i++)
        {
            ref BoxFighter fighter = ref state.Fighters[i];
            if (!fighter.Active) continue;

            if ((inputs[i].Buttons & Buttons.Gone) != 0)
            {
                fighter.Active = false;
                continue;
            }

            Movement.ReadInput(ref fighter, inputs[i]);
            if (fighter.FreezeTicks > 0)
            {
                fighter.FreezeTicks--;
                continue;
            }

            Movement.Step(state, i, inputs[i]);
            if (IsOutOfBounds(fighter.Pos)) Respawn(state, i);
        }

        ResolveHits(state);
        state.Tick++;
    }

    private static bool IsOutOfBounds(FixVec2 pos) =>
        Fix.Abs(pos.X) > Fix.FromInt(BoxRules.BoundaryX)
        || pos.Y < Fix.FromInt(BoxRules.BoundaryBottom)
        || pos.Y > Fix.FromInt(BoxRules.BoundaryTop);

    private static void Respawn(MatchState state, int slot)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        fighter.Falls++;
        fighter.FallTick = state.Tick;
        fighter.Damage = 0;
        fighter.AttackTicks = 0;
        fighter.HitstunTicks = 0;
        fighter.HitMask = 0;
        state.PlaceAtSpawn(slot);
    }

    /// <summary>Finds every hit before applying any, so player order never decides a trade.</summary>
    private static void ResolveHits(MatchState state)
    {
        Span<int> damage = stackalloc int[BoxRules.MaxPlayers];
        Span<int> firstAttacker = stackalloc int[BoxRules.MaxPlayers];
        Span<int> freeze = stackalloc int[BoxRules.MaxPlayers];
        Span<int> hitThisTick = stackalloc int[BoxRules.MaxPlayers]; // by attacker, one bit per target

        for (int a = 0; a < state.PlayerCount; a++)
        {
            ref BoxFighter attacker = ref state.Fighters[a];
            if (!attacker.Active
                || attacker.FreezeTicks > 0
                || attacker.AttackTicks < BoxRules.AttackFirstActiveTick
                || attacker.AttackTicks > BoxRules.AttackLastActiveTick)
                continue;

            for (int t = 0; t < state.PlayerCount; t++)
            {
                if (t == a || !state.Fighters[t].Active || (attacker.HitMask & (1 << t)) != 0) continue;
                if (Movement.IsInvulnerable(state.Fighters[t]) || !Reaches(attacker, state.Fighters[t])) continue;

                attacker.HitMask |= (byte)(1 << t);
                hitThisTick[a] |= 1 << t;
                if (damage[t] == 0) firstAttacker[t] = a;
                damage[t] += BoxRules.Damage;
            }
        }

        for (int t = 0; t < state.PlayerCount; t++)
        {
            if (damage[t] == 0) continue;

            ref BoxFighter target = ref state.Fighters[t];
            Launch(ref target, state.Fighters[firstAttacker[t]], damage[t]);
            target.HitTick = state.Tick;
            target.HitBy = (sbyte)firstAttacker[t];
            freeze[t] = Math.Min(
                BoxRules.FreezeBase + target.Damage / BoxRules.FreezeDamagePerTick, BoxRules.FreezeMax);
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

    private static bool Reaches(in BoxFighter attacker, in BoxFighter target)
    {
        // Distance to the target in the direction the attacker faces, so both directions share one test.
        Fix ahead = target.Pos.X - attacker.Pos.X;
        if (attacker.Facing < 0) ahead = -ahead;

        Fix near = HalfWidth;
        Fix far = near + Fix.FromInt(BoxRules.AttackReach);
        Fix bottom = attacker.Pos.Y + Fix.FromInt((BoxRules.BoxHeight - BoxRules.AttackHeight) / 2);
        Fix top = bottom + Fix.FromInt(BoxRules.AttackHeight);

        return ahead + HalfWidth > near
            && ahead - HalfWidth < far
            && target.Pos.Y < top
            && target.Pos.Y + Fix.FromInt(Movement.HeightOf(target)) > bottom;
    }

    private static void Launch(ref BoxFighter target, in BoxFighter attacker, int damage)
    {
        target.Damage += damage;

        Fix speedX = Fix.FromInt(BoxRules.KnockbackBaseX) + Fix.Ratio(target.Damage, BoxRules.KnockbackDamagePerUnitX);
        Fix speedY = Fix.FromInt(BoxRules.KnockbackBaseY) + Fix.Ratio(target.Damage, BoxRules.KnockbackDamagePerUnitY);
        bool left = target.Pos.X == attacker.Pos.X ? attacker.Facing < 0 : target.Pos.X < attacker.Pos.X;

        target.Vel = new FixVec2(left ? -speedX : speedX, speedY);
        Movement.LeaveGround(ref target);
        target.AttackTicks = 0;
        target.HitstunTicks = BoxRules.HitstunDuration;
    }
}
