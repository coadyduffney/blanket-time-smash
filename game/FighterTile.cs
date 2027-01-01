using Godot;

namespace Bts.Game;

/// <summary>A place on the select screen. The screen draws the picture, and this everything around it.</summary>
internal sealed partial class FighterTile : BaseButton
{
    private bool _isQuiet;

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

        if (HasFocus())
            DrawRect(all.Grow(6), Look.Paper);
        DrawRect(all, Look.Soot);
        DrawString(
            Look.PlainBold, new Vector2(0, Size.Y - 9), Character.Name, HorizontalAlignment.Center, Size.X,
            FontSize(Character.Name), Look.Paper);
    }

    private int FontSize(string name)
    {
        var size = 15;
        while (size > 9 && Look.PlainBold.GetStringSize(name, fontSize: size).X > Size.X - 8)
            size--;
        return size;
    }
}
