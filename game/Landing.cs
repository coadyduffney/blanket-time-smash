using Bts.Sim;

namespace Bts.Game;

/// <summary>Looks ahead to when a fighter in the air touches the ground, so that bots can time their shield.</summary>
internal static class Landing
{
    /// <summary>In how many ticks they land if nobody interferes, or 0 if not within the given time.</summary>
    public static int TicksUntil(in BoxFighter fighter, Stage stage, int within)
    {
        if (fighter.Grounded || fighter.FreezeTicks > 0)
            return 0;

        var body = Bodies.Get(fighter.Kind);
        var pos = fighter.Pos;
        var speed = fighter.Vel.Y;
        for (var tick = 1; tick <= within; tick++)
        {
            speed = fighter.FastFalling
                ? Fix.FromInt(-body.FastFallSpeed)
                : Fix.Max(
                    speed - (fighter.HitstunTicks >= tick ? BoxRules.HitstunGravity : body.Gravity),
                    Fix.Min(speed, Fix.FromInt(-body.FallSpeed)));
            var old = pos.Y;
            pos += new FixVec2(fighter.Vel.X, speed);
            if (speed > default(Fix))
                continue;
            foreach (ref readonly var surface in stage.Surfaces.AsSpan())
            {
                var height = Fix.FromInt(surface.Y);
                if (old >= height && pos.Y <= height && surface.IsUnder(pos.X))
                    return tick;
            }
        }

        return 0;
    }
}
