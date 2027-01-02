using System.Text.Json;
using Bts.Sim;

namespace Bts.Game;

/// <summary>One picture of a fighter: where it is in the sheet, and where its top left corner goes from the feet.</summary>
/// <param name="Spot">Where smoke rises from, or a pencil glows, as seen from the feet. Most fighters have none.</param>
/// <param name="Line">From where to where lightning runs along a blade, as seen from the feet.</param>
internal readonly record struct SpriteFrame(
    int Tick, int X, int Y, int Width, int Height, int OffsetX, int OffsetY, (int X, int Y)? Spot,
    (int X, int Y, int TipX, int TipY)? Line = null);

internal sealed record SpriteAnimation(int Length, bool Loops, SpriteFrame[] Frames)
{
    public SpriteFrame At(int tick)
    {
        if (Loops)
            tick %= Length;
        var found = Frames[0];
        foreach (var frame in Frames)
        {
            if (frame.Tick <= tick)
                found = frame;
        }

        return found;
    }
}

/// <summary>Chooses the picture for a fighter's state. It needs no engine, so it can be tested without one.</summary>
internal static class FighterAnimation
{
    private const int HurtTicks = 12;

    /// <summary>Moss Guy lies down if he is left alone for this long.</summary>
    private const int LoungeAfter = 480;

    /// <summary>Drill Bit checks whether the stage is level every time they have been left alone for this long.</summary>
    private const int CheckEvery = 620;
    private const int CheckTicks = 200;

    /// <summary>The Dank Gnome stares at the player if he is left alone for this long.</summary>
    private const int StareAfter = 480;

    /// <summary>Whether the Dank Gnome has been left alone for so long that he stares.</summary>
    private static bool IsStaring(in BoxFighter fighter) => fighter is
        { Kind: FighterKind.Gnome, Motion: Motion.Stand, AttackTicks: 0, HitstunTicks: 0, MotionTicks: >= StareAfter };

    /// <summary>Reads the frame data that the render script writes.</summary>
    public static Dictionary<string, SpriteAnimation> Parse(string json, out float pixelsPerUnit)
    {
        using var document = JsonDocument.Parse(json);
        pixelsPerUnit = document.RootElement.GetProperty("pixelsPerUnit").GetSingle();
        return document.RootElement.GetProperty("animations").EnumerateObject().ToDictionary(
            animation => animation.Name,
            animation => new SpriteAnimation(
                animation.Value.GetProperty("length").GetInt32(),
                animation.Value.GetProperty("loop").GetBoolean(),
                animation.Value.GetProperty("frames").EnumerateArray().Select(frame =>
                {
                    var values = frame.EnumerateArray().Select(value => value.GetInt32()).ToArray();
                    return new SpriteFrame(
                        values[0], values[1], values[2], values[3], values[4], values[5], values[6],
                        values.Length > 7 ? (values[7], values[8]) : null,
                        values.Length > 9 ? (values[9], values[10], values[11], values[12]) : null);
                }).ToArray()));
    }

    /// <summary>The name of the animation and how far into it the fighter is.</summary>
    public static (string Name, int Tick) Choose(in BoxFighter fighter, int tick)
    {
        if (fighter.HitstunTicks > 0 && !fighter.Grounded)
        {
            var sinceHit = tick - fighter.HitTick;
            return fighter.HitPower >= Knockdown.TumblePower && sinceHit >= HurtTicks
                ? ("tumble", sinceHit - HurtTicks)
                : ("hurt", sinceHit);
        }

        // These wait at one tick of the move for as long as they have to, so they have pictures of their own.
        if (Combat.IsCharging(fighter) || Combat.IsResting(fighter))
            return (Moves.NameOf(fighter.Move) + "Hold", fighter.MotionTicks);
        if (fighter.AttackTicks > 0)
            return (Moves.NameOf(fighter.Move), fighter.AttackTicks);

        var ticks = fighter.MotionTicks;
        return fighter.Motion switch
        {
            Motion.Stand when fighter.Kind == FighterKind.Moss && ticks >= LoungeAfter => ticks < LoungeAfter + 20
                ? ("lieDown", ticks - LoungeAfter)
                : ("lounge", ticks - LoungeAfter - 20),
            Motion.Stand when fighter.Kind == FighterKind.Drill && ticks % CheckEvery >= CheckEvery - CheckTicks =>
                ("check", ticks % CheckEvery - (CheckEvery - CheckTicks)),
            Motion.Stand when IsStaring(fighter) => ("stare", ticks - StareAfter),
            Motion.Stand or Motion.Return => ("idle", ticks),
            Motion.Walk => ("walk", ticks),
            Motion.Dash => ("dash", ticks),
            Motion.Run => ("run", ticks),
            Motion.Skid => ("skid", ticks),
            Motion.Crouch => ("crouch", ticks),
            Motion.JumpSquat => ("squat", ticks),
            Motion.Landing => ("land", ticks),
            Motion.AttackLanding => ("land", ticks * 12 / Math.Max(1, fighter.LandingLag)),
            Motion.HeavyLanding => ("land", ticks * 12 / MovementRules.HeavyLandingTicks),
            Motion.Shield => ("shield", ticks),
            Motion.ShieldDrop => ("shieldDrop", ticks),
            Motion.Roll => ("dodgeRoll", ticks),
            Motion.SpotDodge => ("spotDodge", ticks),
            Motion.Broken => fighter.Grounded ? ("dizzy", ticks) : ("hurt", ticks),
            Motion.Hold => ("hold", ticks),
            Motion.Held => ("held", ticks),
            Motion.Release => ("release", ticks),
            Motion.AirDodge => ("airDodge", ticks),
            Motion.Helpless => ("helpless", ticks),
            Motion.LedgeHang => ("hang", ticks),
            Motion.LedgeClimb => ("climb", ticks),
            Motion.LedgeRoll => ("roll", ticks),
            Motion.LedgeAttack => ("ledgeAttack", ticks),
            Motion.Tumble => ("tumble", Math.Max(0, tick - fighter.HitTick - HurtTicks)),
            Motion.Down => ("down", ticks),
            Motion.Tech => ("tech", ticks),
            Motion.TechRoll => ("techRoll", ticks),
            Motion.GetUp => ("getUp", ticks),
            Motion.GetUpRoll => ("getUpRoll", ticks),
            Motion.GetUpAttack => ("getUpAttack", ticks),
            _ => InAir(fighter, tick),
        };
    }

    private static (string Name, int Tick) InAir(in BoxFighter fighter, int tick)
    {
        const int flipTicks = 20;
        if (fighter.AirJumpsUsed > 0 && tick - fighter.AirJumpTick < flipTicks)
            return ("airJump", tick - fighter.AirJumpTick);
        return fighter.Vel.Y > default(Fix) ? ("jump", fighter.MotionTicks) : ("fall", fighter.MotionTicks);
    }
}
