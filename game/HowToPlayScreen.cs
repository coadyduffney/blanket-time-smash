using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>
/// Controls, combat basics, and every fighter's move set. Opens as a full screen from the menu,
/// or as a dark overlay during a match so the fight can keep running underneath.
/// </summary>
internal sealed partial class HowToPlayScreen : Control
{
    private const float TileSize = 86;
    private const float TileGap = 24;
    private const float TileTop = 126;

    private static readonly Color Accent = new("e58036");
    private static readonly Color CardBg = new("101416f2");
    private static readonly Color PanelBg = new("1a2126");
    private static readonly Color RowStripe = new(1, 1, 1, 0.035f);
    private static readonly Color Divider = new("2b343b");

    private static (string Action, string[] Keyboard, string[] Controller)[] Bindings(PadNames pad) =>
    [
        ("Move", ["WASD", "Arrows"], ["Left stick"]),
        ("Walk", ["Hold Ctrl"], ["Tilt stick gently"]),
        ("Jump", ["Space"], [pad.Bottom, pad.Top]),
        ("Attack", ["J"], [pad.Left]),
        ("Smash", ["K"], ["Right stick"]),
        ("Special", ["U"], [pad.Right]),
        ("Shield / Dodge", ["L", "Shift"], [pad.LeftTrigger, pad.RightTrigger, pad.LeftBumper]),
        ("Grab", ["H"], [pad.RightBumper]),
        ("Move sets", ["F1"], [pad.Menu]),
        ("Connection info", ["F3"], [pad.View]),
        ("Leave match", ["Esc"], [pad.Menu, "Leave"]),
    ];

    /// <summary>Names the buttons of the device in use, and only those.</summary>
    private static (string Title, string Body)[] Basics(string attack, string smash, string special, string shield, string grab) =>
    [
        ("Tilts & Aerials", $"Direction + Attack ({attack}), on the ground or in mid-air. Tap Shield just before landing to recover twice as fast."),
        ("Smash Attacks", $"Direction + Smash ({smash}). Hold to charge for heavier damage and launch."),
        ("Specials & Recovery", $"Press Special ({special}) neutral, side, up, or down. Up Special helps you recover to the stage."),
        ("Shield & Dodge", $"Hold Shield ({shield}) to block. Press side to roll, down to spot-dodge, or Shield in mid-air to air-dodge."),
        ("Grab & Throw", $"Press Grab ({grab}) up close. Tap Attack to pummel, or push a direction to throw."),
        ("Knockdown & Tech", "Strong hits knock you down. Tap Shield right before landing to spring up, or up, roll or attack from the floor."),
        ("Knockouts", "Higher damage % launches you farther. Send opponents past the blast zones to take their lives."),
    ];

    private readonly bool _isOverlay;
    private Character _character;
    private int _color;
    private bool _showsMoves;

    private readonly InkButton _controlsTab = InkButton.ForDark("Controls", 28);
    private readonly InkButton _movesTab = InkButton.ForDark("Move sets", 28);
    private readonly InkButton _close;

    /// <summary>Only during a match. On a controller this is the way out of it.</summary>
    private readonly InkButton _leave = InkButton.ForDark("Leave", 28);

    /// <summary>Also only during a match, because a controller opens this screen and not the pause menu.</summary>
    private readonly InkButton _settings = InkButton.ForDark("Settings", 20);

    private readonly Control _controlsPage = new();

    /// <summary>The part of the controls page that names keys and buttons. It is made again when the device changes.</summary>
    private readonly Control _controlsTable = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Control _movesPage = new();
    private readonly List<FighterTile> _tiles = [];
    private readonly Node2D _pictures = new();
    private readonly Label _fighterName = Look.Label("", Look.Shout, 28, Look.Paper);
    private readonly Label _tagline = Look.Label("", Look.Plain, 14, Look.Cream);
    private readonly Label _stats = Look.Label("", Look.PlainBold, 13, Accent);
    private readonly Label _kitHeading = Look.Label("", Look.PlainBold, 12, Accent);
    private readonly Label _styleNote = Look.Label("", Look.Plain, 13, Look.Cream);
    private readonly (Label Slot, Label Keys, Label Name, Label Desc)[] _specialRows = new (Label, Label, Label, Label)[4];
    private readonly (Label Slot, Label Name, Label Damage)[] _groundRows = KitRows(FighterGuide.Ground.Length);
    private readonly (Label Slot, Label Name, Label Damage)[] _aerialRows = KitRows(FighterGuide.Aerials.Length);
    private readonly (Label Slot, Label Name, Label Damage)[] _grabRows = KitRows(FighterGuide.Grabs.Length);

    public HowToPlayScreen(Character initialCharacter, int color, bool isOverlay, bool startOnMoves = false)
    {
        _character = initialCharacter;
        _color = color;
        _isOverlay = isOverlay;
        _showsMoves = startOnMoves;
        _close = InkButton.ForDark(isOverlay ? "Resume" : "Back", 28);
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to close the screen or overlay.</summary>
    public event Action? Closed;

    /// <summary>The player wants to leave the match that goes on underneath.</summary>
    public event Action? LeaveChosen;

    /// <summary>The player wants to change the settings during the match.</summary>
    public event Action? SettingsChosen;

    public override void _EnterTree() => InputDevices.Changed += ShowDevice;
    public override void _ExitTree() => InputDevices.Changed -= ShowDevice;

    public override void _Ready()
    {
        _controlsTab.Position = new Vector2(450, 20);
        _movesTab.Position = new Vector2(664, 20);
        _leave.Position = new Vector2(1240 - _leave.CustomMinimumSize.X, 20);
        var closeRight = _isOverlay ? _leave.Position.X - 12 : 1240;
        _close.Position = new Vector2(closeRight - _close.CustomMinimumSize.X, 20);

        _controlsTab.Pressed += () => ShowTab(moves: false);
        _movesTab.Pressed += () => ShowTab(moves: true);
        _close.Pressed += () => Closed?.Invoke();
        _leave.Pressed += () => LeaveChosen?.Invoke();
        _settings.Pressed += () => SettingsChosen?.Invoke();

        BuildControlsPage();
        BuildMovesPage();
        AddChild(_controlsPage);
        AddChild(_movesPage);

        AddChild(_controlsTab);
        AddChild(_movesTab);
        AddChild(_close);
        if (_isOverlay)
        {
            AddChild(_leave);
            _close.FocusNeighborRight = _close.GetPathTo(_leave);
            _leave.FocusNeighborLeft = _leave.GetPathTo(_close);
            _settings.FocusNeighborTop = _settings.GetPathTo(_controlsTab);
        }

        _controlsTab.FocusNeighborRight = _controlsTab.GetPathTo(_movesTab);
        _movesTab.FocusNeighborLeft = _movesTab.GetPathTo(_controlsTab);
        _movesTab.FocusNeighborRight = _movesTab.GetPathTo(_close);
        _close.FocusNeighborLeft = _close.GetPathTo(_movesTab);
        for (var i = 0; i < _tiles.Count; i++)
        {
            _tiles[i].FocusNeighborTop = _tiles[i].GetPathTo(_movesTab);
            if (i > 0)
            {
                _tiles[i].FocusNeighborLeft = _tiles[i].GetPathTo(_tiles[i - 1]);
                _tiles[i - 1].FocusNeighborRight = _tiles[i - 1].GetPathTo(_tiles[i]);
            }
        }

        ShowDevice();
        ShowTab(_showsMoves, moveFocus: Visible);
    }

    /// <summary>Names the keys or buttons of the device in use everywhere on the screen.</summary>
    private void ShowDevice()
    {
        FillControlsTable();
        var pad = InputDevices.Pad;
        _kitHeading.Text = "THE REST OF THE KIT  ·  " + (InputDevices.UsesPad
            ? $"{pad.Left} Attack  ·  Right stick Smash  ·  {pad.RightBumper} Grab"
            : "J Attack  ·  K Smash  ·  H Grab");
        SelectFighter(_character);
        QueueRedraw();
    }

    /// <summary>Opens the overlay focused on a specific fighter and tab.</summary>
    public void OpenOn(Character character, int color, bool showMoves)
    {
        _character = character;
        _color = color;
        SelectFighter(character);
        ShowTab(showMoves, moveFocus: true);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || !@event.IsActionPressed("ui_cancel"))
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
            DrawRect(new Rect2(0, 0, 1280, 92), new Color("101416f5"));
            DrawLine(new Vector2(0, 92), new Vector2(1280, 92), Divider, 2);
        }
        else
        {
            Backdrop.DrawGround(this);
            Backdrop.DrawDarkCorner(this, [new(0, 96), new(1280, 74), new(1280, 0), new(0, 0)]);
            Backdrop.DrawDarkCorner(this, [new(0, 698), new(1280, 682), new(1280, 720), new(0, 720)]);
        }

        // Main content card.
        DrawRect(new Rect2(40, 108, 1200, 578), CardBg);
        DrawRect(new Rect2(40, 108, 1200, 578), Divider, filled: false, width: 2);

        // Header title.
        DrawSetTransform(new Vector2(48, 62), Mathf.DegToRad(-1.5f));
        DrawString(Look.Shout, Vector2.Zero, "How to play", fontSize: 40, modulate: Look.Paper);
        DrawSetTransform(Vector2.Zero);

        // Active tab underline.
        var activeTab = _showsMoves ? _movesTab : _controlsTab;
        DrawRect(new Rect2(activeTab.Position.X + 20, activeTab.Position.Y + activeTab.Size.Y - 2, activeTab.Size.X - 40, 4), Accent);

        if (_isOverlay)
        {
            DrawString(
                Look.Plain, new Vector2(40, 708), $"Match continues in the background  ·  Press {CloseKeys()} to close",
                HorizontalAlignment.Center, 1200, 14, Look.Cream);
        }
    }

    private static string CloseKeys() =>
        InputDevices.UsesPad ? $"{InputDevices.Pad.Menu} or {InputDevices.Pad.Right}" : "F1 or Esc";

    private void ShowTab(bool moves, bool moveFocus = false)
    {
        _showsMoves = moves;
        _controlsPage.Visible = !moves;
        _movesPage.Visible = moves;
        QueueRedraw();

        if (moves && _tiles.Count > 0)
        {
            var chosen = _tiles.Find(tile => tile.Character == _character) ?? _tiles[0];
            _controlsTab.FocusNeighborBottom = _controlsTab.GetPathTo(chosen);
            _movesTab.FocusNeighborBottom = _movesTab.GetPathTo(chosen);
            _close.FocusNeighborBottom = _close.GetPathTo(_tiles[^1]);
            _leave.FocusNeighborBottom = _isOverlay ? _leave.GetPathTo(_tiles[^1]) : default;
            if (moveFocus)
                chosen.SelectQuietly();
        }
        else
        {
            foreach (var item in _isOverlay ? new[] { _controlsTab, _movesTab, _close, _leave } : [_controlsTab, _movesTab, _close])
                item.FocusNeighborBottom = _isOverlay ? item.GetPathTo(_settings) : new NodePath(".");
            if (moveFocus)
                _controlsTab.SelectQuietly();
        }
    }

    private void BuildControlsPage()
    {
        _controlsPage.SetAnchorsPreset(LayoutPreset.FullRect);
        _controlsPage.MouseFilter = MouseFilterEnum.Ignore;

        // Left column: keybindings table.
        var inputsHeading = Look.Label("INPUTS", Look.Shout, 24, Accent);
        inputsHeading.Position = new Vector2(72, 128);
        _controlsPage.AddChild(inputsHeading);
        if (_isOverlay)
        {
            _settings.Position = new Vector2(716 - _settings.CustomMinimumSize.X, 123);
            _settings.FocusNeighborBottom = new NodePath(".");
            _controlsPage.AddChild(_settings);
        }

        _controlsPage.AddChild(_controlsTable);

        // Vertical divider between columns.
        _controlsPage.AddChild(new ColorRect { Position = new Vector2(746, 130), Size = new Vector2(2, 532), Color = Divider });

        var basicsHeading = Look.Label("COMBAT BASICS", Look.Shout, 24, Accent);
        basicsHeading.Position = new Vector2(776, 128);
        _controlsPage.AddChild(basicsHeading);
    }

    private void FillControlsTable()
    {
        foreach (var child in _controlsTable.GetChildren())
        {
            _controlsTable.RemoveChild(child);
            child.QueueFree();
        }

        // The column of the device that is not in use stays, but steps back.
        var pad = InputDevices.Pad;
        var usesPad = InputDevices.UsesPad;
        var faded = new Color(1, 1, 1, 0.4f);

        var colAction = Look.Label("Action", Look.PlainBold, 14, Look.Cream);
        colAction.Position = new Vector2(72, 168);
        var colKeys = Look.Label("Keyboard", Look.PlainBold, 14, usesPad ? Look.Cream : Accent);
        colKeys.Position = new Vector2(270, 168);
        var padTitle = InputDevices.HasPad ? InputDevices.Capitalise(pad.Device) : "Controller (Xbox names)";
        var colPad = Look.Label(padTitle, Look.PlainBold, 14, usesPad ? Accent : Look.Cream);
        colPad.Position = new Vector2(490, 168);
        _controlsTable.AddChild(colAction);
        _controlsTable.AddChild(colKeys);
        _controlsTable.AddChild(colPad);

        var headerRule = new ColorRect { Position = new Vector2(72, 194), Size = new Vector2(646, 2), Color = Divider };
        _controlsTable.AddChild(headerRule);

        const float rowTop = 202;
        const float rowHeight = 42;
        var bindings = Bindings(pad);
        for (var i = 0; i < bindings.Length; i++)
        {
            var y = rowTop + i * rowHeight;
            if (i % 2 == 1)
            {
                _controlsTable.AddChild(new ColorRect
                {
                    Position = new Vector2(66, y),
                    Size = new Vector2(658, rowHeight),
                    Color = RowStripe,
                });
            }

            var (action, keys, pads) = bindings[i];
            var actionLabel = Look.Label(action, Look.PlainBold, 15, Look.Paper);
            actionLabel.Position = new Vector2(72, y + 10);
            _controlsTable.AddChild(actionLabel);

            var keyRow = CreateBadgeRow(keys, isController: false);
            keyRow.Position = new Vector2(270, y + 6);
            keyRow.Modulate = usesPad ? faded : Colors.White;
            _controlsTable.AddChild(keyRow);

            var padRow = CreateBadgeRow(pads, isController: true);
            padRow.Position = new Vector2(490, y + 6);
            padRow.Modulate = usesPad ? Colors.White : faded;
            _controlsTable.AddChild(padRow);
        }

        // Right column: combat basics.
        var basicsStack = new VBoxContainer { Position = new Vector2(776, 166), Size = new Vector2(432, 496) };
        basicsStack.AddThemeConstantOverride("separation", 4);
        var basics = usesPad
            ? Basics(pad.Left, "Right stick", pad.Right, pad.LeftTrigger, pad.RightBumper)
            : Basics("J", "K", "U", "L or Shift", "H");
        foreach (var (title, body) in basics)
        {
            var panel = new PanelContainer();
            var style = CreatePanelStyle(PanelBg, accentLeft: true);
            style.ContentMarginTop = style.ContentMarginBottom = 4;
            panel.AddThemeStyleboxOverride("panel", style);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 1);
            box.AddChild(Look.Label(title, Look.PlainBold, 15, Look.Paper));

            var desc = Look.Label(body, Look.Plain, 13, Look.Cream);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.CustomMinimumSize = new Vector2(400, 0);
            box.AddChild(desc);

            panel.AddChild(box);
            basicsStack.AddChild(panel);
        }

        _controlsTable.AddChild(basicsStack);
    }

    private void BuildMovesPage()
    {
        _movesPage.SetAnchorsPreset(LayoutPreset.FullRect);
        _movesPage.MouseFilter = MouseFilterEnum.Ignore;

        // Top fighter selector tiles.
        var totalWidth = Roster.All.Length * TileSize + (Roster.All.Length - 1) * TileGap;
        var startX = (1280 - totalWidth) / 2;
        for (var i = 0; i < Roster.All.Length; i++)
        {
            var character = Roster.All[i];
            var tile = new FighterTile(character, isOnDark: true)
            {
                Position = new Vector2(startX + i * (TileSize + TileGap), TileTop),
                Size = new Vector2(TileSize, TileSize),
            };
            tile.FocusEntered += () => SelectFighter(character);
            tile.Pressed += () => SelectFighter(character);
            _movesPage.AddChild(tile);
            _tiles.Add(tile);
        }

        // Divider below selector strip.
        _movesPage.AddChild(new ColorRect { Position = new Vector2(68, 228), Size = new Vector2(1144, 2), Color = Divider });

        // Fighter sprite layer (shader-tinted Winner + tile portraits).
        _pictures.Material = FighterSprites.Material;
        _pictures.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _pictures.Draw += DrawFighterPictures;
        _movesPage.AddChild(_pictures);

        // Left showcase labels below the Winner sprite.
        _fighterName.Position = new Vector2(64, 514);
        _fighterName.Size = new Vector2(308, 40);
        _fighterName.HorizontalAlignment = HorizontalAlignment.Center;
        _movesPage.AddChild(_fighterName);

        _stats.Position = new Vector2(64, 558);
        _stats.Size = new Vector2(308, 22);
        _stats.HorizontalAlignment = HorizontalAlignment.Center;
        _movesPage.AddChild(_stats);

        _tagline.Position = new Vector2(68, 588);
        _tagline.Size = new Vector2(300, 76);
        _tagline.HorizontalAlignment = HorizontalAlignment.Center;
        _tagline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _movesPage.AddChild(_tagline);

        // Vertical divider between showcase and abilities.
        _movesPage.AddChild(new ColorRect { Position = new Vector2(388, 246), Size = new Vector2(2, 418), Color = Divider });

        // Right panel: specials, then the rest of the kit.
        var specialsHeading = Look.Label("SPECIAL ABILITIES", Look.Shout, 20, Accent);
        specialsHeading.Position = new Vector2(414, 236);
        _movesPage.AddChild(specialsHeading);

        var specialsStack = new VBoxContainer { Position = new Vector2(414, 262), Size = new Vector2(796, 196) };
        specialsStack.AddThemeConstantOverride("separation", 4);
        for (var i = 0; i < 4; i++)
        {
            var card = new PanelContainer { CustomMinimumSize = new Vector2(796, 46) };
            var style = CreatePanelStyle(PanelBg, accentLeft: true);
            style.ContentMarginTop = style.ContentMarginBottom = 4;
            card.AddThemeStyleboxOverride("panel", style);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);

            var left = new VBoxContainer { CustomMinimumSize = new Vector2(148, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            left.AddThemeConstantOverride("separation", 0);
            var slot = Look.Label("", Look.PlainBold, 11, Accent);
            var keys = Look.Label("", Look.PlainBold, 12, Look.Paper);
            left.AddChild(slot);
            left.AddChild(keys);

            var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            right.AddThemeConstantOverride("separation", 0);
            var name = Look.Label("", Look.PlainBold, 14, Look.Paper);
            var desc = Look.Label("", Look.Plain, 12, Look.Cream);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.CustomMinimumSize = new Vector2(600, 0);
            right.AddChild(name);
            right.AddChild(desc);

            row.AddChild(left);
            row.AddChild(right);
            card.AddChild(row);
            specialsStack.AddChild(card);
            _specialRows[i] = (slot, keys, name, desc);
        }

        _movesPage.AddChild(specialsStack);

        _kitHeading.Position = new Vector2(414, 466);
        _movesPage.AddChild(_kitHeading);

        AddKitColumn("GROUND", 414, FighterGuide.Ground, _groundRows);
        AddKitColumn("AERIALS", 682, FighterGuide.Aerials, _aerialRows);
        AddKitColumn("GRABS", 950, FighterGuide.Grabs, _grabRows);

        _styleNote.Position = new Vector2(414, 640);
        _styleNote.Size = new Vector2(796, 36);
        _styleNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _movesPage.AddChild(_styleNote);
    }

    private void AddKitColumn(string title, float x, MoveId[] moves, (Label Slot, Label Name, Label Damage)[] rows)
    {
        var heading = Look.Label(title, Look.PlainBold, 12, Accent);
        heading.Position = new Vector2(x, 488);
        _movesPage.AddChild(heading);

        for (var i = 0; i < moves.Length; i++)
        {
            var row = new HBoxContainer
            {
                Position = new Vector2(x, 506 + i * 16),
                Size = new Vector2(252, 16),
                CustomMinimumSize = new Vector2(252, 16),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            row.AddThemeConstantOverride("separation", 6);

            var slot = Look.Label("", Look.PlainBold, 12, Look.Paper);
            slot.CustomMinimumSize = new Vector2(70, 16);
            slot.ClipText = true;

            var name = Look.Label("", Look.Plain, 11, Look.Cream);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.ClipText = true;

            var damage = Look.Label("", Look.PlainBold, 11, Accent);
            damage.CustomMinimumSize = new Vector2(72, 16);
            damage.HorizontalAlignment = HorizontalAlignment.Right;
            damage.ClipText = true;

            row.AddChild(slot);
            row.AddChild(name);
            row.AddChild(damage);
            _movesPage.AddChild(row);
            rows[i] = (slot, name, damage);
        }
    }

    private static (Label Slot, Label Name, Label Damage)[] KitRows(int count) =>
        new (Label, Label, Label)[count];

    private void SelectFighter(Character character)
    {
        _character = character;
        var guide = FighterGuide.For(character.Kind);
        var (weight, speed, fall) = FighterGuide.StatsOf(character.Kind);

        var nameSize = 28;
        while (nameSize > 16 && Look.Shout.GetStringSize(character.Name, fontSize: nameSize).X > 304)
            nameSize--;
        _fighterName.AddThemeFontSizeOverride("font_size", nameSize);
        _fighterName.Text = character.Name;
        _stats.Text = $"{weight}  ·  {speed}  ·  {fall}";
        _tagline.Text = guide.Tagline;
        _styleNote.Text = guide.StyleNote;

        for (var i = 0; i < 4; i++)
        {
            var special = guide.Specials[i];
            var (slot, keys, name, desc) = _specialRows[i];
            slot.Text = special.Slot.ToUpperInvariant() + " SPECIAL";
            keys.Text = special.Direction + (InputDevices.UsesPad ? InputDevices.Pad.Right : "U");
            name.Text = special.Name;
            desc.Text = special.Description;
        }

        FillKit(character.Kind, FighterGuide.Ground, _groundRows);
        FillKit(character.Kind, FighterGuide.Aerials, _aerialRows);
        FillKit(character.Kind, FighterGuide.Grabs, _grabRows);

        var tint = Look.ColorOf(_color);
        foreach (var tile in _tiles)
            tile.Show(tile.Character == character, tint);
        _pictures.QueueRedraw();
    }

    private static void FillKit(FighterKind kind, MoveId[] moves, (Label Slot, Label Name, Label Damage)[] rows)
    {
        for (var i = 0; i < moves.Length; i++)
        {
            var ability = FighterGuide.Ability(kind, moves[i]);
            rows[i].Slot.Text = ability.Slot;
            rows[i].Name.Text = ability.Name;
            rows[i].Damage.Text = ability.Damage;
        }
    }

    private void DrawFighterPictures()
    {
        var tint = Look.ColorOf(_color);
        foreach (var tile in _tiles)
        {
            _pictures.DrawTextureRect(
                FighterSprites.For(tile.Character!).Portrait,
                new Rect2(tile.Position + new Vector2(9, 1), 68, 68),
                tile: false, tint);
        }

        var winner = FighterSprites.For(_character).Winner;
        const float height = 250;
        var width = height * winner.GetWidth() / winner.GetHeight();
        if (width > 290)
            width = 290;
        var drawHeight = width * winner.GetHeight() / winner.GetWidth();
        _pictures.DrawTextureRect(
            winner,
            new Rect2(new Vector2(218 - width / 2, 502 - drawHeight), width, drawHeight),
            tile: false, tint);
    }

    private static HBoxContainer CreateBadgeRow(string[] labels, bool isController)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        foreach (var text in labels)
        {
            row.AddChild(KeyCap.Create(text, isController, 13));
        }

        return row;
    }

    private static StyleBoxFlat CreatePanelStyle(Color bg, bool accentLeft)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = accentLeft ? Accent : Divider,
            BorderWidthLeft = accentLeft ? 4 : 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = 14,
            ContentMarginTop = 8,
            ContentMarginRight = 14,
            ContentMarginBottom = 8,
        };
        box.SetCornerRadiusAll(4);
        return box;
    }
}
