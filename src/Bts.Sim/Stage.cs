namespace Bts.Sim;

/// <summary>A flat place to stand, centred on X.</summary>
public readonly record struct Surface(int X, int Y, int HalfWidth)
{
    public bool IsUnder(Fix x) => Fix.Abs(x - Fix.FromInt(X)) <= Fix.FromInt(HalfWidth);
}

/// <summary>The one stage so far: a solid floor with a ledge at each end, and three platforms over it.</summary>
public static class Stage
{
    /// <summary>The floor comes first. It is solid, and the others can be passed from below.</summary>
    public static readonly Surface[] Surfaces =
    [
        new(0, 0, BoxRules.FloorHalfWidth),
        new(-220, 100, 75),
        new(220, 100, 75),
        new(0, 200, 75),
    ];

    /// <summary>How thick the floor is.</summary>
    public const int FloorDepth = 120;
}
