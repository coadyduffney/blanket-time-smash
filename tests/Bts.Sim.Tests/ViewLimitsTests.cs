using Bts.Game;

namespace Bts.Sim.Tests;

public class ViewLimitsTests
{
    public static TheoryData<StageId> Stages => new(Enum.GetValues<StageId>());

    [Fact]
    public void TheFortHasTheLimitsOfTheDesign() =>
        Assert.Equal(new ViewLimits(650, -350, 440), ViewLimits.Of(Stage.Get(StageId.Fort)));

    [Theory, MemberData(nameof(Stages))]
    public void EveryStageIsInView(StageId id)
    {
        var stage = Stage.Get(id);
        var limits = ViewLimits.Of(stage);
        Assert.All(stage.Surfaces, surface =>
        {
            Assert.True(Math.Abs(surface.X) + surface.HalfWidth <= limits.Side);
            Assert.True(surface.Y + 150 <= limits.Top);
        });
        Assert.True(stage.ReturnHeight + 110 <= limits.Top);
        Assert.True(limits.Side < stage.BoundaryX && limits.Top < stage.BoundaryTop && limits.Bottom > BoxRules.BoundaryBottom);
    }

    [Theory]
    [InlineData(0, 0, 0), InlineData(650, 0, 0), InlineData(775, 0, 0.5), InlineData(-775, 0, 0.5)]
    [InlineData(900, 0, 1), InlineData(2000, 0, 1), InlineData(0, 440, 0), InlineData(0, 570, 0.5)]
    [InlineData(0, -350, 0), InlineData(0, -425, 0.5), InlineData(775, 700, 1)]
    public void HowFarOutGrowsFromTheLimitToTheBlastZone(float x, float y, float expected)
    {
        var stage = Stage.Get(StageId.Fort);
        Assert.Equal(expected, ViewLimits.Of(stage).HowFarOut(x, y, stage), 0.001f);
    }

    [Theory]
    [InlineData(0, 0, 0, 0), InlineData(600, 0, 150, 0), InlineData(-600, 0, -150, 0)]
    [InlineData(0, 400, 0, 140), InlineData(0, -400, 0, -50)]
    public void TheViewStaysWithinTheLimits(float x, float y, float expectedX, float expectedY) =>
        Assert.Equal((expectedX, expectedY), new ViewLimits(650, -350, 440).Hold(x, y, halfWidth: 500, halfHeight: 300));

    [Fact]
    public void AViewWiderThanTheLimitsIsInTheMiddle() =>
        Assert.Equal((0, 45), new ViewLimits(650, -350, 440).Hold(600, 300, halfWidth: 700, halfHeight: 450));
}
