using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Shows living fighters who are off the screen in bubbles at its edge, as they are at that moment.</summary>
internal sealed partial class FighterBubbles : Node2D
{
    /// <summary>The part of the way that bubbles move to their place per tick.</summary>
    private const float Glide = 0.35f;

    /// <summary>How tall a fighter is, in radii of the bubble.</summary>
    private const float FighterSize = 1.35f;

    private readonly Bubble[] _bubbles = new Bubble[BoxRules.MaxPlayers];

    /// <param name="drawFighter">Draws a player on a canvas, with the feet at a place on it and this many pixels per unit.</param>
    public FighterBubbles(Action<CanvasItem, int, Vector2, float> drawFighter)
    {
        for (var player = 0; player < _bubbles.Length; player++)
            AddChild(_bubbles[player] = new Bubble(player, drawFighter));
    }

    public bool IsShown(int player) => _bubbles[player].Visible;

    /// <summary>Call this once per tick, after the camera has moved.</summary>
    public void Show(MatchState state, IReadOnlyList<Seat> seats, ArenaCamera camera, int localPlayer)
    {
        Span<System.Numerics.Vector2?> middles = stackalloc System.Numerics.Vector2?[state.PlayerCount];
        Span<System.Numerics.Vector2> places = stackalloc System.Numerics.Vector2[state.PlayerCount];
        for (var player = 0; player < state.PlayerCount; player++)
        {
            ref readonly var fighter = ref state.Fighters[player];
            var bubble = _bubbles[player];
            if (bubble.FallTick != fighter.FallTick)
                bubble.Visible = false; // They lost a life, and come back somewhere else.
            bubble.FallTick = fighter.FallTick;

            var middle = camera.ToSteadyScreen(MiddleOf(fighter));
            var place = new System.Numerics.Vector2(middle.X, middle.Y);
            // The camera is on its way to those who come back.
            if (fighter.Active && fighter.Motion != Motion.Return && BubbleLayout.IsOut(place, bubble.Visible))
                middles[player] = place;
        }

        BubbleLayout.Place(middles, localPlayer, places);
        var limits = ViewLimits.Of(state.Stage);
        for (var player = 0; player < state.PlayerCount; player++)
        {
            var bubble = _bubbles[player];
            if (middles[player] is not { } middle)
            {
                bubble.Visible = false;
                continue;
            }

            ref readonly var fighter = ref state.Fighters[player];
            var at = MiddleOf(fighter);
            var place = new Vector2(places[player].X, places[player].Y);
            bubble.Position = bubble.Visible ? bubble.Position.Lerp(place, Glide) : place;
            bubble.Visible = true;
            bubble.Show(
                BubbleLayout.RadiusAt(limits.HowFarOut(at.X, at.Y, state.Stage)),
                (new Vector2(middle.X, middle.Y) - bubble.Position).Normalized(),
                Look.ColorOf(seats[player].Color), Bodies.Get(fighter.Kind).Height);
        }
    }

    private static Vector2 MiddleOf(in BoxFighter fighter) =>
        BoxArena.ToUnits(fighter.Pos) + new Vector2(0, Bodies.Get(fighter.Kind).Height / 2f);

    private sealed partial class Bubble : Node2D
    {
        private static readonly Color Back = new("14181be0");

        /// <summary>What is drawn on its child is cut off at the edge of the disc.</summary>
        private readonly Node2D _disc = new() { ClipChildren = ClipChildrenMode.AndDraw };

        /// <summary>Fighters need their own layer, because only they have the shader that colours them.</summary>
        private readonly Node2D _fighter = new()
        {
            Material = FighterSprites.Material, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
        };
        private readonly Node2D _ring = new();

        private float _radius;
        private Vector2 _towards;
        private Color _color;
        private int _height = 1;

        public Bubble(int player, Action<CanvasItem, int, Vector2, float> drawFighter)
        {
            Visible = false;
            _disc.Draw += () => _disc.DrawCircle(Vector2.Zero, _radius, Back, antialiased: true);
            _fighter.Draw += () =>
                drawFighter(_fighter, player, new Vector2(0, _radius * FighterSize / 2), _radius * FighterSize / _height);
            _ring.Draw += DrawRing;
            _disc.AddChild(_fighter);
            AddChild(_disc);
            AddChild(_ring);
        }

        public int FallTick { get; set; } = BoxRules.Never;

        /// <param name="towards">The direction from the bubble to the fighter.</param>
        /// <param name="height">Of the fighter, in units.</param>
        public void Show(float radius, Vector2 towards, Color color, int height)
        {
            (_radius, _towards, _color, _height) = (radius, towards, color, height);
            _disc.QueueRedraw();
            _fighter.QueueRedraw();
            _ring.QueueRedraw();
        }

        private void DrawRing()
        {
            _ring.DrawArc(Vector2.Zero, _radius, 0, Mathf.Tau, 48, Look.Soot, 8, antialiased: true);
            var side = _towards.Orthogonal() * 10;
            var foot = _towards * (_radius + 1);
            _ring.DrawColoredPolygon([foot + side * 1.35f, foot - side * 1.35f, _towards * (_radius + 15)], Look.Soot);
            _ring.DrawArc(Vector2.Zero, _radius, 0, Mathf.Tau, 48, _color, 4, antialiased: true);
            _ring.DrawColoredPolygon([foot + side, foot - side, _towards * (_radius + 12)], _color);
        }
    }
}
