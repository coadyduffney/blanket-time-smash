using Bts.Sim;

namespace Bts.Game;

/// <summary>
/// How far the camera looks on a stage, in units with Y up. Without limits, one fighter who flies off would make all the
/// others tiny.
/// </summary>
/// <param name="Side">To the left and right of the middle.</param>
internal readonly record struct ViewLimits(float Side, float Bottom, float Top)
{
    private const float RoomOverPlatforms = 200;
    private const float RoomOverReturn = 80;

    /// <summary>While someone is coming back, so that the clock does not hide them.</summary>
    private const float RoomWhileReturning = 215;

    /// <summary>The damage panels cover the lowest part of it.</summary>
    private const float RoomBelow = 350;

    /// <param name="someoneReturns">Whether anyone stands on the platform on which they come back.</param>
    public static ViewLimits Of(Stage stage, bool someoneReturns = false) => new(
        (stage.FloorHalfWidth + stage.BoundaryX) / 2f, -RoomBelow,
        Math.Max(stage.Surfaces.Max(surface => surface.Y) + RoomOverPlatforms, stage.ReturnHeight + (someoneReturns ? RoomWhileReturning : RoomOverReturn)));

    /// <summary>The nearest middle of a view of this size that does not reach past the limits.</summary>
    public (float X, float Y) Hold(float x, float y, float halfWidth, float halfHeight)
    {
        var roomX = Math.Max(0, Side - halfWidth);
        var roomY = Math.Max(0, (Top - Bottom) / 2 - halfHeight);
        var middle = (Top + Bottom) / 2;
        return (Math.Clamp(x, -roomX, roomX), Math.Clamp(y, middle - roomY, middle + roomY));
    }

    /// <summary>From 0 at these limits to 1 at the blast zone.</summary>
    public float HowFarOut(float x, float y, Stage stage)
    {
        var side = (Math.Abs(x) - Side) / (stage.BoundaryX - Side);
        var up = (y - Top) / (stage.BoundaryTop - Top);
        var down = (y - Bottom) / (BoxRules.BoundaryBottom - Bottom);
        return Math.Clamp(Math.Max(side, Math.Max(up, down)), 0, 1);
    }
}
