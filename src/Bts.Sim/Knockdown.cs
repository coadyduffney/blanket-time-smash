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

    public const int GetUpTicks = 30;
    public const int GetUpSafeTo = 22;
    public const int GetUpRollTicks = 35;
    public const int GetUpRollSafeTo = 20;
    public const int GetUpAttackSafeTo = 16;
    public const int GetUpRollMoveFrom = 3;
    public const int GetUpRollMoveTo = 28;

    /// <summary>A hit for less than this does not launch someone who lies down: it only forces them up.</summary>
    public const int ResetDamage = 7;
    public const int ResetTicks = 13;

    /// <summary>Whether attacks pass through the fighter.</summary>
    internal static bool IsSafe(in BoxFighter fighter) =>
        fighter.Motion switch
        {
            Motion.Tech or Motion.TechRoll => fighter.MotionTicks <= TechSafeTo,
            Motion.GetUp => fighter.MotionTicks <= GetUpSafeTo,
            Motion.GetUpRoll => fighter.MotionTicks <= GetUpRollSafeTo,
            Motion.GetUpAttack => fighter.MotionTicks <= GetUpAttackSafeTo,
            _ => false,
        };

    /// <summary>Whether the fighter is on the ground after tumbling, and not back in control yet.</summary>
    internal static bool IsRecovering(in BoxFighter fighter) =>
        fighter.Motion is Motion.Down or Motion.Tech or Motion.TechRoll
            or Motion.GetUp or Motion.GetUpRoll or Motion.GetUpAttack;

    /// <summary>How tall someone who lies down is.</summary>
    public static int LyingHeight(FighterKind kind) => Bodies.Get(kind).CrouchHeight * 2 / 3;

    /// <summary>Whether a hit is too weak to launch this fighter off the floor. That works once per knockdown.</summary>
    internal static bool OnlyForcesUp(in BoxFighter fighter, int damage) =>
        fighter.Motion == Motion.Down && !fighter.MustGetUp && damage < ResetDamage;

    internal static void ForceUp(ref BoxFighter fighter)
    {
        Movement.SetMotion(ref fighter, Motion.Down);
        fighter.MustGetUp = true;
        fighter.HitPower = 0;
    }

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
            fighter.MustGetUp = false;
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
    internal static void Control(ref BoxFighter fighter, int x, int y, int tick)
    {
        if (fighter.Motion == Motion.Down)
        {
            Movement.Slow(ref fighter, MovementRules.Friction);
            ChooseHowToGetUp(ref fighter, x, y, tick);
            return;
        }

        (int length, int from, int to) = fighter.Motion switch
        {
            Motion.Tech => (TechTicks, 0, -1),
            Motion.TechRoll => (TechRollTicks, 1, TechRollMoveTo),
            Motion.GetUpRoll => (GetUpRollTicks, GetUpRollMoveFrom, GetUpRollMoveTo),
            Motion.GetUpAttack => (Moves.Get(MoveId.GetUpAttack, fighter.Kind).Ticks, 0, -1),
            _ => (GetUpTicks, 0, -1),
        };
        bool isRoll = to > 0;
        bool moves = fighter.MotionTicks >= from && fighter.MotionTicks <= to;
        if (isRoll) fighter.Vel = fighter.Vel with { X = moves ? Fix.FromInt(-fighter.Facing * RollSpeed) : default };
        else Movement.Slow(ref fighter, MovementRules.Friction);
        if (fighter.MotionTicks >= length) Movement.SetMotion(ref fighter, Motion.Stand);
    }

    private static void ChooseHowToGetUp(ref BoxFighter fighter, int x, int y, int tick)
    {
        if (fighter.MustGetUp)
        {
            if (fighter.MotionTicks >= ResetTicks) GetUp(ref fighter);
            return;
        }
        if (fighter.MotionTicks < ThudTicks) return;

        if (fighter.AttackBuffer > 0 || fighter.SmashBuffer > 0 || fighter.SpecialBuffer > 0)
        {
            fighter.AttackBuffer = fighter.SmashBuffer = fighter.SpecialBuffer = 0;
            Movement.SetMotion(ref fighter, Motion.GetUpAttack);
            Combat.Start(ref fighter, MoveId.GetUpAttack, tick);
        }
        else if (Math.Abs(x) >= MovementRules.FullZone && Math.Abs(x) >= Math.Abs(y))
            StartRoll(ref fighter, Motion.GetUpRoll);
        else if (y >= MovementRules.FullZone || fighter.JumpBuffer > 0 || fighter.ShieldBuffer > 0
            || fighter.MotionTicks >= ThudTicks + LieTicks)
            GetUp(ref fighter);
    }

    private static void GetUp(ref BoxFighter fighter)
    {
        fighter.MustGetUp = false;
        fighter.JumpBuffer = fighter.ShieldBuffer = 0;
        Movement.SetMotion(ref fighter, Motion.GetUp);
    }
}
