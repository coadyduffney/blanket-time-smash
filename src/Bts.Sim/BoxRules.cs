namespace Bts.Sim;

/// <summary>Tuning that is the same for every fighter and stage. Lengths are in units, speeds in units per tick.</summary>
public static class BoxRules
{
    public const int MaxPlayers = 8;

    /// <summary>The tick of an event that has not happened yet.</summary>
    public const int Never = -1;

    public const int BoxWidth = 40;
    public const int BoxHeight = 60;
    public const int CrouchHeight = 36;

    public const int StickRange = 100;

    /// <summary>Whoever falls this low loses a life. How far up and out they can get depends on the stage.</summary>
    public const int BoundaryBottom = -500;

    /// <summary>The platform of someone who comes back vanishes after this long, or as soon as they do something else.</summary>
    public const int ReturnTicks = 180;

    /// <summary>It ignores the controls for a moment, so that a last desperate press does not count.</summary>
    public const int ReturnPauseTicks = 20;

    /// <summary>How long nothing can hit them after that.</summary>
    public const int ReturnSafeTicks = 120;

    /// <summary>A stick that got all the way out this recently makes an attack a smash.</summary>
    public const int SmashFlickTicks = 4;
    public const int MaxChargeTicks = 60;

    /// <summary>How much a full charge adds to the damage.</summary>
    public const int ChargeDamagePercent = 40;

    public const int HitstunBase = 6;

    /// <summary>While stunned, fighters fall more slowly, so that they fly further.</summary>
    public static readonly Fix HitstunGravity = Fix.Ratio(1, 2);

    /// <summary>How far holding the stick can bend the flight after a hit.</summary>
    public const int InfluenceDegrees = 18;

    /// <summary>A hit stops both sides for a moment, longer for a stronger hit.</summary>
    public const int FreezeBase = 3;
    public const int FreezeMax = 13;

    /// <summary>A full shield. Blocking a hit costs this much per point of damage, and holding it costs some too.</summary>
    public const int ShieldMax = 6000;
    public const int ShieldCostPerDamage = 110;
    public const int ShieldDrain = 20;
    public const int ShieldRegrowth = 8;

    /// <summary>The bubble shrinks with what is left. Once it is smaller than the fighter, hits can get past it.</summary>
    public const int ShieldRadiusFull = 44;
    public const int ShieldRadiusEmpty = 16;

    /// <summary>A broken shield throws its owner up and leaves them dizzy.</summary>
    public const int BreakSpeed = 12;
    public const int BrokenTicks = 240;
}
