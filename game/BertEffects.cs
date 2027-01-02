using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>What is drawn around the moves of Bert BaldBeard. It is all worked out from the state of the match.</summary>
internal sealed class BertEffects(CanvasItem canvas, ArenaCamera camera)
{
    private static readonly Color Lightning = new("8fd8ff");
    private static readonly Color Dust = new("d9c7a3");
    private static readonly Color Stone = new("8b7d6b");
    private static readonly Color Gold = new("f0b93a");
    private static readonly Color Steel = new("aebcc8");

    /// <summary>A shield over his head for as long as hits do nothing to him, which is larger once it has stopped one.</summary>
    /// <param name="head">Where the name of the fighter starts on the screen.</param>
    public void DrawOver(in BoxFighter fighter, Vector2 head)
    {
        if (fighter.Kind != FighterKind.Bert || !Combat.IsGuarding(fighter))
            return;

        var guard = Moves.Of(fighter).Guard!;
        var hasBlocked = fighter.ChargeTicks > 0;
        var age = fighter.AttackTicks - (hasBlocked ? guard.Done : guard.From);
        var scale = hasBlocked ? 1.9f - 0.1f * Math.Min(4, age) : Math.Min(1.3f, 0.8f + 0.17f * age);
        var middle = head - new Vector2(0, 30 + 25 * scale);
        Vector2[] shape =
        [
            new(0, -17), new(7, -14), new(15, -13), new(15, 0), new(12, 8), new(7, 14), new(0, 19),
            new(-7, 14), new(-12, 8), new(-15, 0), new(-15, -13), new(-7, -14),
        ];
        Part(Look.Paper, Grown(6));
        Part(Look.Soot, Grown(4));
        Part(Gold, Grown(1.5f));
        Part(Look.Soot, Grown(-1.5f));
        var inside = Grown(-2.5f);
        Part(Steel, inside);
        Part(Steel.Darkened(0.25f), [.. inside.Select(corner => new Vector2(Math.Max(0, corner.X), corner.Y)).Distinct()]);
        // A cross of gold, and a boss in the middle.
        Part(Gold, new(-2, -13), new(2, -13), new(2, 14), new(0, 16), new(-2, 14));
        Part(Gold, new(-12, -4), new(12, -4), new(12, 0), new(-12, 0));
        canvas.DrawCircle(middle + new Vector2(0, -2) * scale, 6.5f * scale, Look.Soot, antialiased: true);
        canvas.DrawCircle(middle + new Vector2(0, -2) * scale, 5 * scale, hasBlocked ? Look.Paper : Gold, antialiased: true);

        Vector2[] Grown(float by) => [.. Geometry2D.OffsetPolygon(shape, by).First()];
        void Part(Color color, params Vector2[] corners) =>
            canvas.DrawColoredPolygon([.. corners.Select(corner => middle + corner * scale)], color);
    }

    /// <summary>The orb of Thunderfury glows, and lightning crackles along it: now and then at rest, and all the time in an attack.</summary>
    public void DrawSword(in BoxFighter fighter, FighterSprites sprites, int tick)
    {
        const int corners = 6;
        const int holdTicks = 3; // Each bolt keeps its shape for this long.
        if (!fighter.Active || fighter.Kind != FighterKind.Bert || sprites.LineOf(fighter, tick) is not { } line)
            return;

        var feet = BoxArena.ToUnits(fighter.Pos);
        var orb = feet + line.From;
        var way = line.To - line.From;
        var across = way.Orthogonal().Normalized();
        var pulse = 0.5f + 0.5f * Mathf.Sin(tick * 0.17f);
        DrawGlow(orb, Vector2.One * (15 + 4 * pulse), new Color(Lightning, 0.28f));
        DrawGlow(orb, Vector2.One * (8 + 2 * pulse), new Color(Colors.White, 0.4f));

        var step = tick / holdTicks;
        var isAttacking = fighter.AttackTicks > 0;
        for (var bolt = 0; bolt < 2; bolt++)
        {
            if (!isAttacking && (step * 7 + bolt * 5) % 12 > 3)
                continue;
            var shape = new Vector2[corners];
            for (var i = 0; i < corners; i++)
            {
                var jump = Mathf.Sin((i + 1) * 9.7f + step * 4.3f + bolt * 2.6f);
                var bulge = (bolt == 0 ? 1 : -1) * 4 * Mathf.Sin(Mathf.Pi * i / (corners - 1));
                shape[i] = camera.ToScreen(orb + way * (i * 1.05f / (corners - 1)) + across * (bulge + (i == 0 ? 0 : 4 * jump)));
            }

            canvas.DrawPolyline(shape, new Color(Lightning, 0.55f), 3 * camera.Zoom, true);
            canvas.DrawPolyline(shape, Colors.White, 1.1f * camera.Zoom, true);
        }
    }

    /// <summary>Where Heroic Leap lands, the ground cracks, a wave of dust runs to both sides and stones fly up.</summary>
    public void DrawLanding(in BoxFighter fighter)
    {
        if (!fighter.Active || !fighter.Grounded || fighter is not { Kind: FighterKind.Bert, Move: MoveId.UpSpecial })
            return;
        var move = Moves.Of(fighter);
        var age = fighter.AttackTicks - move.Slam!.Land + 1;
        var life = move.Ticks - move.Slam.Land;
        if (age <= 0 || age > life)
            return;

        var reach = move.Hits[0].Width;
        var part = age / (float)life;
        var faded = Math.Min(1, (1 - part) * 2);
        var far = reach * Math.Min(1, age / 4f);
        var feet = BoxArena.ToUnits(fighter.Pos);

        DrawGlow(feet + new Vector2(0, 3), new Vector2(2 * far, 16), new Color(Dust, 0.5f * faded));
        if (age <= 4)
            DrawGlow(feet + new Vector2(0, 4), new Vector2(1.5f * far, 24), new Color(Colors.White, 0.75f - 0.15f * age));

        // Jagged cracks that glow at first.
        float[] steps = [0, 0.22f, 0.4f, 0.63f, 0.8f, 1];
        foreach (var side in new[] { -1, 1 })
        {
            var crack = steps.Select((step, i) =>
                camera.ToScreen(feet + new Vector2(side * far * 0.92f * step, i % 2 == 0 ? -2 : -8 + 3 * step))).ToArray();
            canvas.DrawPolyline(crack, new Color(Look.Soot, faded), 5 * camera.Zoom, true);
            canvas.DrawPolyline(crack, new Color(Gold, faded * Math.Max(0, 1 - part * 1.6f)), 2 * camera.Zoom, true);

            // The wave: puffs that grow as they run out.
            for (var i = 0; i < 4; i++)
            {
                var at = feet + new Vector2(side * (far * (0.45f + 0.18f * i)), 5 + 3 * (i % 2) + 7 * part);
                var size = (11 + 3 * i) * (0.7f + 0.6f * part);
                DrawGlow(at, new Vector2(size + 3, size + 3), new Color(Look.Soot, 0.5f * faded));
                DrawGlow(at, new Vector2(size, size), new Color(Dust, faded));
            }

            for (var i = 0; i < 4; i++)
            {
                var height = (30 + 13 * (i * 3 % 4)) * 4 * part * (1 - part);
                var at = feet + new Vector2(side * reach * (0.18f + 0.2f * i) * (0.5f + 0.5f * part), 3 + height);
                var turn = side * (part * 7 + i);
                DrawStone(at, 6.5f, turn, new Color(Look.Soot, faded));
                DrawStone(at, 4.5f, turn, new Color(i % 2 == 0 ? Stone : Stone.Lightened(0.25f), faded));
            }
        }
    }

    /// <summary>Lightning that runs along the ground to both sides, with a shock wave under it.</summary>
    public void DrawThunder(in BoxFighter fighter)
    {
        const int fadeTicks = 9;
        const int corners = 7;
        if (!fighter.Active || fighter is not { Kind: FighterKind.Bert, Move: MoveId.DownSmash })
            return;
        var hit = Moves.Of(fighter).Hits[0];
        var age = fighter.AttackTicks - hit.From + 1;
        var left = hit.To + fadeTicks - fighter.AttackTicks;
        if (age <= 0 || left <= 0)
            return;

        var far = hit.Width * Math.Min(1, age / 3f);
        var faded = Math.Min(1, left / (float)fadeTicks);
        var feet = BoxArena.ToUnits(fighter.Pos);
        DrawGlow(feet + new Vector2(0, 3), new Vector2(2 * far, 13), new Color(Lightning, 0.35f * faded));
        DrawGlow(feet + new Vector2(0, 2), new Vector2(1.7f * far, 6), new Color(Colors.White, 0.5f * faded));
        foreach (var side in new[] { -1, 1 })
        {
            for (var bolt = 0; bolt < 2; bolt++)
            {
                // It jumps to another shape every other tick.
                var shape = new Vector2[corners];
                for (var i = 0; i < corners; i++)
                {
                    var jump = Mathf.Sin((i + 1) * 12.9f + bolt * 7.3f + side * 3.1f + age / 2 * 5.7f);
                    var height = 9 + bolt * 9 + jump * 8;
                    shape[i] = camera.ToScreen(feet + new Vector2(side * far * i / (corners - 1), i == corners - 1 ? 1 : height));
                }

                foreach (var (width, color) in new[] { (7f, Look.Soot), (4.5f, Lightning), (1.8f, Colors.White) })
                    canvas.DrawPolyline(shape, new Color(color, faded), width * camera.Zoom, true);
            }
        }
    }

    private void DrawGlow(Vector2 at, Vector2 size, Color color) => Fill(
        color, 24, i => at + Vector2.FromAngle(i * Mathf.Tau / 24) * size / 2);

    private void DrawStone(Vector2 at, float size, float turn, Color color) => Fill(
        color, 5, i => at + Vector2.FromAngle(turn + i * Mathf.Tau / 5) * size * (i % 2 == 0 ? 1 : 0.8f));

    private void Fill(Color color, int corners, Func<int, Vector2> corner) =>
        canvas.DrawColoredPolygon([.. Enumerable.Range(0, corners).Select(i => camera.ToScreen(corner(i)))], color);
}
