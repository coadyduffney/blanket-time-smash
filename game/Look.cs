using Godot;

namespace Bts.Game;

/// <summary>The colours and fonts that the screens share.</summary>
internal static class Look
{
    public static readonly Color Soot = new("101416");
    public static readonly Color Cream = new("d2c9ad");
    public static readonly Color Paper = new("f3ecd8");

    private static readonly Color[] PlayerColors =
    [
        new("e8352e"), new("2f7de1"), new("f2c230"), new("3daa5c"),
        new("9b5de0"), new("f08bc0"), new("27b7b7"), new("e9e4d4"),
        new("f58a1f"), new("b6e03a"), new("7fd0f5"), new("8b8f98"),
    ];

    /// <summary>What a player wears who chose this colour.</summary>
    public static Color ColorOf(int color) => PlayerColors[color];

    /// <summary>The display font, for anything that should shout.</summary>
    public static Font Shout { get; } = Load<Font>("Bevan-Regular.ttf");

    public static Font Plain { get; } = PlainFont(400);
    public static Font PlainBold { get; } = PlainFont(700);

    /// <summary>Loads a file from the branding folder.</summary>
    public static T Load<T>(string file) where T : Resource => GD.Load<T>($"res://branding/{file}");

    /// <summary>A line of text that takes its size and colour from here instead of a theme.</summary>
    public static Label Label(string text, Font font, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    /// <summary>Makes a text readable on light stages too.</summary>
    public static void Outline(Label label)
    {
        label.AddThemeConstantOverride("outline_size", 6);
        label.AddThemeColorOverride("font_outline_color", Soot);
    }

    private static SystemFont PlainFont(int weight) => new()
    {
        FontNames = ["Verdana", "DejaVu Sans", "Tahoma", "sans-serif"],
        FontWeight = weight,
    };
}
