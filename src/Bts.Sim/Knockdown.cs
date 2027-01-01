namespace Bts.Sim;

/// <summary>What a strong hit leads to: tumbling, and then a tech or lying on the floor. Times are in ticks.</summary>
public static class Knockdown
{
    /// <summary>Whoever is launched at least this fast tumbles.</summary>
    public const int TumblePower = 14;

    /// <summary>A press of shield at most this long before landing is a tech.</summary>
    public const int TechWindow = 20;

    /// <summary>Pressing shield again this soon is no tech, and makes them wait again.</summary>
    public const int TechLockoutTicks = 40;

    public const int TechTicks = 26;
    public const int TechRollTicks = 40;
    public const int TechSafeTo = 20;

    /// <summary>A tech roll goes this fast for this long.</summary>
    public const int RollSpeed = 5;
    public const int TechRollMoveTo = 30;

    /// <summary>How long someone who was knocked down can do nothing, and how long they can stay after that.</summary>
    public const int ThudTicks = 26;
    public const int LieTicks = 60;

    /// <summary>Whether attacks pass through the fighter.</summary>
    internal static bool IsSafe(in BoxFighter fighter) =>
        fighter.Motion is Motion.Tech or Motion.TechRoll && fighter.MotionTicks <= TechSafeTo;

    /// <summary>Opens and closes the time in which landing is a tech. Call it every tick, even while frozen.</summary>
    internal static void ReadShield(ref BoxFighter fighter)
    {
        if (fighter.TechTicks > 0) fighter.TechTicks--;
        if (fighter.TechLockout > 0) fighter.TechLockout--;
        if (fighter.ShieldAge > 0) return;

        if (fighter.TechLockout == 0) fighter.TechTicks = TechWindow + 1; // The tick of the landing counts as well.
        fighter.TechLockout = TechLockoutTicks;
    }

    /// <summary>A tumbling fighter touches the ground.</summary>
    internal static void Land(ref BoxFighter fighter, int tick)
    {
        fighter.HitstunTicks = 0;
        fighter.ShieldBuffer = 0;
        if (fighter.TechTicks == 0)
        {
            fighter.DownTick = tick;
            Movement.SetMotion(ref fighter, Motion.Down);
            return;
        }

        fighter.TechTicks = 0;
        fighter.TechTick = tick;
        fighter.Vel = default;
        if (fighter.TiltX == 0) Movement.SetMotion(ref fighter, Motion.Tech);
        else StartRoll(ref fighter, Motion.TechRoll);
    }

    /// <summary>Rolls go backwards, so that the fighter ends up facing where they came from.</summary>
    private static void StartRoll(ref BoxFighter fighter, Motion motion)
    {
        fighter.Facing = (sbyte)-Math.Sign(fighter.TiltX);
        Movement.SetMotion(ref fighter, motion);
    }

    /// <summary>For someone who tumbles and is no longer stunned. They drift until they do something.</summary>
    internal static void Tumble(ref BoxFighter fighter, int x, int y, int tick)
    {
        fighter.ShieldBuffer = 0; // Shield is for the landing here, and a press must not become a dodge later.
        bool acts = fighter.JumpBuffer > 0 && fighter.AirJumpsUsed < MovementRules.AirJumps
            || fighter.AttackBuffer > 0 || fighter.SmashBuffer > 0 || fighter.GrabBuffer > 0
            || fighter.SpecialBuffer > 0 || Movement.IsFlicked(fighter.TiltX, x);
        if (acts) Movement.SetMotion(ref fighter, Motion.Air);
        Movement.ControlInAir(ref fighter, x, y, tick);
    }

    /// <summary>For someone who is on the ground after tumbling.</summary>
    internal static void Control(ref BoxFighter fighter)
    {
        int length = fighter.Motion switch
        {
            Motion.Tech => TechTicks,
            Motion.TechRoll => TechRollTicks,
            _ => ThudTicks + LieTicks,
        };
        if (fighter.Motion == Motion.TechRoll && fighter.MotionTicks <= TechRollMoveTo)
            fighter.Vel = fighter.Vel with { X = Fix.FromInt(-fighter.Facing * RollSpeed) };
        else
            Movement.Slow(ref fighter, fighter.Motion == Motion.TechRoll ? Fix.FromInt(RollSpeed) : MovementRules.Friction);
        if (fighter.MotionTicks >= length) Movement.SetMotion(ref fighter, Motion.Stand);
    }
}
