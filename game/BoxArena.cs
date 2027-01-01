using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Draws a match as plain boxes, with everything up to the boundary in view.</summary>
public sealed partial class BoxArena : Node2D
{
    /// <summary>Pixels per unit, which leaves a small margin above and below the boundary.</summary>
    private const float Zoom = 0.5f;

    private const float FloorThickness = 20;
    private const int TagFontSize = 12;
    private const int TagLineHeight = 15;

    private static readonly Vector2 ScreenCentre = new(640, 360);
    private static readonly Color Outside = new("171c1f");
    private static readonly Color Inside = new("1c2225");
    private static readonly Color AttackFill = new("e0202b8c");
    private static readonly Color AttackEdge = new("ff5b52");

    private static readonly Color[] PlayerColors =
    [
        new("e8352e"), new("2f7de1"), new("f2c230"), new("3daa5c"),
        new("9b5de0"), new("f08bc0"), new("27b7b7"), new("e9e4d4"),
    ];

    private MatchState? _state;
    private IReadOnlyList<string> _names = [];

    /// <summary>Draws the state from now on. It is only read, and has to be shown again after it changes.</summary>
    public void Show(MatchState state, IReadOnlyList<string> names)
    {
        _state = state;
        _names = names;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_state is null)
            return;

        DrawRect(new Rect2(Vector2.Zero, 2 * ScreenCentre), Outside);
        DrawRect(
            Area(-BoxRules.BoundaryX, BoxRules.BoundaryBottom, 2 * BoxRules.BoundaryX,
                BoxRules.BoundaryTop - BoxRules.BoundaryBottom),
            Inside);
        DrawRect(
            Area(-BoxRules.FloorHalfWidth, -FloorThickness, 2 * BoxRules.FloorHalfWidth, FloorThickness),
            Look.Cream);

        // Tags go over every box, and player 0 goes over the others.
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawBox(_state.Fighters[player], PlayerColors[player]);
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawAttack(_state.Fighters[player]);
        for (var player = _state.PlayerCount - 1; player >= 0; player--)
            DrawTag(_state.Fighters[player], _names[player], PlayerColors[player]);
    }

    private void DrawBox(in BoxFighter fighter, Color color)
    {
        if (!fighter.Active)
            return;

        var feet = ToUnits(fighter.Pos);
        DrawRect(Area(feet.X - BoxRules.BoxWidth / 2f, feet.Y, BoxRules.BoxWidth, BoxRules.BoxHeight), color);
    }

    /// <summary>The area in which the attack hits, while it can.</summary>
    private void DrawAttack(in BoxFighter fighter)
    {
        if (!fighter.Active
            || fighter.AttackTicks is < BoxRules.AttackFirstActiveTick or > BoxRules.AttackLastActiveTick)
            return;

        var feet = ToUnits(fighter.Pos);
        var near = BoxRules.BoxWidth / 2f;
        var left = fighter.Facing > 0 ? feet.X + near : feet.X - near - BoxRules.AttackReach;
        var bottom = feet.Y + (BoxRules.BoxHeight - BoxRules.AttackHeight) / 2f;
        var area = Area(left, bottom, BoxRules.AttackReach, BoxRules.AttackHeight);
        DrawRect(area, AttackFill);
        DrawRect(area.Grow(-1), AttackEdge, filled: false, width: 2);
    }

    /// <summary>Name and damage, with a small arrow down to the box.</summary>
    private void DrawTag(in BoxFighter fighter, string name, Color color)
    {
        if (!fighter.Active)
            return;

        var feet = ToUnits(fighter.Pos);
        var head = ToScreen(feet.X, feet.Y + BoxRules.BoxHeight);
        DrawColoredPolygon([head, head + new Vector2(-5, -6), head + new Vector2(5, -6)], color);
        DrawTagLine(name, head + new Vector2(0, -10 - TagLineHeight));
        DrawTagLine($"{fighter.Damage}%", head + new Vector2(0, -10));
    }

    private void DrawTagLine(string text, Vector2 baselineCentre)
    {
        var width = Look.PlainBold.GetStringSize(text, fontSize: TagFontSize).X;
        var start = baselineCentre - new Vector2(width / 2, 0);
        DrawStringOutline(Look.PlainBold, start, text, fontSize: TagFontSize, size: 4, modulate: Look.Soot);
        DrawString(Look.PlainBold, start, text, fontSize: TagFontSize);
    }

    /// <summary>The place on screen of a rectangle given by its bottom left corner and size in units.</summary>
    private static Rect2 Area(float left, float bottom, float width, float height) =>
        new(ToScreen(left, bottom + height), new Vector2(width, height) * Zoom);

    /// <summary>In the rules Y points up, but on screen it points down.</summary>
    private static Vector2 ToScreen(float x, float y)
    {
        const float centreY = (BoxRules.BoundaryTop + BoxRules.BoundaryBottom) / 2f;
        return ScreenCentre + new Vector2(x, centreY - y) * Zoom;
    }

    private static Vector2 ToUnits(FixVec2 value)
    {
        float one = Fix.FromInt(1).Raw;
        return new Vector2(value.X.Raw / one, value.Y.Raw / one);
    }
}
