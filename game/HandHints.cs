using Godot;

namespace Bts.Game;

/// <summary>What the buttons do on a screen with a <see cref="Hand"/>, for whichever device the player is using.</summary>
internal sealed partial class HandHints : HBoxContainer
{
    private readonly bool _hasToken;
    private readonly Color _color;

    /// <param name="hasToken">Whether the screen is for choosing a fighter.</param>
    /// <param name="color">What to write in, which depends on the ground.</param>
    public HandHints(bool hasToken, Color color)
    {
        _hasToken = hasToken;
        _color = color;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 8);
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
        var pad = InputDevices.Pad;
        (string Key, string Action)[] hints = (isPad, _hasToken) switch
        {
            (true, true) =>
            [
                (pad.Bottom, "Place token"), (pad.Right, "Take it back, hold to leave"),
                ($"{pad.Left} {pad.Top}", "Colour"), (pad.Menu, "Start"),
            ],
            (true, false) => [(pad.Bottom, "Choose"), (pad.Right, "Back")],
            (false, true) =>
            [
                ("Space", "Place token"), ("Esc", "Take it back, hold to leave"), ("Q E", "Colour"), ("Enter", "Start"),
            ],
            (false, false) => [("Space", "Choose"), ("Esc", "Back")],
        };
        foreach (var (key, action) in hints)
        {
            AddChild(KeyCap.Create(key, isPad, 13));
            AddChild(Look.Label(action + "  ", Look.Plain, 14, _color));
        }
    }
}
