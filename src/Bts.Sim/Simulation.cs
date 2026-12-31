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

            Control(ref fighter, inputs[i]);
            Move(ref fighter);
            if (IsOutOfBounds(fighter.Pos)) Respawn(state, i);
        }

        ResolveHits(state);
        state.Tick++;
    }

    private static void Control(ref BoxFighter fighter, InputFrame input)
    {
        bool jump = (input.Buttons & Buttons.Jump) != 0;
        bool attack = (input.Buttons & Buttons.Attack) != 0;
        bool jumpPressed = jump && !fighter.JumpHeld;
        bool attackPressed = attack && !fighter.AttackHeld;
        fighter.JumpHeld = jump;
        fighter.AttackHeld = attack;

        if (fighter.AttackTicks > 0 && ++fighter.AttackTicks > BoxRules.AttackDuration)
            fighter.AttackTicks = 0;

        if (fighter.HitstunTicks > 0)
        {
            fighter.HitstunTicks--;
            return;
        }

        int stick = Math.Clamp((int)input.StickX, -BoxRules.StickRange, BoxRules.StickRange);
        fighter.Vel = fighter.Vel with { X = Fix.Ratio(BoxRules.RunSpeed * stick, BoxRules.StickRange) };

        if (fighter.AttackTicks == 0)
        {
            if (stick != 0) fighter.Facing = (sbyte)Math.Sign(stick);
            if (attackPressed)
            {
                fighter.AttackTicks = 1;
                fighter.HitMask = 0;
            }
        }

        if (jumpPressed && fighter.Grounded)
        {
            fighter.Vel = fighter.Vel with { Y = Fix.FromInt(BoxRules.JumpSpeed) };
            fighter.Grounded = false;
        }
    }

    private static void Move(ref BoxFighter fighter)
    {
        if (!fighter.Grounded)
        {
            Fix fall = Fix.Max(fighter.Vel.Y - BoxRules.Gravity, Fix.FromInt(-BoxRules.MaxFallSpeed));
            fighter.Vel = fighter.Vel with { Y = fall };
        }

        Fix oldY = fighter.Pos.Y;
        fighter.Pos += fighter.Vel;
        bool overFloor = Fix.Abs(fighter.Pos.X) <= Fix.FromInt(BoxRules.FloorHalfWidth);

        if (fighter.Grounded)
        {
            fighter.Grounded = overFloor;
        }
        else if (overFloor && oldY > default(Fix) && fighter.Pos.Y <= default(Fix))
        {
            fighter.Pos = fighter.Pos with { Y = default };
            fighter.Vel = fighter.Vel with { Y = default };
            fighter.Grounded = true;
        }
    }

    private static bool IsOutOfBounds(FixVec2 pos) =>
        Fix.Abs(pos.X) > Fix.FromInt(BoxRules.BoundaryX)
        || pos.Y < Fix.FromInt(BoxRules.BoundaryBottom)
        || pos.Y > Fix.FromInt(BoxRules.BoundaryTop);

    private static void Respawn(MatchState state, int slot)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        fighter.Falls++;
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

        for (int a = 0; a < state.PlayerCount; a++)
        {
            ref BoxFighter attacker = ref state.Fighters[a];
            if (!attacker.Active
                || attacker.AttackTicks < BoxRules.AttackFirstActiveTick
                || attacker.AttackTicks > BoxRules.AttackLastActiveTick)
                continue;

            for (int t = 0; t < state.PlayerCount; t++)
            {
                if (t == a || !state.Fighters[t].Active || (attacker.HitMask & (1 << t)) != 0) continue;
                if (!Reaches(attacker, state.Fighters[t])) continue;

                attacker.HitMask |= (byte)(1 << t);
                if (damage[t] == 0) firstAttacker[t] = a;
                damage[t] += BoxRules.Damage;
            }
        }

        for (int t = 0; t < state.PlayerCount; t++)
        {
            if (damage[t] > 0) Launch(ref state.Fighters[t], state.Fighters[firstAttacker[t]], damage[t]);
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
            && target.Pos.Y + Fix.FromInt(BoxRules.BoxHeight) > bottom;
    }

    private static void Launch(ref BoxFighter target, in BoxFighter attacker, int damage)
    {
        target.Damage += damage;

        Fix speedX = Fix.FromInt(BoxRules.KnockbackBaseX) + Fix.Ratio(target.Damage, BoxRules.KnockbackDamagePerUnitX);
        Fix speedY = Fix.FromInt(BoxRules.KnockbackBaseY) + Fix.Ratio(target.Damage, BoxRules.KnockbackDamagePerUnitY);
        bool left = target.Pos.X == attacker.Pos.X ? attacker.Facing < 0 : target.Pos.X < attacker.Pos.X;

        target.Vel = new FixVec2(left ? -speedX : speedX, speedY);
        target.Grounded = false;
        target.AttackTicks = 0;
        target.HitstunTicks = BoxRules.HitstunDuration;
    }
}
