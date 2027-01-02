using Bts.Lobby;
using Godot;

namespace Bts.Game;

/// <summary>The first screen. Positions are for 1280 x 720, and the window scales them.</summary>
public sealed partial class MenuScreen : Control
{
    private static readonly Vector2 ScreenSize = new(1280, 720);

    private readonly Texture2D _logo = Look.Load<Texture2D>("logo.png");

    private readonly LineEdit _code = CreateCodeBox();
    private readonly Label _note = Look.Label("", Look.PlainBold, 16, Colors.White);

    /// <summary>Which device the game listens to, so that a controller that is not recognised shows at once.</summary>
    private readonly Label _device = Look.Label("", Look.Plain, 14, Look.Cream);

    /// <param name="code">What to start with in the box for the code.</param>
    public MenuScreen(string code)
    {
        _code.Text = code;
    }

    public event Action? HostChosen;

    /// <summary>The player wants to join with this code, which has the right form.</summary>
    public event Action<string>? JoinChosen;
    public event Action? PracticeChosen;
    public event Action? TwentyXxChosen;
    public event Action? HowToPlayChosen;
    public event Action? SettingsChosen;
    public event Action? QuitChosen;

    public override void _EnterTree() => InputDevices.Changed += ShowDevice;
    public override void _ExitTree() => InputDevices.Changed -= ShowDevice;

    private void ShowDevice() => _device.Text = $"Input: {InputDevices.DeviceName}. Change it in Settings.";

    public override void _Ready()
    {
        const int itemSize = 46;
        var host = InkButton.ForMenu("Host", itemSize);
        var join = InkButton.ForMenu("Join", itemSize);
        var practice = InkButton.ForMenu("Practice", itemSize);
        var twentyXx = InkButton.ForMenu("20XX", itemSize);
        var howToPlay = InkButton.ForMenu("How to play", itemSize);
        var settings = InkButton.ForMenu("Settings", itemSize);
        var quit = InkButton.ForMenu("Quit", itemSize);

        host.Pressed += () => HostChosen?.Invoke();
        join.Pressed += () =>
        {
            if (InputDevices.WasPad)
                OpenCodePad(join);
            else if (_code.Text.Length == 0)
                _code.Edit();
            else
                Join();
        };
        _code.GuiInput += input =>
        {
            if (input is not InputEventJoypadButton || !input.IsActionPressed("ui_accept"))
                return;

            _code.AcceptEvent(); // Or the box would start to wait for keys.
            Sounds.Play("menu_choose");
            OpenCodePad(_code);
        };
        _code.TextSubmitted += _ =>
        {
            Sounds.Play("menu_choose");
            Join();
        };
        _code.TextChanged += typed =>
        {
            // The box would otherwise move the cursor to the front.
            var column = _code.CaretColumn;
            _code.Text = typed.ToUpperInvariant();
            _code.CaretColumn = column;
        };
        practice.Pressed += () => PracticeChosen?.Invoke();
        twentyXx.Pressed += () => TwentyXxChosen?.Invoke();
        howToPlay.Pressed += () => HowToPlayChosen?.Invoke();
        settings.Pressed += () => SettingsChosen?.Invoke();
        quit.Pressed += () => QuitChosen?.Invoke();

        var joinRow = new HBoxContainer();
        joinRow.AddThemeConstantOverride("separation", 4);
        joinRow.AddChild(join);
        joinRow.AddChild(_code);

        var items = new VBoxContainer
        {
            Position = new Vector2(800, 116),
            RotationDegrees = -3,
            PivotOffsetRatio = new Vector2(0.5f, 0.5f),
        };
        items.AddThemeConstantOverride("separation", 0);
        foreach (var row in new Control[] { host, joinRow, practice, twentyXx, howToPlay, settings, quit })
            items.AddChild(row);
        AddChild(items);

        var version = Look.Label(
            $"Version {ProjectSettings.GetSetting("application/config/version")}", Look.Plain, 14, Look.Cream);
        version.Position = new Vector2(1056, 688);
        version.Size = new Vector2(200, 20);
        version.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(version);

        _device.Position = new Vector2(24, 688);
        AddChild(_device);
        ShowDevice();

        AddChild(_note);
        _note.Position = new Vector2(880, 52);
        _note.CustomMinimumSize = new Vector2(330, 0);
        _note.RotationDegrees = -3;
        _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _note.Visible = _note.Text.Length > 0;

        host.FocusNeighborTop = host.GetPathTo(quit);
        quit.FocusNeighborBottom = quit.GetPathTo(host);
        join.FocusNeighborRight = join.GetPathTo(_code);
        _code.FocusNeighborLeft = _code.GetPathTo(join);
        host.SelectQuietly();
    }

    /// <summary>Says something next to Host and Join: what the game is busy with, or in red what went wrong.</summary>
    public void ShowNote(string text, bool isError)
    {
        var ground = new StyleBoxFlat
        {
            BgColor = isError ? new Color("c41e2c") : Look.Soot,
            ContentMarginLeft = 16, ContentMarginTop = 11, ContentMarginRight = 16, ContentMarginBottom = 12,
        };
        ground.SetCornerRadiusAll(1);
        _note.AddThemeStyleboxOverride("normal", ground);
        _note.Text = text;
        _note.ResetSize();
        _note.Visible = true;
        if (isError && _code.IsEditing())
            _code.SelectAll(); // Typing replaces the wrong code.
    }

    /// <summary>Lets a player without a keyboard choose the letters of the code.</summary>
    /// <param name="from">What to select again afterwards.</param>
    private void OpenCodePad(Control from)
    {
        var pad = new CodePad(_code.Text);
        void Close(string code)
        {
            _code.Text = code;
            pad.QueueFree();
            if (from is InkButton button)
                button.SelectQuietly();
            else
                from.GrabFocus();
        }

        pad.Closed += Close;
        pad.Chosen += code =>
        {
            Close(code);
            Join();
        };
        AddChild(pad);
    }

    private void Join()
    {
        if (JoinCode.TryNormalize(_code.Text, out var code))
            JoinChosen?.Invoke(code);
        else
            ShowNote($"A code has {JoinCode.Length} letters and numbers.", isError: true);
    }

    public override void _Draw()
    {
        Backdrop.DrawGround(this);
        Backdrop.DrawDarkCorner(this, [new(0, 132), new(865, 0), new(0, 0)]);
        Backdrop.DrawDarkCorner(this, [new(0, 672), new(1280, 632), ScreenSize, new(0, 720)]);

        // The ink runs off the left edge on purpose.
        DrawTextureRect(_logo, new Rect2(-50, 6, 827, 827f * _logo.GetHeight() / _logo.GetWidth()), tile: false);
    }

    private static LineEdit CreateCodeBox()
    {
        var box = new LineEdit
        {
            PlaceholderText = "CODE",
            CustomMinimumSize = new Vector2(190, 58),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            KeepEditingOnTextSubmit = true,
            MaxLength = 16, // Leaves room for spaces that were pasted along.
        };
        var paper = new StyleBoxFlat { BgColor = Look.Paper, ContentMarginLeft = 16, ContentMarginRight = 16 };
        paper.SetCornerRadiusAll(1); // Only rounded boxes get smooth edges, which the tilt needs.
        box.AddThemeStyleboxOverride("normal", paper);
        box.AddThemeStyleboxOverride("read_only", paper);
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Look.Soot };
        focus.SetBorderWidthAll(4);
        focus.SetCornerRadiusAll(1);
        box.AddThemeStyleboxOverride("focus", focus);
        box.AddThemeColorOverride("font_color", Look.Soot);
        box.AddThemeColorOverride("caret_color", Look.Soot);
        box.AddThemeFontOverride("font", Look.Shout);
        box.AddThemeFontSizeOverride("font_size", 32);
        box.AddThemeConstantOverride("minimum_character_width", 0);
        box.AddThemeColorOverride("font_placeholder_color", new Color("757575"));
        return box;
    }
}
