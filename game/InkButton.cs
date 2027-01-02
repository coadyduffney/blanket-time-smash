using Godot;

namespace Bts.Game;

/// <summary>A line of display text that sits on a dab of ink while it is selected. Pointing at it selects it.</summary>
public sealed partial class InkButton : BaseButton, IPointable
{
    /// <summary>How far the ink reaches past the button.</summary>
    private const float InkSides = 44;
    private const float InkTop = 16;
    private const float InkBottom = 14;

    private const float InkStartWidth = 0.55f;
    private const float InkSeconds = 0.13f;
    private const float DisabledAlpha = 0.6f;

    private string _text = "";
    private readonly int _fontSize;
    private readonly Vector2 _padding;
    private readonly Texture2D _ink;
    private readonly Color _color;
    private readonly Color _selectedColor;

    private float _inkWidth = 1;
    private Tween? _inkTween;
    private bool _isQuiet;
    private bool _isPointed;

    private InkButton(string text, int fontSize, Vector2 padding, string ink, Color color, Color selectedColor)
    {
        _fontSize = fontSize;
        _padding = padding;
        _ink = Look.Load<Texture2D>(ink);
        _color = color;
        _selectedColor = selectedColor;

        Text = text;
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        MouseEntered += () =>
        {
            if (!Disabled && !HasFocus())
                GrabFocus();
        };
        FocusEntered += SpreadInk;
        Pressed += () => Sounds.Play("menu_choose");
        FocusExited += QueueRedraw;
    }

    /// <summary>Whether a <see cref="Hand"/> is over it, which looks the same as being selected.</summary>
    public bool IsPointed
    {
        get => _isPointed;
        set
        {
            if (value == _isPointed)
                return;

            _isPointed = value;
            if (value)
                SpreadInk();
            else
                QueueRedraw();
        }
    }

    /// <summary>What it says. The button becomes as wide as that needs.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (value == _text)
                return;

            _text = value;
            var textWidth = Look.Shout.GetStringSize(value, fontSize: _fontSize).X;
            CustomMinimumSize = new Vector2(textWidth + 2 * _padding.X, _fontSize + 2 * _padding.Y + 4);
            Size = CustomMinimumSize;
            QueueRedraw();
        }
    }

    /// <summary>A large item for the orange menu.</summary>
    public static InkButton ForMenu(string text, int fontSize = 54) =>
        new(text, fontSize, new Vector2(38, 9), "ink-dab.png", Look.Soot, Colors.White);

    /// <summary>A smaller item for dark screens.</summary>
    public static InkButton ForDark(string text, int fontSize = 32) =>
        new(text, fontSize, new Vector2(26, 8), "ink-dab-orange.png", Look.Cream, Look.Soot);

    public override void _Draw()
    {
        var color = Disabled ? new Color(_color, DisabledAlpha) : _color;
        if (HasFocus() || IsPointed)
        {
            color = _selectedColor;
            var inkSize = new Vector2((Size.X + 2 * InkSides) * _inkWidth, Size.Y + InkTop + InkBottom);
            DrawTextureRect(_ink, new Rect2((Size.X - inkSize.X) / 2, -InkTop, inkSize), tile: false);
        }

        // Centres the font's own line in a line as high as the font size.
        var ascent = Look.Shout.GetAscent(_fontSize);
        var descent = Look.Shout.GetDescent(_fontSize);
        var baseline = _padding.Y + (_fontSize + ascent - descent) / 2;
        DrawString(Look.Shout, new Vector2(_padding.X, baseline), _text, fontSize: _fontSize, modulate: color);
    }

    /// <summary>Lets left and right change something by one step while this is selected.</summary>
    public void ChangesWith(Action<int> apply) =>
        GuiInput += input =>
        {
            var change = input.IsActionPressed("ui_right", allowEcho: true) ? 1
                : input.IsActionPressed("ui_left", allowEcho: true) ? -1 : 0;
            if (change == 0)
                return;

            AcceptEvent();

            // A stick reports every small movement while it is held to the side. Only the one that got it there counts.
            if (input is not InputEventJoypadMotion
                || Input.IsActionJustPressedByEvent(change > 0 ? "ui_right" : "ui_left", input))
                apply(change);
        };

    /// <summary>Selects this as a screen opens, which is not the player's doing and so makes no sound.</summary>
    public void SelectQuietly()
    {
        _isQuiet = true;
        GrabFocus();
        _isQuiet = false;
    }

    private void SpreadInk()
    {
        if (!_isQuiet)
            Sounds.Play("menu_move");
        _inkTween?.Kill();
        _inkTween = CreateTween();
        _inkTween.TweenMethod(Callable.From<float>(SetInkWidth), InkStartWidth, 1f, InkSeconds)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private void SetInkWidth(float width)
    {
        _inkWidth = width;
        QueueRedraw();
    }
}
