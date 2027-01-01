using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>The rendered pictures of a fighter. tools/render_sprites.py makes them.</summary>
internal sealed class FighterSprites
{
    private const string Folder = "res://fighters/base/";

    /// <summary>Puts the player's colour where the picture is green. Alpha says how much white to leave out.</summary>
    private const string TintShader = """
        shader_type canvas_item;
        varying vec4 tint;
        void vertex() {
            tint = COLOR;
        }
        void fragment() {
            vec4 pixel = texture(TEXTURE, UV);
            float green = max(0.0, pixel.g - max(pixel.r, pixel.b));
            vec3 tinted = vec3(pixel.r, pixel.g - green, pixel.b) + green * tint.rgb;
            COLOR = vec4(mix(vec3(1.0), tinted, tint.a), pixel.a);
        }
        """;

    private readonly Texture2D _sheet = GD.Load<Texture2D>(Folder + "sheet.png");
    private readonly Dictionary<string, SpriteAnimation> _animations;
    private readonly float _pixelsPerUnit;

    public FighterSprites()
    {
        _animations = FighterAnimation.Parse(
            Godot.FileAccess.GetFileAsString(Folder + "frames.json"), out _pixelsPerUnit);
        Material = new ShaderMaterial { Shader = new Shader { Code = TintShader } };
    }

    /// <summary>A square picture of the head, for the panels. It needs the same material.</summary>
    public Texture2D Portrait { get; } = GD.Load<Texture2D>(Folder + "portrait.png");

    /// <summary>The whole fighter, large and cheering, for the results. It needs the same material.</summary>
    public Texture2D Winner { get; } = GD.Load<Texture2D>(Folder + "winner.png");

    /// <summary>Whatever the fighters are drawn on has to use this.</summary>
    public ShaderMaterial Material { get; }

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
