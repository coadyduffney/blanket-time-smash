namespace Bts.Sim;

[Flags]
public enum Buttons : ushort
{
    None = 0,
    Jump = 1,
    Attack = 2,
    Shield = 4,

    /// <summary>Attacks like Attack with a flicked stick.</summary>
    Smash = 8,
    Grab = 16,
    Special = 32,

    /// <summary>Every button that a player can press.</summary>
    Playable = Jump | Attack | Shield | Smash | Grab | Special,

    /// <summary>Not a button: the player has dropped out.</summary>
    Gone = 0x8000,
}

/// <summary>One player's input for one tick. Stick axes range from -100 to 100.</summary>
public readonly record struct InputFrame(sbyte StickX, sbyte StickY, Buttons Buttons)
{
    public static InputFrame Neutral => default;
}
