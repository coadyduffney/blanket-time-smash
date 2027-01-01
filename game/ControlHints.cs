using Godot;

namespace Bts.Game;

/// <summary>The controls along the top of a match, for whichever device the player is using.</summary>
internal sealed partial class ControlHints : HBoxContainer
{
    public ControlHints()
    {
        Position = new Vector2(24, 16);
        AddThemeConstantOverride("separation", 11);
    }

    public override void _EnterTree()
    {
        InputDevices.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree() => InputDevices.Changed -= Refresh;

    private void Refresh()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        var isPad = InputDevices.UsesPad;
        foreach (var (key, action) in isPad ? PadHints(InputDevices.Pad) : KeyHints)
        {
            var hint = new HBoxContainer();
            hint.AddThemeConstantOverride("separation", 7);
            hint.AddChild(KeyCap.Create(key, isPad, 14));
            var label = Look.Label(action, Look.Plain, 16, Look.Paper);
            Look.Outline(label);
            hint.AddChild(label);
            AddChild(hint);
        }
    }

    private static readonly (string Key, string Action)[] KeyHints =
    [
        ("WASD", "Move"), ("Ctrl", "Walk"), ("Space", "Jump"), ("J", "Attack"), ("K", "Smash"), ("U", "Special"),
        ("L", "Shield"), ("H", "Grab"), ("F1", "Moves"), ("F3", "Overlay"), ("Esc", "Leave"),
    ];

    private static (string Key, string Action)[] PadHints(PadNames pad) =>
    [
        ("Left stick", "Move"), (pad.Bottom, "Jump"), (pad.Left, "Attack"), ("Right stick", "Smash"),
        (pad.Right, "Special"), (pad.LeftTrigger, "Shield"), (pad.RightBumper, "Grab"), (pad.Menu, "Moves, leave"),
        (pad.View, "Overlay"),
    ];
}
