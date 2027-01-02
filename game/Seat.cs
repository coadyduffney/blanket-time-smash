using Bts.Sim;

namespace Bts.Game;

/// <summary>Who plays in one place of a match, and what they look like.</summary>
/// <param name="Color">Which of the player colours they wear.</param>
public sealed record Seat(string Name, Character Character, int Color);

/// <summary>What was chosen on the select screen.</summary>
public sealed record FighterChoice(Character Character, int Color, int BotCount, StageId Stage = default);

public static class Seating
{
    /// <summary>How many colours there are. More than the players in a full match, so there is a choice.</summary>
    public const int Colors = 12;

    /// <summary>You first, as you chose, and then the bots as anyone, in the colours that are left.</summary>
    public static Seat[] WithBots(FighterChoice choice, Random random)
    {
        var left = Enumerable.Range(0, Colors).Where(color => color != choice.Color);
        return
        [
            new Seat("You", choice.Character, choice.Color),
            .. left.Take(choice.BotCount).Select((color, i) =>
                new Seat($"Bot {i + 1}", Roster.All[random.Next(Roster.All.Length)], color)),
        ];
    }
}
