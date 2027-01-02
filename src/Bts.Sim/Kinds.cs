namespace Bts.Sim;

/// <summary>Who a fighter is, as far as the rules care. The order must be the same on every PC.</summary>
public enum FighterKind : byte
{
    John,
    Meatball,
    Anne,
    Moss,
    Drill,
    Gnome,
    Bert,
    Lollzy,
}

/// <summary>
/// The body of a character and how it moves. Lengths are in units and speeds in units per tick. What is not set
/// is as in <see cref="BoxRules"/> and <see cref="MovementRules"/>.
/// </summary>
public sealed record Body
{
    public int Width { get; init; } = BoxRules.BoxWidth;
    public int Height { get; init; } = BoxRules.BoxHeight;
    public int CrouchHeight { get; init; } = BoxRules.CrouchHeight;

    /// <summary>Hits launch someone of weight 125 only four fifths as fast as someone of weight 100.</summary>
    public int Weight { get; init; } = 100;

    /// <summary>How far in front of them someone they hold is.</summary>
    public int HoldDistance { get; init; } = 32;

    public Fix WalkSpeed { get; init; } = MovementRules.WalkSpeed;
    public int DashSpeed { get; init; } = MovementRules.DashSpeed;
    public Fix RunSpeed { get; init; } = Fix.FromInt(MovementRules.RunSpeed);
    public int FullHopSpeed { get; init; } = MovementRules.FullHopSpeed;
    public int ShortHopSpeed { get; init; } = MovementRules.ShortHopSpeed;
    public int AirJumpSpeed { get; init; } = MovementRules.AirJumpSpeed;
    public int LedgeJumpSpeed { get; init; } = MovementRules.LedgeJumpSpeed;
    public Fix Gravity { get; init; } = MovementRules.Gravity;
    public int FallSpeed { get; init; } = MovementRules.FallSpeed;
    public int FastFallSpeed { get; init; } = MovementRules.FastFallSpeed;
    public int AirSpeed { get; init; } = MovementRules.AirSpeed;
    public Fix AirAcceleration { get; init; } = MovementRules.AirAcceleration;
}

/// <summary>The body of every character. Their moves are in <see cref="Moves"/>.</summary>
public static class Bodies
{
    private static readonly Body[] All =
    [
        new(),
        new()
        {
            Width = 56,
            Height = 64,
            CrouchHeight = 46,
            Weight = 125,
            HoldDistance = 46,
            WalkSpeed = Fix.FromInt(3),
            DashSpeed = 7,
            RunSpeed = Fix.Ratio(11, 2),
            FullHopSpeed = 15,
            ShortHopSpeed = 10,
            AirJumpSpeed = 14,
            LedgeJumpSpeed = 15,
            Gravity = Fix.Ratio(9, 10),
            FallSpeed = 14,
            FastFallSpeed = 20,
            AirSpeed = 5,
            AirAcceleration = Fix.Ratio(2, 5),
        },
        new()
        {
            Width = 36,
            Height = 54,
            CrouchHeight = 36,
            Weight = 80,
            HoldDistance = 30,
            WalkSpeed = Fix.Ratio(5, 2),
            DashSpeed = 6,
            RunSpeed = Fix.FromInt(5),
            Gravity = Fix.Ratio(7, 10),
            FallSpeed = 10,
            FastFallSpeed = 16,
            AirSpeed = 5,
        },
        new()
        {
            Width = 38,
            Height = 66,
            CrouchHeight = 40,
            HoldDistance = 34,
            WalkSpeed = Fix.Ratio(5, 2),
            DashSpeed = 7,
            RunSpeed = Fix.Ratio(11, 2),
            FullHopSpeed = 12,
            ShortHopSpeed = 8,
            AirJumpSpeed = 11,
            LedgeJumpSpeed = 12,
            Gravity = Fix.Ratio(1, 2),
            FallSpeed = 8,
            FastFallSpeed = 14,
            AirSpeed = 5,
            AirAcceleration = Fix.Ratio(7, 20),
        },
        new()
        {
            Width = 42,
            Weight = 118,
            HoldDistance = 36,
            WalkSpeed = Fix.FromInt(3),
            DashSpeed = 7,
            RunSpeed = Fix.FromInt(6),
            Gravity = Fix.Ratio(4, 5),
            FallSpeed = 13,
            FastFallSpeed = 19,
        },
        new()
        {
            Width = 34,
            Height = 50,
            CrouchHeight = 34,
            Weight = 76,
            HoldDistance = 30,
            DashSpeed = 9,
            RunSpeed = Fix.FromInt(8),
        },
        new()
        {
            Width = 46,
            Height = 52,
            CrouchHeight = 38,
            Weight = 122,
            HoldDistance = 38,
            WalkSpeed = Fix.FromInt(3),
            DashSpeed = 7,
            RunSpeed = Fix.Ratio(11, 2),
            Gravity = Fix.Ratio(17, 20),
            FallSpeed = 14,
            FastFallSpeed = 20,
            AirSpeed = 5,
        },
        new()
        {
            Width = 38,
            Height = 62,
            CrouchHeight = 40,
            Weight = 98,
            HoldDistance = 34,
            RunSpeed = Fix.FromInt(7),
        },
    ];

    public static Body Get(FighterKind kind) => All[(int)kind];
}
