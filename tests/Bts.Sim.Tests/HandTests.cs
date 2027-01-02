using Bts.Game;

namespace Bts.Sim.Tests;

public class HandTests
{
    [Fact]
    public void TheTokenGoesWhereTheHandPresses()
    {
        var token = new HandToken();
        Assert.True(token.IsHeld);
        Assert.Equal(TokenMove.None, token.Press(tile: null, isOnToken: false));
        Assert.Equal(TokenMove.Placed, token.Press(tile: 2, isOnToken: false));
        Assert.Equal(2, token.Tile);
    }

    [Fact]
    public void PressingTheTokenTakesIt()
    {
        var token = new HandToken(2);
        Assert.Equal(TokenMove.None, token.Press(tile: 2, isOnToken: false)); // Beside it, on the same tile.
        Assert.Equal(TokenMove.Taken, token.Press(tile: 2, isOnToken: true));
        Assert.True(token.IsHeld);
    }

    [Fact]
    public void AHeldTokenIsNotTakenAgain()
    {
        var token = new HandToken();
        Assert.Equal(TokenMove.Placed, token.Press(tile: 0, isOnToken: true));
    }

    [Fact]
    public void PressingAnotherFighterMovesTheToken()
    {
        var token = new HandToken(2);
        Assert.Equal(TokenMove.Placed, token.Press(tile: 4, isOnToken: false));
        Assert.Equal(4, token.Tile);
    }

    [Fact]
    public void TheTokenComesBackFromAnywhere()
    {
        var token = new HandToken(1);
        Assert.True(token.TakeBack());
        Assert.True(token.IsHeld);
        Assert.False(token.TakeBack());
    }

    [Fact]
    public void TheHandMovesAsFastAsTheStickIsTilted()
    {
        Assert.Equal((0, 0), HandMotion.Speed(0, 0));
        Assert.Equal(HandMotion.TopSpeed, HandMotion.Speed(1, 0).X, 1f);
        Assert.Equal(-HandMotion.TopSpeed, HandMotion.Speed(0, -1).Y, 1f);

        var gentle = HandMotion.Speed(0.5f, 0).X;
        Assert.InRange(gentle, 0.2f * HandMotion.TopSpeed, 0.5f * HandMotion.TopSpeed);

        // Two keys at once must not be faster than one.
        var (x, y) = HandMotion.Speed(1, 1);
        Assert.Equal(HandMotion.TopSpeed, MathF.Sqrt(x * x + y * y), 1f);
    }

    [Fact]
    public void HoldingCountsOnce()
    {
        var timer = new HoldTimer(0.5);
        timer.Press();
        Assert.False(timer.Advance(isDown: true, 0.3));
        Assert.Equal(0.6f, timer.Part, 0.001f);
        Assert.True(timer.Advance(isDown: true, 0.3));
        Assert.False(timer.Advance(isDown: true, 9));
    }

    [Fact]
    public void LettingGoStartsOver()
    {
        var timer = new HoldTimer(0.5);
        timer.Press();
        timer.Advance(isDown: true, 0.4);
        timer.Advance(isDown: false, 0.1);
        timer.Press();
        Assert.False(timer.Advance(isDown: true, 0.4));
    }

    [Fact]
    public void AButtonThatWasAlreadyDownDoesNotCount()
    {
        var timer = new HoldTimer(0.5);
        Assert.False(timer.Advance(isDown: true, 9));
        Assert.Equal(0, timer.Part);
    }

    [Fact]
    public void ThePressOfACopiedControllerIsIgnored()
    {
        var filter = new CopyFilter();
        Assert.False(filter.IsCopy(button: 0, device: 0, nowMs: 1000));
        Assert.True(filter.IsCopy(button: 0, device: 1, nowMs: 1001));
        Assert.False(filter.IsCopy(button: 1, device: 1, nowMs: 1002)); // Another button.
        Assert.False(filter.IsCopy(button: 0, device: 0, nowMs: 1030)); // The same controller, pressed fast.
        Assert.False(filter.IsCopy(button: 0, device: 1, nowMs: 1200));
    }
}
