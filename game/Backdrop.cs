using Godot;

namespace Bts.Game;

/// <summary>The orange ground with dark corners behind the menu and the results.</summary>
internal static class Backdrop
{
    private static readonly Vector2 Screen = new(1280, 720);

    /// <summary>The orange gradient. Its stripes are tilted so that it runs towards the bottom right.</summary>
    public static void DrawGround(CanvasItem canvas)
    {
        const float tilt = -20;
        const float halfWidth = 800;
        var angle = Mathf.DegToRad(Mathf.Abs(tilt));
        var halfLength = (Screen.X * Mathf.Sin(angle) + Screen.Y * Mathf.Cos(angle)) / 2;
        (float Y, Color Color)[] stops =
        [
            (-halfLength, new Color("e58036")),
            (0.04f * halfLength, new Color("d96a28")),
            (halfLength, new Color("c0531b")),
        ];

        canvas.DrawSetTransform(Screen / 2, Mathf.DegToRad(tilt));
        for (var i = 1; i < stops.Length; i++)
        {
            var (top, topColor) = stops[i - 1];
            var (bottom, bottomColor) = stops[i];
            canvas.DrawPolygon(
                [new(-halfWidth, top), new(halfWidth, top), new(halfWidth, bottom), new(-halfWidth, bottom)],
                [topColor, topColor, bottomColor, bottomColor]);
        }

        canvas.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Fills a shape whose first two points are its sloping edge, which is smoothed.</summary>
    public static void DrawDarkCorner(CanvasItem canvas, Vector2[] points)
    {
        canvas.DrawColoredPolygon(points, Look.Soot);
        canvas.DrawLine(points[0], points[1], Look.Soot, width: 1, antialiased: true);
    }
}
