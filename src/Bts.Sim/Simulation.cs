namespace Bts.Sim;

/// <summary>The rules. The same state and inputs always give the same result.</summary>
public static class Simulation
{
    /// <summary>Advances the match by one tick. <paramref name="inputs"/> is indexed by player.</summary>
    public static void Step(MatchState state, ReadOnlySpan<InputFrame> inputs)
    {
        if (inputs.Length < state.PlayerCount)
            throw new ArgumentException("Every player needs an input.", nameof(inputs));

        if (state.HasEnded)
        {
            state.Tick++;
            return;
        }

        if (state.IsCountingDown)
        {
            // Nobody acts before the fight, but someone who leaves still leaves.
            for (int i = 0; i < state.PlayerCount; i++)
            {
                ref BoxFighter fighter = ref state.Fighters[i];
                if (fighter.Active && (inputs[i].Buttons & Buttons.Gone) != 0)
                {
                    fighter.Active = false;
                    fighter.OutTick = state.Tick;
                }
            }
            state.Tick++;
            return;
        }

        for (int i = 0; i < state.PlayerCount; i++)
        {
            ref BoxFighter fighter = ref state.Fighters[i];
            if (!fighter.Active) continue;

            if ((inputs[i].Buttons & Buttons.Gone) != 0)
            {
                fighter.Active = false;
                fighter.OutTick = state.Tick;
                continue;
            }

            Movement.ReadInput(ref fighter, inputs[i]);
            if (fighter.FreezeTicks > 0)
            {
                if (--fighter.FreezeTicks == 0) Combat.Influence(ref fighter, inputs[i].StickX, inputs[i].StickY);
                continue;
            }

            Movement.Step(state, i, inputs[i]);
            if (IsOutOfBounds(state.Stage, fighter.Pos)) LoseLife(state, i);
        }

        for (int i = 0; i < state.PlayerCount; i++) Movement.TryGrabLedge(state, i, inputs[i].StickY);
        Shots.Step(state);
        Combat.ResolveHits(state);
        Grabs.Resolve(state);
        if (IsDecided(state)) state.EndTick = state.Tick;
        state.Tick++;
    }

    private static bool IsOutOfBounds(Stage stage, FixVec2 pos) =>
        Fix.Abs(pos.X) > Fix.FromInt(stage.BoundaryX)
        || pos.Y < Fix.FromInt(BoxRules.BoundaryBottom)
        || pos.Y > Fix.FromInt(stage.BoundaryTop);

    /// <summary>Whether time is up, or at most one of several players is left.</summary>
    private static bool IsDecided(MatchState state)
    {
        if (state.Rules.Ticks > 0 && state.Tick + 1 - state.Rules.Countdown >= state.Rules.Ticks) return true;
        if (state.Rules.Lives == 0 || state.PlayerCount == 1) return false;

        int left = 0;
        for (int i = 0; i < state.PlayerCount; i++)
        {
            if (state.Fighters[i].Active) left++;
        }
        return left <= 1;
    }

    private static void LoseLife(MatchState state, int slot)
    {
        ref BoxFighter fighter = ref state.Fighters[slot];
        fighter.Falls++;
        fighter.FallTick = state.Tick;
        fighter.Damage = 0;
        Combat.Stop(ref fighter);
        fighter.HitstunTicks = 0;
        fighter.HitMask = 0;
        if (fighter.Falls == state.Rules.Lives)
        {
            fighter.Active = false;
            fighter.OutTick = state.Tick;
        }
        state.PlaceForReturn(slot);
    }
}
