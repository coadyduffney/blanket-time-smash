using Godot;

namespace Bts.Game;

/// <summary>What Esc shows during a match: Resume, Settings and Leave. The match goes on underneath, as it must online.</summary>
public sealed partial class PauseMenu : Control
{
    private readonly InkButton _resume = InkButton.ForDark("Resume");
    private readonly InkButton _settings = InkButton.ForDark("Settings");
    private readonly InkButton _leave;

    public PauseMenu(string leaveText)
    {
        _leave = InkButton.ForDark(leaveText);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to go back to the match.</summary>
    public event Action? Resumed;

    /// <summary>The player wants to change the settings.</summary>
    public event Action? SettingsChosen;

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

        _resume.Pressed += () => Resumed?.Invoke();
        _settings.Pressed += () => SettingsChosen?.Invoke();
        _leave.Pressed += () => LeaveChosen?.Invoke();

        InkButton[] items = [_resume, _settings, _leave];
        var y = 295f;
        foreach (var item in items)
        {
            item.Position = new Vector2((1280 - item.CustomMinimumSize.X) / 2, y);
            y += item.CustomMinimumSize.Y + 16;
            AddChild(item);
        }

        for (var i = 1; i < items.Length; i++)
        {
            items[i].FocusNeighborTop = items[i].GetPathTo(items[i - 1]);
            items[i - 1].FocusNeighborBottom = items[i - 1].GetPathTo(items[i]);
        }
    }

    /// <summary>Shows the menu with Resume chosen, so that a second Esc press is not needed to pick it.</summary>
    public void Open()
    {
        Visible = true;
        _resume.SelectQuietly();
    }

    /// <summary>Shows the menu again after the settings, with Settings still chosen.</summary>
    public void Reopen()
    {
        Visible = true;
        _settings.SelectQuietly();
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
