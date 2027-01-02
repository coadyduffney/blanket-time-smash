namespace Bts.Game;

/// <summary>What a press did to a <see cref="HandToken"/>.</summary>
public enum TokenMove
{
    None,
    Placed,
    Taken,
}

/// <summary>
/// The token that says which fighter a player has. It is either in their hand or on the tile of a fighter, and while
/// it lies on one, the player is ready.
/// </summary>
/// <param name="tile">The place in the roster where it lies at the start. Null if it is in the hand.</param>
public sealed class HandToken(int? tile = null)
{
    /// <summary>The tile it lies on. Null while it is in the hand.</summary>
    public int? Tile { get; private set; } = tile;

    public bool IsHeld => Tile is null;

    /// <summary>The hand presses somewhere.</summary>
    /// <param name="tile">The tile under the hand, if any.</param>
    /// <param name="isOnToken">Whether the hand is over the token where it lies.</param>
    public TokenMove Press(int? tile, bool isOnToken)
    {
        if (!IsHeld && isOnToken)
        {
            Tile = null;
            return TokenMove.Taken;
        }

        if (tile is null || tile == Tile)
            return TokenMove.None;

        // Pressing on another fighter moves the token there at once, which saves a mouse two trips.
        Tile = tile;
        return TokenMove.Placed;
    }

    /// <summary>Calls the token back into the hand from wherever it lies.</summary>
    /// <returns>Whether it was somewhere else.</returns>
    public bool TakeBack()
    {
        if (IsHeld)
            return false;

        Tile = null;
        return true;
    }
}
