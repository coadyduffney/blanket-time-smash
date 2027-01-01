using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Reads the player at this PC. The project's input map says which keys and controller buttons count.</summary>
public sealed class LocalInput
{
    /// <summary>What is held right now. Nothing is while another window has the focus.</summary>
    public InputFrame Read()
    {
        if (!DisplayServer.WindowIsFocused())
            return InputFrame.Neutral;

        // The input map gives the stick its dead zone, and both directions at once cancel out.
        var stickX = (sbyte)Mathf.RoundToInt(Input.GetAxis("move_left", "move_right") * BoxRules.StickRange);
        var buttons = (Input.IsActionPressed("jump") ? Buttons.Jump : Buttons.None)
            | (Input.IsActionPressed("attack") ? Buttons.Attack : Buttons.None);
        return new InputFrame(stickX, 0, buttons);
    }
}
