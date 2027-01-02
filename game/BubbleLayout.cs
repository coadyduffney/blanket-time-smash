using System.Numerics;

namespace Bts.Game;

/// <summary>Where the bubbles for fighters off the screen go. Everything is in pixels on the screen.</summary>
internal static class BubbleLayout
{
    /// <summary>The radius of a bubble when its fighter leaves the screen, and at the blast zone.</summary>
    public const float Largest = 46;
    public const float Smallest = 30;
    public const float Gap = 6;

    /// <summary>How far back on the screen someone must be to lose their bubble. Without it, bubbles flicker.</summary>
    public const float ComeBack = 20;

    private const float ScreenWidth = 1280;

    /// <summary>The damage panels hide what is lower.</summary>
    private const float ScreenBottom = 650;

    /// <summary>Bubbles sit on the edge of this area, clear of the controls, the clock and the damage panels.</summary>
    private static readonly Vector2 Corner = new(58, 158);
    private static readonly Vector2 Size = new(1164, 384);

    private const float Step = 4;

    /// <param name="middle">The middle of the fighter.</param>
    /// <param name="wasOut">Whether they have a bubble already.</param>
    public static bool IsOut(Vector2 middle, bool wasOut)
    {
        var margin = wasOut ? ComeBack : 0;
        return middle.X < margin || middle.X > ScreenWidth - margin || middle.Y < margin || middle.Y > ScreenBottom - margin;
    }

    public static float RadiusAt(float howFarOut) => Largest + (Smallest - Largest) * howFarOut;

    /// <summary>Puts each bubble as near to its fighter as it can without covering another.</summary>
    /// <param name="middles">Where the fighters are. Null is someone without a bubble.</param>
    /// <param name="first">Whose bubble never makes room for the others.</param>
    /// <param name="places">Gets the centres.</param>
    public static void Place(ReadOnlySpan<Vector2?> middles, int first, Span<Vector2> places)
    {
        Span<int> placed = stackalloc int[middles.Length];
        var count = 0;
        for (var turn = -1; turn < middles.Length; turn++)
        {
            var player = turn < 0 ? first : turn;
            if (turn == first || middles[player] is not { } middle)
                continue;

            places[player] = FindRoom(AlongEdge(Vector2.Clamp(middle, Corner, Corner + Size)), places, placed[..count]);
            placed[count++] = player;
        }
    }

    private static Vector2 FindRoom(float wanted, ReadOnlySpan<Vector2> places, ReadOnlySpan<int> placed)
    {
        for (var offset = 0f; offset <= Size.X + Size.Y; offset += Step)
        {
            if (IsFree(AtEdge(wanted + offset), places, placed))
                return AtEdge(wanted + offset);
            if (IsFree(AtEdge(wanted - offset), places, placed))
                return AtEdge(wanted - offset);
        }

        return AtEdge(wanted); // Does not happen: the edge has room for far more than eight.
    }

    private static bool IsFree(Vector2 place, ReadOnlySpan<Vector2> places, ReadOnlySpan<int> placed)
    {
        foreach (var other in placed)
        {
            if (Vector2.Distance(place, places[other]) < 2 * Largest + Gap)
                return false;
        }

        return true;
    }

    /// <summary>How far along the edge a place on it is, clockwise from the top left corner.</summary>
    private static float AlongEdge(Vector2 place)
    {
        var (x, y) = (place.X - Corner.X, place.Y - Corner.Y);
        if (y <= 0) return x;
        if (x >= Size.X) return Size.X + y;
        return y >= Size.Y ? 2 * Size.X + Size.Y - x : 2 * (Size.X + Size.Y) - y;
    }

    private static Vector2 AtEdge(float along)
    {
        var length = 2 * (Size.X + Size.Y);
        along = (along % length + length) % length;
        if (along <= Size.X) return Corner + new Vector2(along, 0);
        along -= Size.X;
        if (along <= Size.Y) return Corner + new Vector2(Size.X, along);
        along -= Size.Y;
        return along <= Size.X
            ? Corner + new Vector2(Size.X - along, Size.Y)
            : Corner + new Vector2(0, Size.X + Size.Y - along);
    }
}
