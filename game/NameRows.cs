using System.Numerics;

namespace Bts.Game;

/// <summary>Moves names up that would cover each other when fighters stand close together.</summary>
internal static class NameRows
{
    /// <summary>In pixels.</summary>
    public const float RowHeight = 18;
    public const int MostRows = 3;

    /// <param name="places">The middle of each name's baseline on the screen. Null is someone without a name.</param>
    /// <param name="first">Whose name never moves.</param>
    /// <param name="rows">Gets how many rows to move each name up.</param>
    public static void Choose(ReadOnlySpan<Vector2?> places, ReadOnlySpan<float> widths, int first, Span<int> rows)
    {
        rows.Clear();
        Span<int> placed = stackalloc int[places.Length];
        var count = 0;
        for (var turn = -1; turn < places.Length; turn++)
        {
            var player = turn < 0 ? first : turn;
            if (turn == first || places[player] is null)
                continue;

            while (rows[player] < MostRows && CoversAnother(player, places, widths, rows, placed[..count]))
                rows[player]++;
            placed[count++] = player;
        }
    }

    private static bool CoversAnother(
        int player, ReadOnlySpan<Vector2?> places, ReadOnlySpan<float> widths, ReadOnlySpan<int> rows, ReadOnlySpan<int> placed)
    {
        foreach (var other in placed)
        {
            var apart = places[player]!.Value - places[other]!.Value - new Vector2(0, (rows[player] - rows[other]) * RowHeight);
            if (Math.Abs(apart.X) < (widths[player] + widths[other]) / 2 && Math.Abs(apart.Y) < RowHeight)
                return true;
        }

        return false;
    }
}
