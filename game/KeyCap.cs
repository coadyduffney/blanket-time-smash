using Godot;

namespace Bts.Game;

/// <summary>The name of a key or a controller button, drawn to look like one.</summary>
internal static class KeyCap
{
    /// <param name="isPad">Controller buttons are dark, and keys are light.</param>
    public static Label Create(string text, bool isPad, int fontSize)
    {
        var cap = new StyleBoxFlat
        {
            BgColor = isPad ? new Color("263038") : Look.Cream,
            BorderColor = isPad ? new Color("465460") : new Color("8d8467"),
            BorderWidthLeft = isPad ? 1 : 0,
            BorderWidthTop = isPad ? 1 : 0,
            BorderWidthRight = isPad ? 1 : 0,
            BorderWidthBottom = isPad ? 2 : 3,
            ContentMarginLeft = 8,
            ContentMarginTop = 3,
            ContentMarginRight = 8,
            ContentMarginBottom = isPad ? 4 : 5,
        };
        cap.SetCornerRadiusAll(4);
        var label = Look.Label(text, Look.PlainBold, fontSize, isPad ? Look.Paper : Look.Soot);
        label.AddThemeStyleboxOverride("normal", cap);
        return label;
    }
}
