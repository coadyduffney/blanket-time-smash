using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Reads the player at this PC. The project's input map says which keys and controller buttons count.</summary>
public sealed class LocalInput
{
    /// <summary>A key cannot be pressed halfway, so one more key slows the others down to a walk.</summary>
    private const float WalkPart = 0.6f;

    /// <summary>What is held right now. Nothing is while another window has the focus.</summary>
    public InputFrame Read()
    {
        if (!DisplayServer.WindowIsFocused())
            return InputFrame.Neutral;

        // The input map gives the stick its dead zone, and both directions at once cancel out.
        var x = Input.GetAxis("move_left", "move_right") * (Input.IsActionPressed("walk") ? WalkPart : 1);
        var y = Input.GetAxis("move_down", "move_up");
        var buttons = (Input.IsActionPressed("jump") ? Buttons.Jump : Buttons.None)
            | (Input.IsActionPressed("attack") ? Buttons.Attack : Buttons.None)
            | (Input.IsActionPressed("shield") ? Buttons.Shield : Buttons.None);
        return new InputFrame(ToStick(x), ToStick(y), buttons);
    }

    private static sbyte ToStick(float value) => (sbyte)Mathf.RoundToInt(value * BoxRules.StickRange);
}
