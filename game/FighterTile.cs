using Godot;

namespace Bts.Game;

/// <summary>A place on the select screen. The screen draws the picture, and this everything around it.</summary>
internal sealed partial class FighterTile : BaseButton, IPointable
{
    private const float NameHeight = 24;

    private static readonly Color Shade = new("2c3135");

    private readonly bool _isOnDark;
    private bool _isQuiet;
    private bool _isChosen;
    private bool _isPointed;
    private Color _color;

    /// <param name="character">Null for a place that is still free, which cannot be chosen.</param>
    /// <param name="isOnDark">Whether it lies on a dark ground, where black edges would not show.</param>
    public FighterTile(Character? character, bool isOnDark = false)
    {
        _isOnDark = isOnDark;
        Character = character;
        if (character is null)
        {
            Disabled = true;
            FocusMode = FocusModeEnum.None;
            MouseFilter = MouseFilterEnum.Ignore;
            return;
        }

        MouseEntered += () =>
        {
            if (!HasFocus())
                GrabFocus();
        };
        FocusEntered += () =>
        {
            if (!_isQuiet)
                Sounds.Play("menu_move");
            QueueRedraw();
        };
        FocusExited += QueueRedraw;
        Pressed += () => Sounds.Play("menu_choose");
    }

    public Character? Character { get; }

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
                Sounds.Play("menu_move");
            QueueRedraw();
        }
    }

    /// <summary>Marks this as the player's fighter, or not, whether or not it is selected right now.</summary>
    public void Show(bool isChosen, Color color)
    {
        _isChosen = isChosen;
        _color = color;
        QueueRedraw();
    }

    /// <summary>Selects this as a screen opens, which is not the player's doing and so makes no sound.</summary>
    public void SelectQuietly()
    {
        _isQuiet = true;
        GrabFocus();
        _isQuiet = false;
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        if (Character is null)
        {
            DrawRect(all, new Color(Look.Soot, 0.28f));
            DrawString(
                Look.Shout, new Vector2(0, Size.Y / 2 + 20), "?", HorizontalAlignment.Center, Size.X, 56,
                new Color(Look.Soot, 0.5f));
            return;
        }

        // The outer edge shows where the player is, and the pale frame and the colour what they have chosen.
        if (HasFocus() || IsPointed)
            DrawRect(all.Grow(_isOnDark ? 11 : 14), _isOnDark ? new Color("e07a2f") : Look.Soot);
        if (_isChosen)
            DrawRect(all.Grow(_isOnDark ? 5 : 7), Look.Paper);
        DrawRect(all, _isChosen ? _color.Darkened(0.45f) : _isOnDark ? Shade : Look.Soot);
        if (_isChosen)
            DrawRect(new Rect2(0, Size.Y - NameHeight, Size.X, NameHeight + (_isOnDark ? 5 : 7)), Look.Paper);
        DrawString(
            Look.PlainBold, new Vector2(0, Size.Y - 7), Character.Name, HorizontalAlignment.Center, Size.X,
            FontSize(Character.Name), _isChosen ? Look.Soot : Look.Paper);
    }

    private int FontSize(string name)
    {
        var size = 15;
        while (size > 7 && Look.PlainBold.GetStringSize(name, fontSize: size).X > Size.X - 8)
            size--;
        return size;
    }
}
