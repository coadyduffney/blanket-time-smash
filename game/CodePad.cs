using Bts.Lobby;
using Godot;

namespace Bts.Game;

/// <summary>
/// Letters to choose a join code from with a controller. It lies over the menu until it is closed. The back button
/// takes letters away first, and only closes it once there are none left. Start joins.
/// </summary>
internal sealed partial class CodePad : Control
{
    private const int Columns = 8;
    private const float Gap = 10;
    private const float BoxStep = 78;

    private static readonly Vector2 KeySize = new(72, 58);
    private static readonly Vector2 KeysCorner = new((1280 - Columns * KeySize.X - (Columns - 1) * Gap) / 2, 258);
    private static readonly Vector2 BoxSize = new(66, 74);
    private static readonly Rect2 Card = new(270, 62, 740, 596);
    private static readonly Color Accent = new("e58036");

    private readonly List<Button> _keys = [];
    private readonly InkButton _join = InkButton.ForDark("Join", 34);
    private readonly InkButton _back = InkButton.ForDark("Back", 34);
    private string _code;

    /// <param name="typed">What to start with. Anything that no code contains is left out.</param>
    public CodePad(string typed)
    {
        _code = string.Concat(typed.ToUpperInvariant().Where(JoinCode.Alphabet.Contains).Take(JoinCode.Length));
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>The player wants to join with this code, which is complete.</summary>
    public event Action<string>? Chosen;

    /// <summary>The player wants to go back to the menu. What they have so far is worth keeping.</summary>
    public event Action<string>? Closed;

    public override void _Ready()
    {
        foreach (var letter in JoinCode.Alphabet)
            AddKey(letter.ToString(), 26, () => Add(letter));
        AddKey("Delete", 15, Delete);

        _join.Position = new Vector2(640 - 24 - _join.CustomMinimumSize.X, 540);
        _back.Position = new Vector2(640 + 24, 540);
        _join.Pressed += () => Chosen?.Invoke(_code);
        _back.Pressed += () => Closed?.Invoke(_code);
        AddChild(_join);
        AddChild(_back);
        AddChild(CreateHints());
        ConnectKeys();

        Refresh();
        if (_join.Disabled)
            _keys[0].GrabFocus();
        else
            _join.SelectQuietly();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (InputDevices.IsCopy)
            return;

        var isBack = @event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B };
        if (isBack ? _code.Length == 0 : @event.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Sounds.Play("menu_choose");
            Closed?.Invoke(_code);
        }
        else if (@event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start })
        {
            GetViewport().SetInputAsHandled();
            if (_join.Disabled)
                return;
            Sounds.Play("menu_choose");
            Chosen?.Invoke(_code);
        }
        else if (isBack || @event is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X }
            or InputEventKey { Pressed: true, Keycode: Key.Backspace })
        {
            GetViewport().SetInputAsHandled();
            Sounds.Play("menu_choose");
            Delete();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Unicode: > 0 and < 128 } key)
        {
            // Whoever has a keyboard after all can just type.
            var letter = char.ToUpperInvariant((char)key.Unicode);
            if (!JoinCode.Alphabet.Contains(letter))
                return;

            GetViewport().SetInputAsHandled();
            Sounds.Play("menu_choose");
            Add(letter);
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 1280, 720), new Color("080a0bb8"));
        DrawRect(Card, new Color("101416f5"));
        DrawRect(Card, new Color("2b343b"), filled: false, width: 2);
        DrawString(Look.Shout, new Vector2(Card.Position.X, 116), "Enter the code", HorizontalAlignment.Center, Card.Size.X, 34, Look.Paper);

        var left = 640 - ((JoinCode.Length - 1) * BoxStep + BoxSize.X) / 2;
        for (var i = 0; i < JoinCode.Length; i++)
        {
            var box = new Rect2(new Vector2(left + i * BoxStep, 146), BoxSize);
            DrawRect(box, Look.Paper);
            if (i < _code.Length)
                DrawString(Look.Shout, box.Position + new Vector2(0, 54), _code[i].ToString(), HorizontalAlignment.Center, BoxSize.X, 42, Look.Soot);
            else if (i == _code.Length)
                DrawRect(box.Grow(3), Accent, filled: false, width: 4); // The next letter goes here.
        }
    }

    private void Add(char letter)
    {
        if (_code.Length == JoinCode.Length)
            return;

        _code += letter;
        Refresh();
        if (!_join.Disabled)
            _join.GrabFocus();
    }

    private void Delete()
    {
        if (_code.Length == 0)
            return;

        // Join cannot be pressed without a whole code, and lets go of the focus as soon as it is disabled.
        var wasOnJoin = _join.HasFocus();
        _code = _code[..^1];
        Refresh();
        if (wasOnJoin)
            _keys[0].GrabFocus();
    }

    private void Refresh()
    {
        _join.Disabled = _code.Length < JoinCode.Length;
        _join.FocusMode = _join.Disabled ? FocusModeEnum.None : FocusModeEnum.All;
        _join.QueueRedraw();

        // Down from the keys leads to whatever makes sense next.
        var below = _join.Disabled ? _back : _join;
        foreach (var key in _keys.TakeLast(Columns))
            key.FocusNeighborBottom = key.GetPathTo(below);
        foreach (var key in _keys.Take(Columns))
            key.FocusNeighborTop = key.GetPathTo(below);
        _back.FocusNeighborLeft = _back.FocusNeighborRight = _back.GetPathTo(below);
        QueueRedraw();
    }

    /// <summary>Every row goes round, so that no letter is far away and nothing leads to the menu underneath.</summary>
    private void ConnectKeys()
    {
        for (var i = 0; i < _keys.Count; i++)
        {
            var row = i / Columns * Columns;
            var right = _keys[row + (i + 1) % Columns];
            _keys[i].FocusNeighborRight = _keys[i].GetPathTo(right);
            right.FocusNeighborLeft = right.GetPathTo(_keys[i]);
            if (i + Columns >= _keys.Count)
                continue;

            var below = _keys[i + Columns];
            _keys[i].FocusNeighborBottom = _keys[i].GetPathTo(below);
            below.FocusNeighborTop = below.GetPathTo(_keys[i]);
        }

        var lastRow = _keys.Count - Columns;
        foreach (var (item, above, beside) in new[] { (_join, 2, _back), (_back, 5, _join) })
        {
            item.FocusNeighborTop = item.GetPathTo(_keys[lastRow + above]);
            item.FocusNeighborBottom = item.GetPathTo(_keys[above]);
            item.FocusNeighborLeft = item.FocusNeighborRight = item.GetPathTo(beside);
        }
    }

    private void AddKey(string text, int fontSize, Action press)
    {
        var place = new Vector2(_keys.Count % Columns, _keys.Count / Columns);
        var key = new Button
        {
            Text = text,
            Position = KeysCorner + place * (KeySize + Gap * Vector2.One),
            Size = KeySize,
        };
        key.AddThemeFontOverride("font", Look.PlainBold);
        key.AddThemeFontSizeOverride("font_size", fontSize);
        foreach (var state in new[] { "font_color", "font_hover_color" })
            key.AddThemeColorOverride(state, Look.Paper);
        foreach (var state in new[] { "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            key.AddThemeColorOverride(state, Look.Soot);
        foreach (var state in new[] { "normal", "hover" })
            key.AddThemeStyleboxOverride(state, CreateFace(new Color("263038")));
        foreach (var state in new[] { "focus", "pressed", "hover_pressed" })
            key.AddThemeStyleboxOverride(state, CreateFace(Accent));
        key.MouseEntered += () => key.GrabFocus();
        key.FocusEntered += () => Sounds.Play("menu_move");
        key.Pressed += () =>
        {
            Sounds.Play("menu_choose");
            press();
        };
        AddChild(key);
        _keys.Add(key);
    }

    private static StyleBoxFlat CreateFace(Color color)
    {
        var face = new StyleBoxFlat { BgColor = color };
        face.SetCornerRadiusAll(5);
        return face;
    }

    private static CenterContainer CreateHints()
    {
        var hints = new HBoxContainer();
        hints.AddThemeConstantOverride("separation", 8);
        var pad = InputDevices.Pad;
        foreach (var (button, action) in new[] { (pad.Bottom, "Choose"), (pad.Right, "Delete, or back"), (pad.Menu, "Join") })
        {
            hints.AddChild(KeyCap.Create(button, isPad: true, 13));
            var label = Look.Label(action, Look.Plain, 14, Look.Cream);
            label.CustomMinimumSize = new Vector2(70, 0);
            hints.AddChild(label);
        }

        var middle = new CenterContainer { Position = new Vector2(Card.Position.X, 614), Size = new Vector2(Card.Size.X, 30) };
        middle.AddChild(hints);
        return middle;
    }
}
