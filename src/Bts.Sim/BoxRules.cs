namespace Bts.Sim;

/// <summary>Tuning for the box fighting stage. Lengths are in units, speeds in units per tick.</summary>
public static class BoxRules
{
    public const int MaxPlayers = 8;

    /// <summary>The tick of an event that has not happened yet.</summary>
    public const int Never = -1;

    public const int BoxWidth = 40;
    public const int BoxHeight = 60;

    /// <summary>The floor is at y = 0 and reaches this far either side of x = 0.</summary>
    public const int FloorHalfWidth = 400;

    public const int RunSpeed = 6;
    public const int StickRange = 100;
    public const int JumpSpeed = 14;
    public static readonly Fix Gravity = Fix.Ratio(3, 4);
    public const int MaxFallSpeed = 14;

    public const int BoundaryX = 900;
    public const int BoundaryBottom = -500;
    public const int BoundaryTop = 900;

    /// <summary>Players spawn evenly spaced from minus this to plus this.</summary>
    public const int SpawnHalfWidth = 300;

    public const int AttackDuration = 12;
    public const int AttackFirstActiveTick = 3;
    public const int AttackLastActiveTick = 8;
    public const int AttackReach = 50;
    public const int AttackHeight = 40;

    public const int Damage = 10;
    public const int KnockbackBaseX = 6;
    public const int KnockbackDamagePerUnitX = 10;
    public const int KnockbackBaseY = 8;
    public const int KnockbackDamagePerUnitY = 20;
    public const int HitstunDuration = 15;

    /// <summary>A hit stops both sides for a moment, longer the more damaged the target is.</summary>
    public const int FreezeBase = 4;
    public const int FreezeDamagePerTick = 20;
    public const int FreezeMax = 12;
}
