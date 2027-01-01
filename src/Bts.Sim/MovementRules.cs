namespace Bts.Sim;

/// <summary>Tuning for movement. Lengths are in units, speeds in units per tick, times in ticks.</summary>
public static class MovementRules
{
    // Stick positions, out of BoxRules.StickRange.
    public const int TiltZone = 25;
    public const int CrouchZone = 60;
    public const int FullZone = 80;

    /// <summary>A stick that gets all the way out within this time counts as flicked.</summary>
    public const int FlickTicks = 3;

    /// <summary>A button pressed slightly too early still works once it can.</summary>
    public const int BufferTicks = 5;

    public static readonly Fix WalkSpeed = Fix.Ratio(7, 2);
    public static readonly Fix WalkAcceleration = Fix.Ratio(1, 2);
    public static readonly Fix Friction = Fix.FromInt(1);
    public const int DashSpeed = 8;
    public const int DashMinTicks = 6;
    public const int DashTicks = 11;
    public const int RunSpeed = 7;
    public const int SkidTicks = 7;

    public const int JumpSquatTicks = 3;
    public const int FullHopSpeed = 14;
    public const int ShortHopSpeed = 9;
    public const int AirJumpSpeed = 13;
    public const int AirJumps = 1;

    /// <summary>What a fully held stick adds to the sideways speed of a jump.</summary>
    public const int JumpPush = 2;

    public static readonly Fix Gravity = Fix.Ratio(3, 4);
    public const int FallSpeed = 12;
    public const int FastFallSpeed = 18;
    public const int AirSpeed = 6;
    public static readonly Fix AirAcceleration = Fix.Ratio(9, 20);
    public static readonly Fix AirFriction = Fix.Ratio(1, 10);

    public const int AirDodgeSpeed = 13;

    /// <summary>Each tick of the glide loses one part in this many of its speed.</summary>
    public const int AirDodgeSlowdown = 10;
    public const int AirDodgeGlideTicks = 20;
    public const int AirDodgeTicks = 28;
    public const int AirDodgeSafeFrom = 2;
    public const int AirDodgeSafeTo = 18;

    public const int LandingTicks = 2;

    /// <summary>A press of shield at most this long before landing in an air attack halves the delay.</summary>
    public const int CancelWindow = 7;
    public const int ShieldAgeMax = 60;

    /// <summary>How long lowering the shield takes. Only a jump can cut it short.</summary>
    public const int ShieldDropTicks = 7;

    public const int RollTicks = 30;
    public const int RollSpeed = 8;
    public const int RollMoveFrom = 4;
    public const int RollMoveTo = 23;
    public const int RollSafeFrom = 4;
    public const int RollSafeTo = 20;

    public const int SpotDodgeTicks = 24;
    public const int SpotDodgeSafeFrom = 2;
    public const int SpotDodgeSafeTo = 16;

    /// <summary>Landing from an air dodge. It slides, which is what makes a wavedash.</summary>
    public const int HeavyLandingTicks = 10;
    public static readonly Fix SlideFriction = Fix.Ratio(1, 2);

    /// <summary>How far beside a platform a vine can still take hold of its end.</summary>
    public const int VineGrip = 15;

    /// <summary>How far beside the edge a fighter can be to grab it, and where their feet must be.</summary>
    public const int LedgeReach = 50;
    public const int LedgeFeetTop = -10;
    public const int LedgeFeetBottom = -95;

    public const int HangDepth = 52;
    public const int HangMinTicks = 8;
    public const int HangMaxTicks = 300;
    public const int HangSafeTicks = 30;
    public const int LedgeCooldownTicks = 20;
    public const int LedgeJumpSpeed = 14;
    public const int ClimbTicks = 20;
    public const int ClimbDistance = 25;
    public const int LedgeRollTicks = 30;
    public const int LedgeRollDistance = 130;
    public const int LedgeAttackClimbTicks = 14;
    public const int LedgeAttackDistance = 45;
}
