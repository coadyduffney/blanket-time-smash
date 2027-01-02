using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>
/// Follows the fighters, as close as it can get with all of them in view, and shakes on impacts. It does not look
/// further than the limits of the stage.
/// </summary>
internal sealed class ArenaCamera
{
    private const float MinZoom = 0.5f;
    private const float MaxZoom = 1.15f;

    /// <summary>Space around the fighters, in units. There is more below, where the damage panels are.</summary>
    private const float SideMargin = 200;
    private const float TopMargin = 170;
    private const float BottomMargin = 250;

    /// <summary>The part of the way covered per tick. Moving out is faster, so nobody leaves the view.</summary>
    private const float MoveIn = 0.05f;
    private const float MoveOut = 0.16f;
    private const float LimitGlide = 0.1f;

    private const float MaxShake = 22;
    private const float ShakeFade = 0.84f;

    private static readonly Vector2 Screen = new(1280, 720);

    private readonly Random _random = new();
    private Vector2 _centre;
    private float _shake;
    private Vector2 _push;
    private Vector2 _offset;
    private bool _hasStarted;

    /// <summary>Pixels per unit.</summary>
    public float Zoom { get; private set; }

    /// <summary>How far it looks at the moment. There is more room at the top while someone comes back.</summary>
    public ViewLimits Limits { get; private set; }

    /// <summary>In the rules Y points up, but on screen it points down.</summary>
    public Vector2 ToScreen(Vector2 units) => ToSteadyScreen(units) + _offset;

    /// <summary>The same without the shaking.</summary>
    public Vector2 ToSteadyScreen(Vector2 units) =>
        Screen / 2 + new Vector2(units.X - _centre.X, _centre.Y - units.Y) * Zoom;

    /// <param name="strength">In pixels.</param>
    /// <param name="direction">Where the view is knocked to first, in units with Y up.</param>
    public void Shake(float strength, Vector2 direction)
    {
        _shake = Math.Min(MaxShake, _shake + strength);
        _push += new Vector2(direction.X, -direction.Y).Normalized() * strength;
    }

    /// <summary>Moves on by one tick.</summary>
    public void Follow(MatchState state)
    {
        var returns = false;
        for (var player = 0; player < state.PlayerCount; player++)
            returns |= state.Fighters[player] is { Active: true, Motion: Motion.Return };
        var limits = ViewLimits.Of(state.Stage, returns);
        if (_hasStarted)
            limits = limits with { Top = Mathf.Lerp(Limits.Top, limits.Top, LimitGlide) }; // Otherwise the view would jump.
        Limits = limits;

        var view = Wanted(state, limits);
        var zoom = Mathf.Clamp(Math.Min(Screen.X / view.Size.X, Screen.Y / view.Size.Y), MinZoom, MaxZoom);
        var centre = view.GetCenter();
        if (_hasStarted)
        {
            var part = zoom < Zoom ? MoveOut : MoveIn;
            zoom = Mathf.Lerp(Zoom, zoom, part);
            centre = _centre.Lerp(centre, Math.Max(part, 0.09f));
        }

        Zoom = zoom;
        var half = Screen / 2 / zoom;
        var (x, y) = limits.Hold(centre.X, centre.Y, half.X, half.Y);
        _centre = new Vector2(x, y);
        _hasStarted = true;

        var angle = _random.NextSingle() * Mathf.Tau;
        _offset = _push + Vector2.FromAngle(angle) * _shake * 0.6f;
        _shake = _shake < 0.3f ? 0 : _shake * ShakeFade;
        _push *= 0.7f;
    }

    /// <summary>The area to show, in units. Its position is the bottom left corner.</summary>
    private static Rect2 Wanted(MatchState state, ViewLimits limits)
    {
        Rect2? around = null;
        for (var player = 0; player < state.PlayerCount; player++)
        {
            if (!state.Fighters[player].Active)
                continue;

            var box = new Rect2(BoxArena.ToUnits(state.Fighters[player].Pos), 0, BoxRules.BoxHeight);

            // The nearest part of the floor stays in view, for finding the way back.
            var nearest = Mathf.Clamp(box.Position.X, -state.Stage.FloorHalfWidth, state.Stage.FloorHalfWidth);
            box = box.Expand(new Vector2(nearest, 0));
            around = around?.Merge(box) ?? box;
        }

        // Some of the floor is always in it, so something is left of it within the limits.
        return (around ?? new Rect2()).GrowIndividual(SideMargin, BottomMargin, SideMargin, TopMargin)
            .Intersection(new Rect2(-limits.Side, limits.Bottom, 2 * limits.Side, limits.Top - limits.Bottom));
    }
}
