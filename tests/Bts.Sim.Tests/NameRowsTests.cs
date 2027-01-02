using System.Numerics;
using Bts.Game;

namespace Bts.Sim.Tests;

public class NameRowsTests
{
    private static int[] Choose(Vector2?[] places, int first = 0)
    {
        var rows = new int[places.Length];
        NameRows.Choose(places, [.. Enumerable.Repeat(60f, places.Length)], first, rows);
        return rows;
    }

    [Fact]
    public void NamesApartStayWhereTheyAre() =>
        Assert.Equal([0, 0, 0], Choose([new(100, 50), new(200, 50), new(300, 50)]));

    [Theory, InlineData(0), InlineData(1)]
    public void ANameThatWouldCoverAnotherMovesUp(int first)
    {
        var rows = Choose([new(100, 50), new(100, 50)], first);
        Assert.Equal((0, 1), (rows[first], rows[1 - first]));
    }

    [Fact]
    public void ANameBelowAnotherCountsToo() => Assert.Equal([0, 2], Choose([new(100, 50), new(110, 62)]));

    [Fact]
    public void NoNameMovesMoreThanThreeRows()
    {
        for (int first = 0; first < 8; first++)
        {
            var rows = Choose([.. Enumerable.Repeat<Vector2?>(new Vector2(100, 50), 8)], first);
            Assert.Equal(0, rows[first]);
            Assert.All(rows, row => Assert.InRange(row, 0, 3));
            Assert.Equal(4, rows.Distinct().Count());
        }
    }

    [Fact]
    public void SomeoneWithoutANameTakesNoRoom() => Assert.Equal(0, Choose([new(100, 50), null, new(200, 50)], first: 1)[2]);
}
