namespace Bts.Sim;

/// <summary>The rules. The same state and inputs always give the same result.</summary>
public static class Simulation
{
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
                if (--fighter.FreezeTicks == 0) Combat.Influence(ref fighter, inputs[i].StickX, inputs[i].StickY);
                continue;
            }

            Movement.Step(state, i, inputs[i]);
            if (IsOutOfBounds(fighter.Pos)) Respawn(state, i);
        }

        for (int i = 0; i < state.PlayerCount; i++) Movement.TryGrabLedge(state, i, inputs[i].StickY);
        Combat.ResolveHits(state);
        Grabs.Resolve(state);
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
        Combat.Stop(ref fighter);
        fighter.HitstunTicks = 0;
        fighter.HitMask = 0;
        state.PlaceAtSpawn(slot);
    }
}
