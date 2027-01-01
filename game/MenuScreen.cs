using Godot;

namespace Bts.Game;

/// <summary>The first screen. Positions are for 1280 x 720, and the window scales them.</summary>
public sealed partial class MenuScreen : Control
{
    private const int VolumeStep = 10;

    private static readonly Vector2 ScreenSize = new(1280, 720);

    private readonly Texture2D _logo = Look.Load<Texture2D>("logo.png");

    private readonly Label _botLabel = Look.Label("", Look.PlainBold, 20, Look.Soot);
    private int _botCount;

    public MenuScreen(int botCount) => _botCount = botCount;

    /// <summary>Raised with the number of bots to play against.</summary>
    public event Action<int>? OfflineTestChosen;
    public event Action? TwentyXxChosen;
    public event Action? QuitChosen;

    public override void _Ready()
    {
        var host = InkButton.ForMenu("Host");
        var join = InkButton.ForMenu("Join");
        var offlineTest = InkButton.ForMenu("Offline test");
        var twentyXx = InkButton.ForMenu("20XX");
        var volume = InkButton.ForMenu("Volume");
        var quit = InkButton.ForMenu("Quit");

        // These two need online play, which does not exist yet.
        foreach (var button in new[] { host, join })
        {
            button.Disabled = true;
            button.FocusMode = FocusModeEnum.None;
        }

        offlineTest.Pressed += () => OfflineTestChosen?.Invoke(_botCount);
        offlineTest.GuiInput += input => ChangeWithKeys(offlineTest, input, ChangeBots);
        twentyXx.Pressed += () => TwentyXxChosen?.Invoke();
        quit.Pressed += () => QuitChosen?.Invoke();

        var joinRow = new HBoxContainer();
        joinRow.AddThemeConstantOverride("separation", 4);
        joinRow.AddChild(join);
        joinRow.AddChild(CreateCodeBox());

        var items = new VBoxContainer
        {
            Position = new Vector2(800, 84),
            RotationDegrees = -3,
            PivotOffsetRatio = new Vector2(0.5f, 0.5f),
        };
        items.AddThemeConstantOverride("separation", 0);
        foreach (var row in new Control[] { host, joinRow, offlineTest, CreateBotRow(), twentyXx, volume, CreateVolumeRow(volume), quit })
            items.AddChild(row);
        AddChild(items);

        var version = Look.Label(
            $"Version {ProjectSettings.GetSetting("application/config/version")}", Look.Plain, 14, Look.Cream);
        version.Position = new Vector2(1056, 688);
        version.Size = new Vector2(200, 20);
        version.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(version);

        offlineTest.FocusNeighborTop = offlineTest.GetPathTo(quit);
        quit.FocusNeighborBottom = quit.GetPathTo(offlineTest);
        offlineTest.SelectQuietly();
    }

    public override void _Draw()
    {
        DrawGround();
        DrawDarkCorner([new(0, 132), new(865, 0), new(0, 0)]);
        DrawDarkCorner([new(0, 672), new(1280, 632), ScreenSize, new(0, 720)]);

        // The ink runs off the left edge on purpose.
        DrawTextureRect(_logo, new Rect2(-50, 6, 827, 827f * _logo.GetHeight() / _logo.GetWidth()), tile: false);
    }

    /// <summary>The orange gradient. Its stripes are tilted so that it runs towards the bottom right.</summary>
    private void DrawGround()
    {
        const float tilt = -20;
        const float halfWidth = 800;
        var angle = Mathf.DegToRad(Mathf.Abs(tilt));
        var halfLength = (ScreenSize.X * Mathf.Sin(angle) + ScreenSize.Y * Mathf.Cos(angle)) / 2;
        (float Y, Color Color)[] stops =
        [
            (-halfLength, new Color("e58036")),
            (0.04f * halfLength, new Color("d96a28")),
            (halfLength, new Color("c0531b")),
        ];

        DrawSetTransform(ScreenSize / 2, Mathf.DegToRad(tilt));
        for (var i = 1; i < stops.Length; i++)
        {
            var (top, topColor) = stops[i - 1];
            var (bottom, bottomColor) = stops[i];
            DrawPolygon(
                [new(-halfWidth, top), new(halfWidth, top), new(halfWidth, bottom), new(-halfWidth, bottom)],
                [topColor, topColor, bottomColor, bottomColor]);
        }

        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Fills a shape whose first two points are its sloping edge, which is smoothed.</summary>
    private void DrawDarkCorner(Vector2[] points)
    {
        DrawColoredPolygon(points, Look.Soot);
        DrawLine(points[0], points[1], Look.Soot, width: 1, antialiased: true);
    }

    /// <summary>The number of bots, between two arrows for the mouse.</summary>
    private MarginContainer CreateBotRow()
    {
        _botLabel.CustomMinimumSize = new Vector2(88, 0);
        _botLabel.HorizontalAlignment = HorizontalAlignment.Center;
        ShowBotCount();

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(CreateArrow("<", -1));
        row.AddChild(_botLabel);
        row.AddChild(CreateArrow(">", 1));

        return Indent(row);
    }

    /// <summary>Lines a row up with the text of the item above it.</summary>
    private static MarginContainer Indent(Control row)
    {
        var indent = new MarginContainer();
        indent.AddThemeConstantOverride("margin_left", 38);
        indent.AddThemeConstantOverride("margin_top", 10);
        indent.AddThemeConstantOverride("margin_bottom", 10);
        indent.AddChild(row);
        return indent;
    }

    private Button CreateArrow(string text, int change)
    {
        var arrow = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(34, 30),
        };
        arrow.AddThemeFontOverride("font", Look.PlainBold);
        arrow.AddThemeFontSizeOverride("font_size", 18);
        arrow.Pressed += () => ChangeBots(change);
        return arrow;
    }

    /// <summary>The slider below the volume item. The arrow keys move it while the item is selected.</summary>
    private static MarginContainer CreateVolumeRow(InkButton item)
    {
        var slider = new HSlider
        {
            MaxValue = 100,
            Step = VolumeStep,
            Value = Sounds.Volume,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(190, 30),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        slider.AddThemeStyleboxOverride("slider", CreateBar(Look.Paper));
        slider.AddThemeStyleboxOverride("grabber_area", CreateBar(Look.Soot));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", CreateBar(Look.Soot));

        var percent = Look.Label($"{Sounds.Volume}%", Look.PlainBold, 20, Look.Soot);
        percent.CustomMinimumSize = new Vector2(56, 0);
        percent.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        slider.ValueChanged += value =>
        {
            Sounds.Volume = (int)value;
            percent.Text = $"{Sounds.Volume}%";
            Sounds.Play("menu_choose"); // Loud enough to judge the new volume by.
        };
        item.GuiInput += input => ChangeWithKeys(item, input, change => slider.Value += change * VolumeStep);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(slider);
        row.AddChild(percent);
        return Indent(row);
    }

    private static StyleBoxFlat CreateBar(Color color)
    {
        var bar = new StyleBoxFlat { BgColor = color, ContentMarginTop = 5, ContentMarginBottom = 5 };
        bar.SetCornerRadiusAll(5);
        return bar;
    }

    private static void ChangeWithKeys(Control item, InputEvent input, Action<int> apply)
    {
        var change = input.IsActionPressed("ui_right", allowEcho: true) ? 1
            : input.IsActionPressed("ui_left", allowEcho: true) ? -1 : 0;
        if (change == 0)
            return;

        apply(change);
        item.AcceptEvent();
    }

    private void ChangeBots(int change)
    {
        var count = Mathf.Clamp(_botCount + change, 0, OfflineTest.MaxBots);
        if (count == _botCount)
            return;

        _botCount = count;
        Sounds.Play("menu_move");
        ShowBotCount();
    }

    private void ShowBotCount() =>
        _botLabel.Text = _botCount switch
        {
            0 => "No bots",
            1 => "1 bot",
            _ => $"{_botCount} bots",
        };

    private static LineEdit CreateCodeBox()
    {
        var box = new LineEdit
        {
            PlaceholderText = "CODE",
            Editable = false,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(190, 58),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Modulate = new Color(Colors.White, 0.6f),
        };
        var paper = new StyleBoxFlat { BgColor = Look.Paper, ContentMarginLeft = 16, ContentMarginRight = 16 };
        paper.SetCornerRadiusAll(1); // Only rounded boxes get smooth edges, which the tilt needs.
        box.AddThemeStyleboxOverride("normal", paper);
        box.AddThemeStyleboxOverride("read_only", paper);
        box.AddThemeFontOverride("font", Look.Shout);
        box.AddThemeFontSizeOverride("font_size", 32);
        box.AddThemeConstantOverride("minimum_character_width", 0);
        box.AddThemeColorOverride("font_placeholder_color", new Color("757575"));
        return box;
    }
}
