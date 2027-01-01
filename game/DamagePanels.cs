using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>A panel for each player along the bottom of the screen: portrait, damage and name.</summary>
internal sealed partial class DamagePanels : Control
{
    private const float ScreenWidth = 1280;
    private const float ScreenHeight = 720;
    private const int PopTicks = 14;

    /// <summary>More players than this get small panels.</summary>
    private const int MostLarge = 4;

    private static readonly Color Ink = new("080a0b");
    private static readonly Color Faded = new("a8a08a");

    private static readonly Layout Large = new(
        PanelSize: new(270, 128), Face: new(18, 18, 84, 84), Number: new(104, 78), NumberSize: 58, Outline: 9,
        Name: new(108, 101), NameSize: 14, Lives: new(108, 2), LifeSize: 21);

    private static readonly Layout Small = new(
        PanelSize: new(156, 122), Face: new(8, 40, 54, 54), Number: new(60, 69), NumberSize: 36, Outline: 7,
        Name: new(12, 109), NameSize: 13, Lives: new(64, 16), LifeSize: 18);

    private readonly Texture2D _ink = Look.Load<Texture2D>("ink-stroke.png");
    private readonly FighterSprites _sprites;

    /// <summary>Portraits need their own layer, because only they have the shader that colours them.</summary>
    private readonly Node2D _portraits = new();
    private readonly Node2D _texts = new();

    private MatchState? _state;
    private IReadOnlyList<string> _names = [];

    public DamagePanels(FighterSprites sprites)
    {
        _sprites = sprites;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        _portraits.Material = sprites.Material;
        _portraits.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _portraits.Draw += () => ForEachPanel(DrawPortrait);
        _texts.Draw += () => ForEachPanel(DrawTexts);
        AddChild(_portraits);
        AddChild(_texts);
    }

    /// <summary>Draws the state from now on. It is only read.</summary>
    public void Show(MatchState state, IReadOnlyList<string> names)
    {
        _state = state;
        _names = names;
        QueueRedraw();
        _portraits.QueueRedraw();
        _texts.QueueRedraw();
    }

    public override void _Draw() => ForEachPanel(DrawBack);

    private delegate void DrawPart(int player, Layout layout, Vector2 corner);

    private void ForEachPanel(DrawPart draw)
    {
        if (_state is null)
            return;

        var count = _state.PlayerCount;
        var layout = count > MostLarge ? Small : Large;
        var left = (ScreenWidth - count * layout.PanelSize.X) / 2;
        for (var player = 0; player < count; player++)
            draw(player, layout, new Vector2(left + player * layout.PanelSize.X, ScreenHeight - 8 - layout.PanelSize.Y));
    }

    private void DrawBack(int player, Layout layout, Vector2 corner)
    {
        var size = layout.PanelSize + new Vector2(30, -14);
        DrawTextureRect(_ink, new Rect2(corner + new Vector2(-14, 18), size), tile: false);
        var color = _state!.Fighters[player].Active ? Look.PlayerColors[player].Darkened(0.35f) : new Color("3a3a38");
        DrawColoredPolygon(Slanted(layout, corner), color);
    }

    private void DrawPortrait(int player, Layout layout, Vector2 corner)
    {
        var color = _state!.Fighters[player].Active ? Look.PlayerColors[player] : new Color("6a6a66");
        var shape = Slanted(layout, corner);
        var face = new Rect2(corner + layout.Face.Position, layout.Face.Size);
        var places = Array.ConvertAll(shape, point => (point - face.Position) / face.Size);
        Color[] colors = [color, color, color, color];
        _portraits.DrawPolygon(shape, colors, places, _sprites.Portrait);
    }

    private void DrawTexts(int player, Layout layout, Vector2 corner)
    {
        ref readonly var fighter = ref _state!.Fighters[player];
        var at = corner + layout.Number;
        if (fighter.Active)
        {
            // The number jumps up in size when it changes.
            var since = fighter.HitTick == BoxRules.Never ? PopTicks : _state.Tick - fighter.HitTick;
            var pop = Math.Max(0, 1 - since / (float)PopTicks);
            var shake = pop > 0 ? new Vector2(_state.Tick % 2 * 4 - 2, 0) * pop : Vector2.Zero;
            var color = Heat(fighter.Damage);
            _texts.DrawSetTransform(at + shake, 0, Vector2.One * (1 + 0.3f * pop));
            var number = fighter.Damage.ToString();
            var width = Look.Shout.GetStringSize(number, fontSize: layout.NumberSize).X;
            DrawOutlined(Look.Shout, number, Vector2.Zero, layout.NumberSize, layout.Outline, color);
            DrawOutlined(Look.Shout, "%", new Vector2(width + 1, 0), layout.NumberSize / 2, layout.Outline, color);
            _texts.DrawSetTransform(Vector2.Zero);
        }
        else
        {
            DrawOutlined(Look.Shout, fighter.Falls < _state.Rules.Lives ? "Left" : "Out", at, layout.NumberSize * 2 / 3, layout.Outline, Faded);
        }

        if (fighter.Active)
        {
            for (var life = fighter.Falls; life < _state.Rules.Lives; life++)
                DrawLife(corner + layout.Lives + new Vector2((life - fighter.Falls) * (layout.LifeSize + 3), 0), layout.LifeSize);
        }

        DrawOutlined(
            Look.PlainBold, Shorten(_names[player], layout), corner + layout.Name, layout.NameSize, 4,
            fighter.Active ? Colors.White : Faded);
    }

    /// <summary>A small clock for a life.</summary>
    private void DrawLife(Vector2 corner, float size)
    {
        var middle = corner + Vector2.One * size / 2;
        _texts.DrawCircle(middle, size / 2, Ink, antialiased: true);
        _texts.DrawCircle(middle, size * 0.36f, new Color("ffa84d"), antialiased: true);
        _texts.DrawLine(middle, middle + new Vector2(0, -size * 0.27f), Ink, 2);
        _texts.DrawLine(middle, middle + new Vector2(size * 0.18f, 0), Ink, 2);
    }

    private void DrawOutlined(Font font, string text, Vector2 at, int size, int outline, Color color)
    {
        _texts.DrawStringOutline(font, at, text, fontSize: size, size: outline, modulate: Ink);
        _texts.DrawString(font, at, text, fontSize: size, modulate: color);
    }

    /// <summary>Cuts off what would run into the next panel.</summary>
    private static string Shorten(string name, Layout layout)
    {
        var room = layout.PanelSize.X - layout.Name.X - 6;
        bool Fits(string text) => Look.PlainBold.GetStringSize(text, fontSize: layout.NameSize).X <= room;
        if (Fits(name))
            return name;

        var length = name.Length - 1;
        while (length > 1 && !Fits(name[..length] + "…"))
            length--;
        return name[..length] + "…";
    }

    private static Color Heat(int damage) => damage switch
    {
        < 40 => Colors.White,
        < 80 => new Color("ffd76a"),
        < 120 => new Color("ff9a3d"),
        _ => new Color("ff4a3a"),
    };

    private static Vector2[] Slanted(Layout layout, Vector2 corner)
    {
        Vector2 At(float x, float y) => corner + layout.Face.Position + layout.Face.Size * new Vector2(x, y);
        return [At(0.05f, 0.04f), At(1, 0), At(0.95f, 0.96f), At(0, 1)];
    }

    /// <summary>Places are from the panel's top left corner. Those of texts are where their baselines start.</summary>
    private sealed record Layout(
        Vector2 PanelSize, Rect2 Face, Vector2 Number, int NumberSize, int Outline, Vector2 Name, int NameSize,
        Vector2 Lives, float LifeSize);
}
