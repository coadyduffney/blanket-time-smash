namespace Bts.Sim;

/// <summary>A flat place to stand, centred on X.</summary>
public readonly record struct Surface(int X, int Y, int HalfWidth)
{
    public bool IsUnder(Fix x) => Fix.Abs(x - Fix.FromInt(X)) <= Fix.FromInt(HalfWidth);
}

/// <summary>Where a match takes place. The order must be the same on every PC.</summary>
public enum StageId : byte
{
    Fort,
    DriveThru,
    Bog,
    Sauce,
    ThreeAm,
    Garage,
    PowShed,
    Arena,
    Colosseum,
    RingOfLaw,
    LumbyCastle,
    Wildy,
    PartyRoom,
}

/// <summary>
/// A solid floor at y = 0 with a ledge at each end, platforms over it, and the boundary around it. Lengths are in
/// units. Nothing on a stage moves.
/// </summary>
public sealed class Stage
{
    /// <summary>How thick the floor is.</summary>
    public const int FloorDepth = 120;

    /// <summary>How far the boundary is from the ends of the floor.</summary>
    private const int BoundaryMargin = 500;

    private const int SpawnMargin = 100;

    private static readonly Stage[] All =
    [
        new(400, [new(-220, 100, 75), new(220, 100, 75), new(0, 200, 75)]),
        new(390, [new(-235, 105, 95), new(235, 105, 95)]),
        new(400, [new(-245, 90, 85), new(0, 175, 65), new(240, 255, 75)]) { ReturnHeight = 380 },
        new(420, [new(0, 105, 130)]),
        new(380, []),
        new(410, [new(-265, 95, 80), new(70, 190, 150)]),
        new(350, [new(0, 100, 70), new(0, 205, 115)]),
        new(430, [new(-290, 100, 80), new(0, 100, 80), new(290, 100, 80)]),
        new(400, [new(0, 95, 90), new(-245, 190, 80), new(245, 190, 80)]),
        new(390, [new(0, 105, 210)]),
        new(450, [new(-305, 100, 90), new(-305, 205, 70), new(170, 100, 110)]),
        new(340, [new(-130, 100, 75), new(130, 195, 75)]),
        new(430, [new(-275, 100, 70), new(-95, 195, 65), new(95, 195, 65), new(275, 100, 70)]),
    ];

    private Stage(int floorHalfWidth, Surface[] platforms)
    {
        FloorHalfWidth = floorHalfWidth;
        FloorEdge = Fix.FromInt(floorHalfWidth);
        Surfaces = [new(0, 0, floorHalfWidth), .. platforms];
    }

    /// <summary>The floor comes first. It is solid, and the others can be passed from below.</summary>
    public Surface[] Surfaces { get; }

    /// <summary>The floor reaches this far either side of x = 0.</summary>
    public int FloorHalfWidth { get; }

    public Fix FloorEdge { get; }

    /// <summary>Whoever gets this far from x = 0 loses a life.</summary>
    public int BoundaryX => FloorHalfWidth + BoundaryMargin;

    public int BoundaryTop { get; private init; } = 700;

    /// <summary>Players spawn evenly spaced from minus this to plus this.</summary>
    public int SpawnHalfWidth => FloorHalfWidth - SpawnMargin;

    /// <summary>Whoever lost a life comes back on a small platform this high up, nearer to the centre.</summary>
    public int ReturnHeight { get; private init; } = 330;

    /// <summary>The narrowest place to stand on any stage.</summary>
    internal static int NarrowestHalfWidth => All.Min(stage => stage.Surfaces.Min(surface => surface.HalfWidth));

    public static Stage Get(StageId id) => All[(int)id];
}
