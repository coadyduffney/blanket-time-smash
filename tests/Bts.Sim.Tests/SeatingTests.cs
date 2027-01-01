using Bts.Game;

namespace Bts.Sim.Tests;

public class SeatingTests
{
    [Fact]
    public void EveryoneHasTheirOwnColourAndYouGetTheOneYouChose()
    {
        for (var color = 0; color < Seating.Colors; color++)
            for (var bots = 0; bots < BoxRules.MaxPlayers; bots++)
            {
                var seats = Seating.WithBots(new FighterChoice(Roster.All[^1], color, bots), new Random(1));
                Assert.Equal(bots + 1, seats.Length);
                Assert.Equal(new Seat("You", Roster.All[^1], color), seats[0]);
                Assert.Equal(seats.Length, seats.Select(seat => seat.Color).Distinct().Count());
                Assert.Equal(seats.Length, seats.Select(seat => seat.Name).Distinct().Count());
                Assert.All(seats, seat => Assert.InRange(seat.Color, 0, Seating.Colors - 1));
            }
    }

    [Fact]
    public void EveryCharacterHasTheirOwnIdAndPictures()
    {
        Assert.Equal(Roster.All.Length, Roster.All.Select(character => character.Id).Distinct().Count());
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "BlanketTimeSmash.sln")))
            folder = folder.Parent;
        foreach (var character in Roster.All)
            foreach (var file in new[] { "sheet.png", "frames.json", "portrait.png", "winner.png" })
                Assert.True(File.Exists(Path.Combine(folder.FullName, "game", "fighters", character.Id, file)), $"{character.Name}: {file}");
    }
}
