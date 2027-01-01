namespace Bts.Sim;

/// <summary>
/// Everything about one box. It holds only values, so copying the struct copies the fighter.
/// A new field must also be added to <see cref="MatchState.Checksum"/>.
/// </summary>
public struct BoxFighter
{
    /// <summary>The centre of the feet.</summary>
    public FixVec2 Pos;
    public FixVec2 Vel;

    /// <summary>1 faces right, -1 faces left.</summary>
    public sbyte Facing;

    public bool Active;
    public bool Grounded;

    /// <summary>Whether the button was down last tick, so that only a new press counts.</summary>
    public bool JumpHeld;
    public bool AttackHeld;
    public bool ShieldHeld;

    /// <summary>Ticks for which the latest press still counts, if nothing has used it yet.</summary>
    public int JumpBuffer;
    public int AttackBuffer;
    public int ShieldBuffer;

    /// <summary>How long the stick has been held to one side, as a negative number for left and down.</summary>
    public int TiltX;
    public int TiltY;

    public Motion Motion;

    /// <summary>Ticks since the motion started.</summary>
    public int MotionTicks;

    public int AirJumpsUsed;
    public bool FastFalling;

    /// <summary>Ticks until a ledge can be grabbed again.</summary>
    public int LedgeCooldown;

    /// <summary>Ledge grabs since last touching the ground. It stops counting at two.</summary>
    public int LedgeGrabs;

    /// <summary>The current tick of the attack, counting from 1. Zero when not attacking.</summary>
    public int AttackTicks;

    /// <summary>Ticks of lost control still to come.</summary>
    public int HitstunTicks;

    public int Damage;
    public int Falls;

    /// <summary>One bit per player already hit by the current attack.</summary>
    public byte HitMask;

    /// <summary>Ticks of standing still after a hit, for the one who hit as well, still to come.</summary>
    public int FreezeTicks;

    // When each thing last happened. The rules never read these: they are for sounds and effects.
    public int SwingTick;
    public int HitTick;

    /// <summary>Who landed the hit at <see cref="HitTick"/>.</summary>
    public sbyte HitBy;

    public int JumpTick;
    public int AirJumpTick;
    public int DashTick;
    public int DodgeTick;
    public int LedgeTick;
    public int LandTick;
    public int FallTick;
}
