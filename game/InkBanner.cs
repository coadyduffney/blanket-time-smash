using Godot;

namespace Bts.Game;

/// <summary>Large words on a stroke of ink, which slam onto the screen.</summary>
internal sealed partial class InkBanner : Control
{
    private const float SlamSeconds = 0.22f;
    private const float SlamScale = 1.6f;
    private const float GoSeconds = 0.2f;

    private readonly float _lifetimeSeconds;

    /// <param name="lifetimeSeconds">How long it stays before it goes. Zero keeps it until something removes it.</param>
    public InkBanner(string text, float lifetimeSeconds = 0)
    {
        _lifetimeSeconds = lifetimeSeconds;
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
        if (_lifetimeSeconds <= 0)
            return;

        var leave = CreateTween();
        leave.TweenInterval(_lifetimeSeconds);
        leave.TweenProperty(this, "modulate:a", 0f, GoSeconds);
        leave.TweenCallback(Callable.From(QueueFree));
    }
}
