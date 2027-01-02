using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>
/// What belongs to the Dank Gnome's old online game: numbers on whoever he hits, text over his head, and the things
/// around his moves. It is all worked out from the state of the match, so a rollback cannot show anything twice.
/// </summary>
internal sealed class GnomeEffects(CanvasItem canvas, ArenaCamera camera)
{
    private const int SplatTicks = 45;
    private const int TextTicks = 80;
    private const int TextSize = 20;

    private static readonly Color Yellow = new("ffff00");
    private static readonly Color Red = new("b80f0a");
    private static readonly Color Blue = new("2b5fc4");
    private static readonly Color Leather = new("b5713a");
    private static readonly Color Bone = new("e0696a");

    private readonly Texture2D _skull = GD.Load<Texture2D>("res://fighters/gnome/skull.png");
    private readonly Texture2D _openSkull = GD.Load<Texture2D>("res://fighters/gnome/skull-open.png");

    /// <param name="head">Where the name of the fighter starts on the screen.</param>
    public void DrawOver(MatchState state, in BoxFighter fighter, Vector2 head)
    {
        DrawSplat(state, fighter);
        if (fighter.Kind != FighterKind.Gnome)
            return;

        var above = head + new Vector2(0, -36);
        var spell = Moves.Get(MoveId.DownSpecial, FighterKind.Gnome).Counter!;
        var isPraying = fighter.Motion == Motion.Shield;
        var isCasting = IsCasting(fighter, spell);
        if (isPraying)
            DrawProtection(above + new Vector2(0, -12));
        if (isCasting)
            DrawCast(fighter, spell, head);
        else if (fighter.CounterTicks > 0)
            DrawWaiting(state.Tick, fighter.CounterTicks, above + new Vector2(isPraying ? 44 : 0, -12));
        else if (Since(state, fighter.AnswerTick) < TextTicks)
            Write("Taste vengeance!", above + new Vector2(0, isPraying ? -40 : 0), TextSize, Yellow);
        else if (fighter.RepackTicks > 0 && !isPraying)
            BoxArena.DrawRing(canvas, head + new Vector2(0, -37), 1 - fighter.RepackTicks / (float)spell.Cooldown, Bone);
    }

    /// <summary>Whether he casts Vengeance and it will work, or has just worked.</summary>
    private static bool IsCasting(in BoxFighter fighter, Counter spell) =>
        fighter.Move == MoveId.DownSpecial && (fighter.AttackTicks < spell.At
            ? fighter.RepackTicks <= spell.At - fighter.AttackTicks
            : fighter.CounterTicks > 0 && fighter.RepackTicks == spell.Cooldown - (fighter.AttackTicks - spell.At));

    /// <summary>A skull comes up above him, snaps its jaw and then sinks into his head.</summary>
    private void DrawCast(in BoxFighter fighter, Counter spell, Vector2 head)
    {
        const float height = 84; // Of the picture, in units.
        var ticks = fighter.AttackTicks;
        var sunk = Math.Clamp((ticks - spell.At) / 16f, 0, 1);
        var shown = Math.Min(1, ticks / 9f) * Math.Min(1, (1 - sunk) * 2);
        var size = height * camera.Zoom * (0.82f + 0.18f * Math.Min(1, ticks / 12f)) * (1 - 0.25f * sunk);
        var rise = 3 * Mathf.Sin(ticks * 0.25f) + Mathf.Lerp(24 + 34 * camera.Zoom, -30 * camera.Zoom, sunk * sunk);
        DrawSkull(head - new Vector2(0, rise), size, ticks is >= 7 and < 16, fighter.Facing, shown);
    }

    /// <summary>A small skull while the spell waits for a hit, so that everyone can see it. It blinks before it wears off.</summary>
    private void DrawWaiting(int tick, int left, Vector2 middle)
    {
        const int blinkTicks = 50;
        if (left < blinkTicks && left / 5 % 2 == 0)
            return;
        DrawSkull(middle + new Vector2(0, 2 * Mathf.Sin(tick * 0.1f)), 50, false, 1, 0.95f);
    }

    private void DrawSkull(Vector2 middle, float size, bool isOpen, int facing, float alpha)
    {
        canvas.DrawSetTransform(middle, 0, new Vector2(facing, 1));
        canvas.DrawTextureRect(
            isOpen ? _openSkull : _skull, new Rect2(-size / 2, -size / 2, size, size), false, new Color(Colors.White, alpha));
        canvas.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Ice that bursts out of the ground. It stays within the reach of the hit.</summary>
    public void DrawIce(in BoxFighter fighter)
    {
        const int meltTicks = 14;
        if (fighter is not { Kind: FighterKind.Gnome, Move: MoveId.DownSmash })
            return;
        var hit = Moves.Of(fighter).Hits[0];
        var age = fighter.AttackTicks - hit.From + 1;
        var left = hit.To + meltTicks - fighter.AttackTicks;
        if (age <= 0 || left <= 0)
            return;

        var grown = Math.Min(1, age / 3f) * Math.Min(1, left / 8f);
        var feet = BoxArena.ToUnits(fighter.Pos);
        (float X, float Height, float Width, float Lean)[] shards =
            [(18, 24, 13, 2), (52, 26, 14, 9), (34, 38, 17, 5), (26, 17, 11, -3), (44, 18, 12, 6)];
        foreach (var side in new[] { -1, 1 })
        {
            foreach (var (x, height, width, lean) in shards)
            {
                var root = feet + new Vector2(side * x, -1);
                var tip = root + new Vector2(side * lean, height * grown);
                var half = new Vector2(width / 2, 0);
                Fill(Look.Paper, root - half * 1.6f, tip + new Vector2(0, 5), root + half * 1.6f);
                Fill(Look.Soot, root - half * 1.3f, tip + new Vector2(0, 2.5f), root + half * 1.3f);
                Fill(new Color("8fd4f2"), root - half, tip, root + half);
                Fill(new Color("e4f8ff"), root - half, tip, root - half * 0.1f);
            }
        }
    }

    /// <summary>A ball of leather with a stripe in the colour of whoever threw it.</summary>
    public void DrawBall(Vector2 at, float size, float turn, Color color)
    {
        Round(size + 8, Look.Paper);
        Round(size + 4, Look.Soot);
        Round(size, Leather);
        Vector2 On(float x, float y) => at + (new Vector2(x, y) * size / 2).Rotated(turn);
        Fill(Leather.Lightened(0.25f), On(-0.9f, 0.3f), On(-0.35f, 0.9f), On(0.35f, 0.9f), On(0.9f, 0.3f));
        Fill(color, On(-0.96f, -0.2f), On(-0.92f, 0.3f), On(0.92f, 0.3f), On(0.96f, -0.2f));
        Line(On(0, 0.95f), On(0, -0.95f), 1.6f, Look.Soot);

        void Round(float width, Color part) => Fill(
            part, [.. Enumerable.Range(0, 9).Select(i => at + Vector2.FromAngle(turn + i * Mathf.Tau / 9) * width / 2)]);
    }

    /// <summary>Red with the damage for a hit, and a blue 0 for a shield.</summary>
    private void DrawSplat(MatchState state, in BoxFighter fighter)
    {
        var sinceHit = ByGnome(state, fighter.HitBy) ? Since(state, fighter.HitTick) : int.MaxValue;
        var sinceBlock = ByGnome(state, fighter.BlockBy) ? Since(state, fighter.BlockTick) : int.MaxValue;
        var since = Math.Min(sinceHit, sinceBlock);
        if (since >= SplatTicks)
            return;

        var isHit = sinceHit <= sinceBlock;
        var middle = camera.ToScreen(BoxArena.ToUnits(fighter.Pos) + new Vector2(0, Bodies.Get(fighter.Kind).Height * 0.55f));
        var size = since < 3 ? 1.35f : 1;
        foreach (var (grow, color) in new[] { (3f, Look.Soot), (0f, isHit ? Red : Blue) })
        {
            var shape = new Vector2[18];
            for (var i = 0; i < shape.Length; i++)
            {
                var far = (i % 2 == 0 ? 20 : 14.5f) + (i % 4 == 0 ? 3 : 0) + grow;
                shape[i] = middle + Vector2.FromAngle(i * Mathf.Tau / shape.Length) * new Vector2(far, far * 0.82f) * size;
            }

            canvas.DrawColoredPolygon(shape, color);
        }

        Write(isHit ? $"{fighter.HitDamage}" : "0", middle + new Vector2(0, 6), 18, Colors.White);
    }

    /// <summary>A sword in a purple outline. It protects from no more than any other shield, but everyone knows what it means.</summary>
    private void DrawProtection(Vector2 middle)
    {
        const float scale = 1.4f;
        // Along the sword from its tip, and across it.
        Vector2[] blade = [new(-17, 0), new(-14.5f, -3), new(3, -3), new(3, 3), new(-14.5f, 3)];
        Vector2[] guard = [new(3, -6.5f), new(6, -6.5f), new(6, 6.5f), new(3, 6.5f)];
        Vector2[] grip = [new(6, -2), new(15, -2), new(15, 2), new(6, 2)];
        foreach (var (grow, color) in new[] { (4.2f, Colors.Black), (3.1f, new Color("a300f0")), (1.4f, Colors.Black) })
        {
            foreach (var part in new[] { blade, guard, grip })
                Part(color, [.. Geometry2D.OffsetPolygon(part, grow).First()]);
        }

        Part(new Color("7c7c7c"), blade);
        Part(new Color("4a4a4a"), new(-3, -3), new(3, -3), new(3, 3), new(-8, 3));
        Part(new Color("cacaca"), new(-17, 0), new(-14.5f, -3), new(-10, -3), new(-13, 3), new(-14.5f, 3));
        Part(Yellow, guard);
        Part(new Color("4b3010"), grip);
        Part(new Color("8a8a8a"), new(13, -2), new(15, -2), new(15, 2), new(13, 2));

        void Part(Color color, params Vector2[] corners) => canvas.DrawColoredPolygon(
            [.. corners.Select(corner => middle + (corner * scale).Rotated(-Mathf.Pi / 4))], color);
    }

    private static bool ByGnome(MatchState state, int by) => by >= 0 && state.Fighters[by].Kind == FighterKind.Gnome;

    private static int Since(MatchState state, int tick) => tick == BoxRules.Never ? int.MaxValue : state.Tick - tick;

    private void Write(string text, Vector2 baselineCentre, int size, Color color)
    {
        var start = baselineCentre - new Vector2(Look.PlainBold.GetStringSize(text, fontSize: size).X / 2, 0);
        canvas.DrawStringOutline(Look.PlainBold, start, text, fontSize: size, size: 5, modulate: Colors.Black);
        canvas.DrawString(Look.PlainBold, start, text, fontSize: size, modulate: color);
    }

    /// <summary>Fills a shape whose corners are in units.</summary>
    private void Fill(Color color, params Vector2[] corners) =>
        canvas.DrawColoredPolygon([.. corners.Select(camera.ToScreen)], color);

    private void Line(Vector2 from, Vector2 to, float width, Color color) =>
        canvas.DrawLine(camera.ToScreen(from), camera.ToScreen(to), color, width * camera.Zoom, true);
}
