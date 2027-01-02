using Godot;

namespace Bts.Game;

/// <summary>Something that looks different while the <see cref="Hand"/> is over it.</summary>
internal interface IPointable
{
    bool IsPointed { get; set; }
}

/// <summary>A place for the hand to press that has no looks of its own. Whoever makes it draws it.</summary>
internal sealed partial class HandSpot : Control, IPointable
{
    private bool _isPointed;

    /// <summary>The hand has come over it.</summary>
    public event Action? Pointed;

    public bool IsPointed
    {
        get => _isPointed;
        set
        {
            if (value == _isPointed)
                return;

            _isPointed = value;
            QueueRedraw();
            if (value)
                Pointed?.Invoke();
        }
    }

    /// <summary>An arrow beside a value, which changes it by one step.</summary>
    /// <param name="middle">Where the arrow is.</param>
    /// <param name="direction">1 to point to the right, and -1 to the left.</param>
    public static HandSpot CreateArrow(Vector2 middle, int direction)
    {
        var arrow = new HandSpot { Size = new Vector2(44, 44), Position = middle - new Vector2(22, 22) };
        arrow.Draw += () =>
        {
            var center = arrow.Size / 2;
            if (arrow.IsPointed)
                arrow.DrawCircle(center, 21, Look.Soot, antialiased: true);
            var tip = new Vector2(9 * direction, 0);
            arrow.DrawColoredPolygon(
                [center + tip, center + new Vector2(-tip.X * 0.7f, -11), center + new Vector2(-tip.X * 0.7f, 11)],
                arrow.IsPointed ? Look.Paper : Look.Soot);
        };
        return arrow;
    }
}
