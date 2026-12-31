namespace Bts.Sim;

[Flags]
public enum Buttons : ushort
{
    None = 0,
    Jump = 1,
    Attack = 2,
    Gone = 0x8000,
}

/// <summary>One player's input for one tick. Stick axes range from -100 to 100.</summary>
public readonly record struct InputFrame(sbyte StickX, sbyte StickY, Buttons Buttons)
{
    public static InputFrame Neutral => default;
}
