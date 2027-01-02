using Godot;

namespace Bts.Game;

/// <summary>
/// The window, what the fight listens to, the volume and the music. Everything applies and is saved at once. Opens as a
/// full screen from the menu, or as a dark overlay during a match, which goes on underneath.
/// </summary>
internal sealed partial class SettingsScreen : Control
{
    private const int ItemSize = 46;
    private const int VolumeStep = 10;

    /// <summary>Where the values start, counted from the left of the items.</summary>
    private const float ValueColumn = 330;

    private readonly bool _isOverlay;
    private readonly Label _windowValue;
    private readonly Label _inputValue;
    private readonly Label _musicValue;

    public SettingsScreen(bool isOverlay)
    {
        _isOverlay = isOverlay;
        _windowValue = CreateValue();
        _inputValue = CreateValue();
        _musicValue = CreateValue();
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to go back to where this was opened.</summary>
    public event Action? Closed;

    public override void _EnterTree() => InputDevices.Changed += ShowInput;
    public override void _ExitTree() => InputDevices.Changed -= ShowInput;

    public override void _Ready()
    {
        var window = CreateChoice("Screen", ChangeWindow);
        var input = CreateChoice("Input", ChangeInput);
        var volume = CreateItem("Volume");
        var music = CreateChoice("Music", _ => ChangeMusic());
        var back = CreateItem("Back");
        ShowWindow();
        ShowInput();
        ShowMusic();
        back.Pressed += () => Closed?.Invoke();

        var items = new VBoxContainer
        {
            Position = new Vector2(290, 170),
            RotationDegrees = -3,
            PivotOffsetRatio = new Vector2(0.5f, 0.5f),
        };
        items.AddThemeConstantOverride("separation", 14);
        items.AddChild(CreateRow(window, _windowValue));
        items.AddChild(CreateRow(input, _inputValue));
        items.AddChild(CreateRow(volume, CreateVolumeSlider(volume)));
        items.AddChild(CreateRow(music, _musicValue));
        items.AddChild(back);
        AddChild(items);

        window.FocusNeighborTop = window.GetPathTo(back);
        back.FocusNeighborBottom = back.GetPathTo(window);
        window.SelectQuietly();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel"))
            return;

        GetViewport().SetInputAsHandled();
        Sounds.Play("menu_choose");
        Closed?.Invoke();
    }

    public override void _Draw()
    {
        if (_isOverlay)
        {
            DrawRect(new Rect2(0, 0, 1280, 720), new Color("080a0bd8"));
            DrawString(
                Look.Plain, new Vector2(40, 708), "Match continues in the background", HorizontalAlignment.Center, 1200, 14, Look.Cream);
        }
        else
        {
            Backdrop.DrawGround(this);
            Backdrop.DrawDarkCorner(this, [new(0, 132), new(1280, 74), new(1280, 0), new(0, 0)]);
            Backdrop.DrawDarkCorner(this, [new(0, 672), new(1280, 632), new(1280, 720), new(0, 720)]);
        }

        DrawSetTransform(new Vector2(48, 84), Mathf.DegToRad(-2.6f));
        DrawString(Look.Shout, Vector2.Zero, "Settings", fontSize: 50, modulate: Look.Paper);
        DrawSetTransform(Vector2.Zero);
    }

    private void ChangeWindow(int change)
    {
        var count = Enum.GetValues<WindowChoice>().Length;
        GameWindow.Choice = (WindowChoice)(((int)GameWindow.Choice + change + count) % count);
        ShowWindow();
    }

    private void ShowWindow() => _windowValue.Text = $"<  {GameWindow.Choice}  >";

    private static void ChangeInput(int change)
    {
        var count = Enum.GetValues<InputChoice>().Length;
        InputDevices.Choice = (InputChoice)(((int)InputDevices.Choice + change + count) % count);
    }

    private void ShowInput() => _inputValue.Text = InputDevices.Choice switch
    {
        InputChoice.Keyboard => "<  Keyboard only  >",
        InputChoice.Controller when InputDevices.HasPad => "<  Controller only  >",
        InputChoice.Controller => "<  Controller only (none connected)  >",
        _ => $"<  Automatic: {InputDevices.DeviceName}  >",
    };

    private void ChangeMusic()
    {
        Music.IsOn = !Music.IsOn;
        ShowMusic();
    }

    private void ShowMusic() => _musicValue.Text = Music.IsOn ? "<  On  >" : "<  Off  >";

    private InkButton CreateItem(string text) =>
        _isOverlay ? InkButton.ForDark(text, ItemSize) : InkButton.ForMenu(text, ItemSize);

    private Label CreateValue() => Look.Label("", Look.PlainBold, 24, _isOverlay ? Look.Paper : Look.Soot);

    /// <summary>An item that goes to the next value when it is pressed, and either way with left and right.</summary>
    private InkButton CreateChoice(string text, Action<int> change)
    {
        var item = CreateItem(text);
        item.Pressed += () => change(1);
        item.ChangesWith(step =>
        {
            Sounds.Play("menu_move");
            change(step);
        });
        return item;
    }

    private static HBoxContainer CreateRow(InkButton item, Control value)
    {
        var column = new MarginContainer { CustomMinimumSize = new Vector2(ValueColumn, 0) };
        column.AddChild(item);
        value.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        row.AddChild(column);
        row.AddChild(value);
        return row;
    }

    /// <summary>The slider next to the volume item. Left and right move it while the item is selected.</summary>
    private HBoxContainer CreateVolumeSlider(InkButton item)
    {
        var slider = new HSlider
        {
            MaxValue = 100,
            Step = VolumeStep,
            Value = Sounds.Volume,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(260, 30),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var (full, empty) = _isOverlay ? (new Color("e58036"), new Color("3a454d")) : (Look.Soot, Look.Paper);
        slider.AddThemeStyleboxOverride("slider", CreateBar(empty));
        slider.AddThemeStyleboxOverride("grabber_area", CreateBar(full));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", CreateBar(full));

        var percent = CreateValue();
        percent.Text = $"{Sounds.Volume}%";
        percent.CustomMinimumSize = new Vector2(76, 0);
        percent.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        slider.ValueChanged += value =>
        {
            Sounds.Volume = (int)value;
            percent.Text = $"{Sounds.Volume}%";
            Sounds.Play("menu_choose"); // Loud enough to judge the new volume by.
        };
        item.ChangesWith(change => slider.Value += change * VolumeStep);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        row.AddChild(slider);
        row.AddChild(percent);
        return row;
    }

    private static StyleBoxFlat CreateBar(Color color)
    {
        var bar = new StyleBoxFlat { BgColor = color, ContentMarginTop = 5, ContentMarginBottom = 5 };
        bar.SetCornerRadiusAll(5);
        return bar;
    }
}
