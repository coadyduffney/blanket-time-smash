using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Reads the player at this PC. The project's input map says which keys and controller buttons count.</summary>
public sealed class LocalInput
{
    /// <summary>A key cannot be pressed halfway, so one more key slows the others down to a walk.</summary>
    private const float WalkPart = 0.6f;

    /// <summary>How long the right stick replaces the left one, so that a smash goes the way it points.</summary>
    private const int AimTicks = MovementRules.BufferTicks;

    private int _aimTicks;

    /// <summary>What is held right now. Call it once per tick. Nothing is while another window has the focus.</summary>
    public InputFrame Read()
    {
        if (!DisplayServer.WindowIsFocused())
            return InputFrame.Neutral;

        // The input map gives the stick its dead zone, and both directions at once cancel out.
        var part = Input.IsActionPressed("walk") ? WalkPart : 1;
        var stick = part * new Vector2(Input.GetAxis("move_left", "move_right"), Input.GetAxis("move_down", "move_up"));
        var buttons = (Input.IsActionPressed("jump") ? Buttons.Jump : Buttons.None)
            | (Input.IsActionPressed("attack") ? Buttons.Attack : Buttons.None)
            | (Input.IsActionPressed("shield") ? Buttons.Shield : Buttons.None)
            | (Input.IsActionPressed("smash") ? Buttons.Smash : Buttons.None)
            | (Input.IsActionPressed("grab") ? Buttons.Grab : Buttons.None)
            | (Input.IsActionPressed("special") ? Buttons.Special : Buttons.None);

        var aim = new Vector2(Input.GetAxis("smash_left", "smash_right"), Input.GetAxis("smash_down", "smash_up"));
        _aimTicks = aim == Vector2.Zero ? 0 : _aimTicks + 1;
        if (_aimTicks > 0)
            buttons |= Buttons.Smash;
        if (_aimTicks is > 0 and <= AimTicks)
            stick = Math.Abs(aim.X) >= Math.Abs(aim.Y) ? new Vector2(Math.Sign(aim.X), 0) : new Vector2(0, Math.Sign(aim.Y));
        return new InputFrame(ToStick(stick.X), ToStick(stick.Y), buttons);
    }

    private static sbyte ToStick(float value) => (sbyte)Mathf.RoundToInt(value * BoxRules.StickRange);
}
