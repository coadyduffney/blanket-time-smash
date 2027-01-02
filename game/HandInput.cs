namespace Bts.Game;

/// <summary>How far a stick moves the hand.</summary>
public static class HandMotion
{
    /// <summary>Pixels per second with the stick all the way to a side. The screen is 1280 wide.</summary>
    public const float TopSpeed = 980;

    /// <summary>Above 1, a gentle tilt is slower than its share, which makes small targets easier to hit.</summary>
    private const float Curve = 1.5f;

    /// <param name="x">The stick, from -1 to 1, without its dead zone.</param>
    /// <returns>Pixels per second.</returns>
    public static (float X, float Y) Speed(float x, float y)
    {
        var tilt = MathF.Sqrt(x * x + y * y);
        if (tilt <= 0)
            return (0, 0);

        var speed = TopSpeed * MathF.Pow(Math.Min(tilt, 1), Curve) / tilt;
        return (x * speed, y * speed);
    }
}

/// <summary>Notices when a button has been held for long enough.</summary>
public sealed class HoldTimer(double seconds)
{
    private double _held;
    private bool _isArmed;

    /// <summary>How much of the time has passed, from 0 to 1.</summary>
    public float Part => _isArmed ? (float)Math.Min(_held / seconds, 1) : 0;

    /// <summary>The button goes down. One that was already down when a screen opened does not count.</summary>
    public void Press()
    {
        _held = 0;
        _isArmed = true;
    }

    /// <summary>Call this every frame.</summary>
    /// <returns>True once, when the time is up.</returns>
    public bool Advance(bool isDown, double delta)
    {
        if (!isDown)
            _isArmed = false;
        if (!_isArmed)
            return false;

        _held += delta;
        if (_held < seconds)
            return false;

        _isArmed = false;
        return true;
    }
}

/// <summary>
/// Spots a press that arrives twice because Steam added a copy of the controller. Without this, a button that picks
/// something up and puts it down again would seem to do nothing.
/// </summary>
public sealed class CopyFilter
{
    private const long CopyMs = 50;

    private readonly Dictionary<int, (int Device, long Ms)> _last = [];

    public bool IsCopy(int button, int device, long nowMs)
    {
        if (_last.TryGetValue(button, out var last) && last.Device != device && nowMs - last.Ms < CopyMs)
            return true;

        _last[button] = (device, nowMs);
        return false;
    }
}
