using Godot;

namespace Bts.Game;

/// <summary>Large words on a stroke of ink, which slam onto the screen.</summary>
internal sealed partial class InkBanner : Control
{
    private const float SlamSeconds = 0.22f;
    private const float SlamScale = 1.6f;

    public InkBanner(string text)
    {
        Position = new Vector2(190, 200);
        Size = new Vector2(900, 240);
        PivotOffset = Size / 2;
        RotationDegrees = -3;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(new TextureRect
        {
            Texture = Look.Load<Texture2D>("ink-stroke.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(-40, -10),
            Size = new Vector2(980, 260),
        });
        var label = Look.Label(text, Look.Shout, 96, Colors.White);
        label.SetAnchorsPreset(LayoutPreset.FullRect);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        AddChild(label);
    }

    public override void _Ready()
    {
        Scale = Vector2.One * SlamScale;
        CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out)
            .TweenProperty(this, "scale", Vector2.One, SlamSeconds);
    }
}
