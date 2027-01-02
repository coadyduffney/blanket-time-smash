using Bts.Sim;

namespace Bts.Game;

/// <summary>Someone to play as.</summary>
/// <param name="Id">The name of the folder in game/fighters with their pictures.</param>
/// <param name="Kind">Whose body and moves they have.</param>
public sealed record Character(string Id, string Name, FighterKind Kind);

public static class Roster
{
    /// <summary>Everyone there is, in the order of the select screen. A new character only has to be added here.</summary>
    public static readonly Character[] All =
    [
        new("base", "John Blanket Time", FighterKind.John),
        new("meatball", "Meatball with Glasses", FighterKind.Meatball),
        new("anne", "Anne", FighterKind.Anne),
        new("moss", "Moss Guy", FighterKind.Moss),
        new("drill", "Drill Bit", FighterKind.Drill),
        new("gnome", "Dank Gnome", FighterKind.Gnome),
        new("bert", "Bert BaldBeard", FighterKind.Bert),
        new("lollzy", "Lollzy", FighterKind.Lollzy),
    ];
}
