using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>What is drawn around the moves of Lollzy. It is all worked out from the state of the match.</summary>
internal sealed class LollzyEffects(CanvasItem canvas, ArenaCamera camera)
{
    /// <summary>What flies up where a live cable lands.</summary>
    public static readonly Color Spark = new("ffe45c");

    private static readonly Color Hot = new("ff9d2e");
    private static readonly Color Cable = new("434b54");
    private static readonly Color Copper = new("d9813f");
    private static readonly Color Sweat = new("7cc8f2");

    /// <summary>A used pouch on its way.</summary>
    public void DrawPouch(Vector2 at, Vector2 size, float turn)
    {
        // A little pillow: long, with round corners, and a seam at both ends.
        var half = new Vector2(size.X * 0.75f, size.Y * 0.45f);
        foreach (var (grow, color) in new[] { (3.5f, Look.Paper), (2.2f, Look.Soot), (0f, new Color("fbf7ec")) })
        {
            Fill(color, 20, i =>
            {
                var way = Vector2.FromAngle(i * Mathf.Tau / 20);
                var round = new Vector2(
                    Mathf.Sign(way.X) * Mathf.Sqrt(Mathf.Abs(way.X)), Mathf.Sign(way.Y) * Mathf.Sqrt(Mathf.Abs(way.Y)));
                return at + (round * (half + Vector2.One * grow)).Rotated(turn);
            });
        }

        foreach (var side in new[] { -1, 1 })
        {
            var seam = new Vector2(side * half.X * 0.68f, half.Y * 0.75f);
            Line([at + seam.Rotated(turn), at + (seam * new Vector2(1, -1)).Rotated(turn)], 1.2f, new Color("b9b09a"));
        }
    }

    /// <summary>The end of a live cable, curled up as it flies.</summary>
    /// <param name="color">Of whoever threw it, for the tape around it.</param>
    public void DrawFlyingCable(Vector2 at, Vector2 size, float turn, int ticks, Color color)
    {
        var points = new Vector2[13];
        for (var i = 0; i < points.Length; i++)
            points[i] = at + (Vector2.FromAngle(i * 0.62f) * size.X * (0.28f + 0.026f * i)).Rotated(turn);
        DrawCable(points, color);
        DrawBolt(points[^1], points[^1] + Vector2.FromAngle(turn + 1.2f) * 15, ticks / 2, 4, 1);
    }

    /// <summary>Lies on the ground and sparks. It uncoils quickly, and is drawn in before it is gone.</summary>
    public void DrawLyingCable(Vector2 at, float width, int ticks, int life, Color color)
    {
        width *= Math.Min(1, 0.35f + ticks / 9f) * Math.Min(1, (life - ticks + 8) / 30f);
        DrawGlow(at + new Vector2(0, 3), new Vector2(width * 1.15f, 15 + 3 * Mathf.Sin(ticks * 0.5f)), new Color(Spark, 0.25f));
        var points = new Vector2[15];
        for (var i = 0; i < points.Length; i++)
        {
            var part = i / (points.Length - 1f);
            points[i] = at + new Vector2((part - 0.5f) * (width - 8), 4 + 2.6f * Mathf.Sin(part * 11));
        }

        DrawCable(points, color);
        // Bolts jump between places along it, and now and then into the air.
        var step = ticks / 3;
        for (var i = 0; i < 3; i++)
        {
            var from = points[(step * 5 + i * 5) % points.Length];
            DrawBolt(from, from + new Vector2(Mathf.Sin(step * 2.3f + i * 2) * 15, 13 + 9 * Mathf.Abs(Mathf.Sin(step * 1.7f + i))), step + i, 4, 1);
        }

        DrawStar(points[^1], 9 + 3 * Mathf.Sin(ticks * 0.9f), ticks * 0.4f, 1);
    }

    /// <summary>Two wires touch, and sparks run along the ground on both sides.</summary>
    public void DrawShort(in BoxFighter fighter)
    {
        const int fadeTicks = 7;
        if (!fighter.Active || fighter is not { Kind: FighterKind.Lollzy, Move: MoveId.DownSmash })
            return;
        var hit = Moves.Of(fighter).Hits[0];
        var age = fighter.AttackTicks - hit.From + 1;
        var left = hit.To + fadeTicks - fighter.AttackTicks;
        if (age <= 0 || left <= 0)
            return;

        var far = hit.Width * Math.Min(1, age / 3f);
        var faded = Math.Min(1, left / (float)fadeTicks);
        var feet = BoxArena.ToUnits(fighter.Pos);
        DrawGlow(feet + new Vector2(0, 5), new Vector2(2 * far, 20), new Color(Spark, 0.35f * faded));
        foreach (var side in new[] { -1, 1 })
        {
            for (var bolt = 0; bolt < 3; bolt++)
            {
                DrawBolt(
                    feet + new Vector2(fighter.Facing * 12, 6), feet + new Vector2(side * far * (1 - 0.16f * bolt), 3 + 9 * bolt),
                    age / 2 + bolt * 3 + side, 9, faded);
            }

            DrawStar(feet + new Vector2(side * far, 8), 10, age * 0.5f, faded);
        }
    }

    /// <summary>The top of the ladder touches a wire, and it goes through everyone up there.</summary>
    public void DrawZap(in BoxFighter fighter)
    {
        const int fadeTicks = 5;
        if (!fighter.Active || fighter is not { Kind: FighterKind.Lollzy, Move: MoveId.UpSpecial })
            return;
        var hit = Moves.Of(fighter).Hits[^1];
        var age = fighter.AttackTicks - hit.From + 1;
        var left = hit.To + fadeTicks - fighter.AttackTicks;
        if (age <= 0 || left <= 0)
            return;

        var faded = Math.Min(1, left / (float)fadeTicks);
        var middle = BoxArena.ToUnits(fighter.Pos)
            + new Vector2(fighter.Facing * (hit.X + hit.Width / 2f), hit.Y + hit.Height / 2f);
        DrawGlow(middle, new Vector2(hit.Width, hit.Height) * 1.1f, new Color(Spark, 0.3f * faded));
        for (var i = 0; i < 7; i++)
        {
            var way = Vector2.FromAngle(i * Mathf.Tau / 7 + age / 2 * 0.9f) * new Vector2(hit.Width, hit.Height) / 2;
            DrawBolt(middle + way * 0.25f, middle + way, age / 2 + i, 4, faded);
        }

        DrawStar(middle, 19, age * 0.3f, faded);
    }

    /// <summary>Lines of speed behind him while the bump works, and sweat once it wears off.</summary>
    public void DrawSpeed(in BoxFighter fighter, int tick)
    {
        var speed = Combat.SpeedOf(fighter);
        if (!fighter.Active || speed == 100)
            return;

        var feet = BoxArena.ToUnits(fighter.Pos);
        var body = Bodies.Get(fighter.Kind);
        if (speed > 100)
        {
            var isMoving = fighter.Motion is Motion.Walk or Motion.Dash or Motion.Run && fighter.AttackTicks == 0;
            for (var i = 0; i < 4; i++)
            {
                var beat = (tick * 2 + i * 7) % 20 / 20f;
                var length = (isMoving ? 30 : 9) * (1 - 0.5f * beat);
                var from = feet + new Vector2(-fighter.Facing * (body.Width / 2f + 6 + 12 * beat), 10 + i * 14);
                Line([from, from - new Vector2(fighter.Facing * length, 0)], 4.5f, new Color(Look.Soot, 0.8f * (1 - beat)));
                Line([from, from - new Vector2(fighter.Facing * length, 0)], 2.2f, new Color(Colors.White, 1 - beat));
            }

            return;
        }

        for (var i = 0; i < 2; i++)
        {
            var beat = (tick + i * 20) % 40 / 40f;
            var side = i == 0 ? 1 : -1;
            var at = feet + new Vector2(side * (17 + 9 * beat), body.Height - 2 + 7 * beat - 24 * beat * beat);
            DrawDrop(at, 6.5f, new Color(Look.Soot, 1 - beat * beat));
            DrawDrop(at, 4.3f, new Color(Sweat, 1 - beat * beat));
        }
    }

    /// <summary>A ring over his head that fills up until the baggie is ready again.</summary>
    /// <param name="head">Where the name of the fighter starts on the screen.</param>
    public void DrawOver(in BoxFighter fighter, Vector2 head)
    {
        if (fighter.RepackTicks == 0 || Moves.Get(MoveId.DownSpecial, fighter.Kind).Boost is not { } boost)
            return;
        BoxArena.DrawRing(
            canvas, head + new Vector2(0, -37), 1 - fighter.RepackTicks / (float)boost.Cooldown,
            Combat.SpeedOf(fighter) > 100 ? Colors.White : Sweat);
    }

    private void DrawCable(Vector2[] points, Color color)
    {
        foreach (var (width, part) in new[] { (9f, Look.Paper), (6.5f, Look.Soot), (3.6f, Cable) })
            Line(points, width, part);
        var half = points.Length / 2;
        Line([points[half - 1], points[half], points[half + 1]], 3.8f, color);
        Line([points[^2], points[^1]], 3.8f, Copper);
    }

    /// <summary>A jagged line that has another shape in every step.</summary>
    private void DrawBolt(Vector2 from, Vector2 to, int step, int corners, float alpha)
    {
        var across = (to - from).Orthogonal().Normalized() * Math.Min(7, (to - from).Length() * 0.25f);
        var shape = new Vector2[corners + 1];
        for (var i = 0; i <= corners; i++)
        {
            var jump = i == 0 || i == corners ? 0 : (i % 2 == 0 ? 1 : -1) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(i * 12.9f + step * 5.7f)));
            shape[i] = from.Lerp(to, i / (float)corners) + across * jump;
        }

        foreach (var (width, color) in new[] { (5.5f, Look.Soot), (3.4f, Hot), (1.9f, Spark) })
            Line(shape, width, new Color(color, alpha));
    }

    private void DrawStar(Vector2 at, float size, float turn, float alpha)
    {
        foreach (var (grow, color) in new[] { (1.35f, Look.Soot), (1.1f, Spark), (0.6f, Colors.White) })
            Fill(new Color(color, alpha), 12, i => at + Vector2.FromAngle(turn + i * Mathf.Tau / 12) * size * grow * (i % 2 == 0 ? 1 : 0.5f));
    }

    /// <summary>A drop with its tip at the top.</summary>
    private void DrawDrop(Vector2 at, float size, Color color) => Fill(
        color, 14, i => at + (i == 0 ? new Vector2(0, size * 1.5f) : Vector2.FromAngle(Mathf.Pi / 2 + i * Mathf.Tau / 14) * size * 0.7f));

    private void DrawGlow(Vector2 at, Vector2 size, Color color) => Fill(
        color, 24, i => at + Vector2.FromAngle(i * Mathf.Tau / 24) * size / 2);

    private void Line(Vector2[] points, float width, Color color) =>
        canvas.DrawPolyline([.. points.Select(camera.ToScreen)], color, width * camera.Zoom, true);

    private void Fill(Color color, int corners, Func<int, Vector2> corner) =>
        canvas.DrawColoredPolygon([.. Enumerable.Range(0, corners).Select(i => camera.ToScreen(corner(i)))], color);
}
