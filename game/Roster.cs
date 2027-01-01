namespace Bts.Game;

/// <summary>Someone to play as.</summary>
/// <param name="Id">The name of the folder in game/fighters with their pictures.</param>
public sealed record Character(string Id, string Name);

public static class Roster
{
    /// <summary>Everyone there is, in the order of the select screen. A new character only has to be added here.</summary>
    public static readonly Character[] All =
    [
        new("base", "John Blanket Time"),
    ];
}
