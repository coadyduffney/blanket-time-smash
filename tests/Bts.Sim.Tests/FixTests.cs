namespace Bts.Sim.Tests;

public class FixTests
{
    [Fact] public void MultipliesFractions() => Assert.Equal(Fix.Ratio(3, 4), Fix.Ratio(3, 2) * Fix.Ratio(1, 2));
    [Fact] public void DividesNegatives() => Assert.Equal(Fix.Ratio(-5, 2), Fix.FromInt(-5) / Fix.FromInt(2));
    [Fact] public void InexactNegativeMultiplyRoundsDown() =>
        Assert.Equal(-1, (Fix.FromRaw(-1) * Fix.Ratio(1, 2)).Raw);
    [Fact] public void InexactNegativeDivideRoundsTowardZero() =>
        Assert.Equal(-21845, (Fix.FromInt(-1) / Fix.FromInt(3)).Raw);
    [Fact] public void FloorsNegatives() => Assert.Equal(-2, Fix.Ratio(-3, 2).ToIntFloor());
    [Fact] public void LargeStageValuesDoNotOverflow() =>
        Assert.Equal(Fix.FromInt(25_000_000), Fix.FromInt(5000) * Fix.FromInt(5000));

    [Fact]
    public void RawHasSixteenFractionalBits()
    {
        Assert.Equal(65536, Fix.FromInt(1).Raw);
        Assert.Equal(Fix.Ratio(1, 2), Fix.FromRaw(32768));
    }

    [Fact]
    public void AddsSubtractsAndNegates()
    {
        Assert.Equal(Fix.FromInt(5), Fix.FromInt(2) + Fix.FromInt(3));
        Assert.Equal(Fix.FromInt(-1), Fix.FromInt(2) - Fix.FromInt(3));
        Assert.Equal(Fix.FromInt(-2), -Fix.FromInt(2));
    }

    [Fact]
    public void Compares()
    {
        Fix low = Fix.FromInt(-1), high = Fix.Ratio(1, 2), same = Fix.FromInt(-1);
        Assert.True(low < high);
        Assert.True(high > low);
        Assert.True(low <= same);
        Assert.True(low >= same);
        Assert.True(low == same);
        Assert.True(low != high);
    }

    [Fact]
    public void AbsMinMaxClamp()
    {
        Fix one = Fix.FromInt(1), two = Fix.FromInt(2), three = Fix.FromInt(3);
        Assert.Equal(two, Fix.Abs(-two));
        Assert.Equal(two, Fix.Abs(two));
        Assert.Equal(one, Fix.Min(two, one));
        Assert.Equal(two, Fix.Max(two, one));
        Assert.Equal(one, Fix.Clamp(-three, one, two));
        Assert.Equal(two, Fix.Clamp(three, one, two));
        Assert.Equal(two, Fix.Clamp(two, one, three));
    }

    [Fact]
    public void DivisionByZeroThrows() =>
        Assert.Throws<DivideByZeroException>(() => Fix.FromInt(1) / Fix.FromInt(0));

    [Fact]
    public void VectorsAddAndSubtract()
    {
        var a = new FixVec2(Fix.FromInt(1), Fix.FromInt(2));
        var b = new FixVec2(Fix.FromInt(3), Fix.FromInt(5));
        Assert.Equal(new FixVec2(Fix.FromInt(4), Fix.FromInt(7)), a + b);
        Assert.Equal(new FixVec2(Fix.FromInt(-2), Fix.FromInt(-3)), a - b);
    }

    [Fact]
    public void NeutralInputIsTheDefault()
    {
        Assert.Equal(new InputFrame(0, 0, Buttons.None), InputFrame.Neutral);
        Assert.Equal(default, InputFrame.Neutral);
    }
}
