using Godot;

namespace Bts.Game;

/// <summary>A place on the select screen. The screen draws the picture, and this everything around it.</summary>
internal sealed partial class FighterTile : BaseButton
{
    private const float NameHeight = 24;

    private bool _isQuiet;
    private bool _isChosen;
    private Color _color;

    /// <param name="character">Null for a place that is still free, which cannot be chosen.</param>
    public FighterTile(Character? character)
    {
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

        // The black edge shows where the player is, and the pale frame and the colour what they have chosen.
        if (HasFocus())
            DrawRect(all.Grow(14), Look.Soot);
        if (_isChosen)
            DrawRect(all.Grow(7), Look.Paper);
        DrawRect(all, _isChosen ? _color.Darkened(0.45f) : Look.Soot);
        if (_isChosen)
            DrawRect(new Rect2(0, Size.Y - NameHeight, Size.X, NameHeight + 7), Look.Paper);
        DrawString(
            Look.PlainBold, new Vector2(0, Size.Y - 7), Character.Name, HorizontalAlignment.Center, Size.X,
            FontSize(Character.Name), _isChosen ? Look.Soot : Look.Paper);
    }

    private int FontSize(string name)
    {
        var size = 15;
        while (size > 9 && Look.PlainBold.GetStringSize(name, fontSize: size).X > Size.X - 8)
            size--;
        return size;
    }
}
