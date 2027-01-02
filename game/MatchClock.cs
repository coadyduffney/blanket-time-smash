using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>The time that is left in a match, large at the top. It stays hidden if there is no limit.</summary>
internal sealed partial class MatchClock : Label
{
    private const int TicksPerSecond = 60;
    private const int HurrySeconds = 10;

    public MatchClock()
    {
        Position = new Vector2(0, 48);
        Size = new Vector2(1280, 60);
        HorizontalAlignment = HorizontalAlignment.Center;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeFontOverride("font", Look.Shout);
        AddThemeFontSizeOverride("font_size", 44);
        AddThemeConstantOverride("outline_size", 9);
        AddThemeColorOverride("font_outline_color", new Color("080a0b"));
    }

    public void Show(MatchState state)
    {
        Visible = state.Rules.Ticks > 0;
        var now = Math.Max(0, (state.HasEnded ? state.EndTick + 1 : state.Tick) - state.Rules.Countdown);
        var seconds = (Math.Max(0, state.Rules.Ticks - now) + TicksPerSecond - 1) / TicksPerSecond;
        Text = Format(seconds);
        AddThemeColorOverride("font_color", seconds <= HurrySeconds ? new Color("ff4a3a") : Colors.White);
    }

    /// <summary>How far into the match a tick is.</summary>
    public static string TimeOf(int tick) => Format(tick / TicksPerSecond);

    private static string Format(int seconds) => $"{seconds / 60}:{seconds % 60:00}";
}
