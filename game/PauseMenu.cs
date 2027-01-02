using Godot;

namespace Bts.Game;

/// <summary>What Esc shows during a match: Resume and Leave. The match goes on underneath, as it must online.</summary>
public sealed partial class PauseMenu : Control
{
    private readonly InkButton _resume = InkButton.ForDark("Resume");
    private readonly InkButton _leave;

    public PauseMenu(string leaveText)
    {
        _leave = InkButton.ForDark(leaveText);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to go back to the match.</summary>
    public event Action? Resumed;

    /// <summary>The player wants to leave the match.</summary>
    public event Action? LeaveChosen;

    public override void _Ready()
    {
        var shade = new ColorRect { Color = new Color("080a0b99") };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);

        var title = Look.Label("Paused", Look.Shout, 50, Colors.White);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.VerticalAlignment = VerticalAlignment.Center;
        title.Position = new Vector2(0, 195);
        title.Size = new Vector2(1280, 71);
        AddChild(title);

        _resume.Position = new Vector2((1280 - _resume.CustomMinimumSize.X) / 2, 295);
        _leave.Position = new Vector2((1280 - _leave.CustomMinimumSize.X) / 2, 295 + _resume.CustomMinimumSize.Y + 16);
        _resume.Pressed += () => Resumed?.Invoke();
        _leave.Pressed += () => LeaveChosen?.Invoke();
        _resume.FocusNeighborBottom = _resume.GetPathTo(_leave);
        _leave.FocusNeighborTop = _leave.GetPathTo(_resume);
        AddChild(_resume);
        AddChild(_leave);
    }

    /// <summary>Shows the menu with Resume chosen, so that a second Esc press is not needed to pick it.</summary>
    public void Open()
    {
        Visible = true;
        _resume.SelectQuietly();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || !@event.IsActionPressed("ui_cancel"))
            return;

        GetViewport().SetInputAsHandled();
        Sounds.Play("menu_choose");
        Resumed?.Invoke();
    }
}
