using System.Numerics;
using Bts.Game;

namespace Bts.Sim.Tests;

public class BubbleLayoutTests
{
    private static Vector2[] Place(Vector2?[] middles, int first = 0)
    {
        var places = new Vector2[middles.Length];
        BubbleLayout.Place(middles, first, places);
        return places;
    }

    private static Vector2?[] Eight(float x, float y) => [.. Enumerable.Repeat<Vector2?>(new Vector2(x, y), 8)];

    private static void AssertApart(Vector2[] places)
    {
        foreach (var place in places)
        {
            bool onSide = place.X is 58 or 1222 && place.Y is >= 158 and <= 542;
            bool onTopOrBottom = place.Y is 158 or 542 && place.X is >= 58 and <= 1222;
            Assert.True(onSide || onTopOrBottom, $"{place} is not at the edge");
        }

        for (int a = 0; a < places.Length; a++)
            for (int b = 0; b < a; b++)
                Assert.True(Vector2.Distance(places[a], places[b]) >= 98, $"{places[a]} covers {places[b]}");
    }

    [Fact]
    public void SomeoneAtTheEdgeDoesNotFlicker()
    {
        Assert.True(BubbleLayout.IsOut(new(-1, 300), wasOut: false));
        Assert.True(BubbleLayout.IsOut(new(10, 300), wasOut: true));
        Assert.False(BubbleLayout.IsOut(new(21, 300), wasOut: true));
        Assert.False(BubbleLayout.IsOut(new(10, 300), wasOut: false));
    }

    [Theory]
    [InlineData(1281, 300, true), InlineData(1279, 300, false), InlineData(600, -1, true), InlineData(600, 1, false)]
    [InlineData(600, 651, true), InlineData(600, 649, false)]
    public void EveryEdgeCounts(float x, float y, bool expected) =>
        Assert.Equal(expected, BubbleLayout.IsOut(new(x, y), wasOut: false));

    [Theory]
    [InlineData(1500, 300, 1222, 300), InlineData(-90, 300, 58, 300), InlineData(640, -200, 640, 158), InlineData(600, 900, 600, 542)]
    public void TheBubbleIsNearestToTheFighter(float x, float y, float expectedX, float expectedY) =>
        Assert.Equal(new Vector2(expectedX, expectedY), Place([new Vector2(x, y)])[0]);

    [Fact]
    public void BubblesNeverCoverEachOther()
    {
        AssertApart(Place(Eight(1500, 300)));
        AssertApart(Place(Eight(1500, -300)));
        AssertApart(Place(Eight(-300, 900)));
        var random = new Random(5);
        for (int i = 0; i < 1000; i++)
        {
            var middles = new Vector2?[8];
            for (int player = 0; player < 8; player++)
            {
                Vector2 middle;
                do middle = new(random.Next(-600, 1900), random.Next(-600, 1400));
                while (!BubbleLayout.IsOut(middle, wasOut: false));
                middles[player] = middle;
            }
            AssertApart(Place(middles, random.Next(8)));
        }
    }

    [Fact]
    public void YoursKeepsItsPlace()
    {
        for (int first = 0; first < 8; first++)
            Assert.Equal(new Vector2(1222, 300), Place(Eight(1500, 300), first)[first]);
    }

    [Fact]
    public void SomeoneOnTheScreenTakesNoRoom() =>
        Assert.Equal(new Vector2(1222, 300), Place([null, new Vector2(1500, 300), null])[1]);

    [Theory, InlineData(0, 46), InlineData(0.5, 38), InlineData(1, 30)]
    public void BubblesShrinkOnTheWayOut(float howFarOut, float expected) =>
        Assert.Equal(expected, BubbleLayout.RadiusAt(howFarOut), 0.001f);
}
