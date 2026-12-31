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

    /// <summary>The current tick of the attack, counting from 1. Zero when not attacking.</summary>
    public int AttackTicks;

    /// <summary>Ticks of lost control still to come.</summary>
    public int HitstunTicks;

    public int Damage;
    public int Falls;

    /// <summary>One bit per player already hit by the current attack.</summary>
    public byte HitMask;
}
