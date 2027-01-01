using Godot;

namespace Bts.Game;

/// <summary>Sparks, rings and blasts. They are only for show and live on this PC alone. Lengths are in units.</summary>
internal sealed class ImpactEffects
{
    private const float SparkSlowdown = 0.88f;

    private readonly Random _random = new();
    private readonly List<Spark> _sparks = [];
    private readonly List<Ring> _rings = [];
    private readonly List<Cloud> _clouds = [];
    private readonly List<Wisp> _wisps = [];
    private readonly List<Blast> _blasts = [];

    /// <param name="strength">From 0 to 1.</param>
    public void AddHit(Vector2 at, Vector2 direction, float strength, Color color)
    {
        _rings.Add(new Ring(at, 45 + 75 * strength, Life: 9));
        var count = 9 + (int)(16 * strength);
        for (var i = 0; i < count; i++)
        {
            var angle = direction.Angle() + (_random.NextSingle() - 0.5f) * 2.2f;
            var speed = (6 + 14 * strength) * (0.4f + _random.NextSingle());
            _sparks.Add(new Spark(
                at, Vector2.FromAngle(angle) * speed, 5 + 6 * _random.NextSingle(), 12 + _random.Next(12),
                i % 3 == 0 ? color : i % 3 == 1 ? Colors.White : new Color("ffc24a")));
        }
    }

    public void AddDust(Vector2 at, Vector2 velocity, float size = 9) =>
        _sparks.Add(new Spark(at, velocity, size, 14, new Color("d2c9ad80")));

    /// <summary>Drops that fly up from where something spilled.</summary>
    public void AddSplash(Vector2 at, Color color)
    {
        for (var i = 0; i < 14; i++)
        {
            var angle = Mathf.Pi * (0.12f + 0.76f * _random.NextSingle());
            _sparks.Add(new Spark(
                at, Vector2.FromAngle(angle) * (3 + 6 * _random.NextSingle()), 5 + 4 * _random.NextSingle(),
                12 + _random.Next(8), color));
        }
    }

    /// <summary>A cloud that bursts out to both sides and hangs around for a moment.</summary>
    public void AddCloud(Vector2 at)
    {
        for (var i = 0; i < 22; i++)
        {
            var side = i % 2 == 0 ? 1 : -1;
            _clouds.Add(new Cloud(
                at + new Vector2(side * 8, _random.NextSingle() * 16 - 8),
                new Vector2(side * (1 + 6 * _random.NextSingle()), 2.4f * _random.NextSingle() - 0.6f),
                9 + 7 * _random.NextSingle(), 26 + _random.Next(22)));
        }
    }

    /// <summary>A wisp of smoke that curls upwards and thins out.</summary>
    public void AddSmoke(Vector2 at) => _wisps.Add(new Wisp(at, _random.NextSingle() * 0.5f));

    /// <summary>A small ring, for a jump or dodge in the air.</summary>
    public void AddPuff(Vector2 at) => _rings.Add(new Ring(at, 30, Life: 8));

    /// <summary>A column of light from where somebody left the arena.</summary>
    public void AddKnockout(Vector2 at, Vector2 inwards, Color color)
    {
        _blasts.Add(new Blast(at, inwards.Normalized(), color, Blast.FullLife));
        AddHit(at, inwards, 1, color);
        AddHit(at, inwards, 1, color);
    }

    /// <summary>Moves everything on by one tick.</summary>
    public void Advance()
    {
        Update(_clouds, c => c with { At = c.At + c.Velocity, Velocity = c.Velocity * 0.9f, Age = c.Age + 1 }, c => c.Age >= c.Life);
        Update(_sparks, s => s with { At = s.At + s.Velocity, Velocity = s.Velocity * SparkSlowdown, Age = s.Age + 1 },
            s => s.Age >= s.Life);
        Update(_wisps, w => w with { Age = w.Age + 1 }, w => w.Age >= Wisp.Life);
        Update(_rings, r => r with { Age = r.Age + 1 }, r => r.Age >= r.Life);
        Update(_blasts, b => b with { Left = b.Left - 1 }, b => b.Left <= 0);
    }

    public void Draw(CanvasItem canvas, ArenaCamera camera)
    {
        foreach (var cloud in _clouds)
        {
            var age = cloud.Age / (float)cloud.Life;
            canvas.DrawCircle(
                camera.ToScreen(cloud.At), cloud.Size * (0.7f + age) * camera.Zoom, new Color(new Color("dfe6d2"), 0.5f * (1 - age)),
                antialiased: true);
        }

        foreach (var blast in _blasts)
        {
            var left = blast.Left / (float)Blast.FullLife;
            var side = blast.Direction.Orthogonal() * 110 * left;
            var end = blast.At + blast.Direction * 900 * (1 - left * left * 0.5f);
            Vector2[] shape =
                [camera.ToScreen(blast.At - side), camera.ToScreen(blast.At + side), camera.ToScreen(end)];
            canvas.DrawColoredPolygon(shape, new Color(blast.Color, 0.75f * left));
            side *= 0.45f;
            shape = [camera.ToScreen(blast.At - side), camera.ToScreen(blast.At + side), camera.ToScreen(end)];
            canvas.DrawColoredPolygon(shape, new Color(Colors.White, 0.9f * left));
        }

        foreach (var wisp in _wisps)
        {
            var part = wisp.Age / (float)Wisp.Life;
            var sway = Mathf.Sin(wisp.Age * 0.13f + wisp.Turn) * 5 * part;
            canvas.DrawCircle(
                camera.ToScreen(wisp.At + new Vector2(sway, 2 + wisp.Age * 0.62f)), (1.3f + 3.2f * part) * camera.Zoom,
                new Color(0.86f, 0.86f, 0.84f, 0.42f * (1 - part)), antialiased: true);
        }

        foreach (var ring in _rings)
        {
            var part = ring.Age / (float)ring.Life;
            var radius = ring.Size * (1 - (1 - part) * (1 - part)) + 8;
            canvas.DrawArc(camera.ToScreen(ring.At), radius * camera.Zoom, 0, Mathf.Tau, 32,
                new Color(Colors.White, 1 - part), (1 - part) * 12 * camera.Zoom + 1, antialiased: true);
        }

        foreach (var spark in _sparks)
        {
            var left = 1 - spark.Age / (float)spark.Life;
            var at = camera.ToScreen(spark.At);
            var tail = camera.ToScreen(spark.At - spark.Velocity * 1.6f);
            var color = new Color(spark.Color, spark.Color.A * left);
            var width = spark.Size * left * camera.Zoom;
            if (at.DistanceSquaredTo(tail) > 4)
                canvas.DrawLine(at, tail, color, width);
            else
                canvas.DrawCircle(at, width / 2, color);
        }
    }

    private static void Update<T>(List<T> items, Func<T, T> advance, Predicate<T> isOver)
    {
        for (var i = 0; i < items.Count; i++)
            items[i] = advance(items[i]);
        items.RemoveAll(isOver);
    }

    private readonly record struct Spark(Vector2 At, Vector2 Velocity, float Size, int Life, Color Color, int Age = 0);

    private readonly record struct Cloud(Vector2 At, Vector2 Velocity, float Size, int Life, int Age = 0);

    private readonly record struct Wisp(Vector2 At, float Turn, int Age = 0)
    {
        public const int Life = 48;
    }

    private readonly record struct Ring(Vector2 At, float Size, int Life, int Age = 0);

    private readonly record struct Blast(Vector2 At, Vector2 Direction, Color Color, int Left)
    {
        public const int FullLife = 26;
    }
}
