using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>The rendered pictures of a fighter. tools/render_sprites.py makes them.</summary>
internal sealed class FighterSprites
{
    /// <summary>
    /// Puts the player's colour where the picture is pure green, and leaves dull greens as they are. Alpha says how
    /// much white to leave out.
    /// </summary>
    private const string TintShader = """
        shader_type canvas_item;
        varying vec4 tint;
        void vertex() {
            tint = COLOR;
        }
        void fragment() {
            vec4 pixel = texture(TEXTURE, UV);
            float green = max(0.0, pixel.g - max(pixel.r, pixel.b));
            green *= smoothstep(0.29, 0.42, green / max(pixel.g, 0.0001));
            vec3 tinted = vec3(pixel.r, pixel.g - green, pixel.b) + green * tint.rgb;
            COLOR = vec4(mix(vec3(1.0), tinted, tint.a), pixel.a);
        }
        """;

    private static readonly Dictionary<string, FighterSprites> Loaded = [];

    private readonly Texture2D _sheet;
    private readonly Dictionary<string, SpriteAnimation> _animations;
    private readonly float _pixelsPerUnit;

    private FighterSprites(Character character)
    {
        var folder = $"res://fighters/{character.Id}/";
        _sheet = GD.Load<Texture2D>(folder + "sheet.png");
        Portrait = GD.Load<Texture2D>(folder + "portrait.png");
        Winner = GD.Load<Texture2D>(folder + "winner.png");
        _animations = FighterAnimation.Parse(
            Godot.FileAccess.GetFileAsString(folder + "frames.json"), out _pixelsPerUnit);
    }

    /// <summary>Whatever any fighter is drawn on has to use this.</summary>
    public static ShaderMaterial Material { get; } = new() { Shader = new Shader { Code = TintShader } };

    /// <summary>A square picture of the head, for the panels. It needs the same material.</summary>
    public Texture2D Portrait { get; }

    /// <summary>The whole fighter, large and cheering. It needs the same material.</summary>
    public Texture2D Winner { get; }

    /// <summary>The pictures of a character, which are loaded only once.</summary>
    public static FighterSprites For(Character character)
    {
        if (!Loaded.TryGetValue(character.Id, out var sprites))
            Loaded[character.Id] = sprites = new FighterSprites(character);
        return sprites;
    }

    /// <summary>Where smoke rises from, or a pencil or shield glows, in units from the feet with Y up. Null if there is no such spot.</summary>
    public Vector2? SpotOf(in BoxFighter fighter, int tick)
    {
        var (name, time) = FighterAnimation.Choose(fighter, tick);
        return _animations[name].At(time).Spot is { } spot
            ? new Vector2(spot.X * fighter.Facing, -spot.Y) / _pixelsPerUnit
            : null;
    }

    /// <summary>From where to where lightning runs along a blade, in units from the feet with Y up. Null without a blade.</summary>
    public (Vector2 From, Vector2 To)? LineOf(in BoxFighter fighter, int tick)
    {
        var (name, time) = FighterAnimation.Choose(fighter, tick);
        return _animations[name].At(time).Line is { } line
            ? (new Vector2(line.X * fighter.Facing, -line.Y) / _pixelsPerUnit,
                new Vector2(line.TipX * fighter.Facing, -line.TipY) / _pixelsPerUnit)
            : null;
    }

    /// <param name="feet">In pixels on the screen.</param>
    /// <param name="scale">Screen pixels per unit. A negative X turns the fighter to the left.</param>
    /// <param name="flash">How white to draw the fighter, from 0 to 1.</param>
    public void Draw(
        CanvasItem canvas, in BoxFighter fighter, int tick, Vector2 feet, Vector2 scale, Color color, float flash)
    {
        var (name, time) = FighterAnimation.Choose(fighter, tick);
        var frame = _animations[name].At(time);
        var size = new Vector2(frame.Width, frame.Height);
        canvas.DrawSetTransform(feet, 0, scale / _pixelsPerUnit);
        canvas.DrawTextureRectRegion(
            _sheet, new Rect2(new Vector2(frame.OffsetX, frame.OffsetY), size),
            new Rect2(new Vector2(frame.X, frame.Y), size), new Color(color, 1 - flash));
    }
}
