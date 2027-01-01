using Godot;

namespace Bts.Game;

/// <summary>Dims the match and says who it is waiting for.</summary>
public sealed partial class WaitingNotice : Control
{
    private const float SlamSeconds = 0.22f;
    private const float SlamScale = 1.5f;

    private readonly Control _banner = new()
    {
        Position = new Vector2(240, 210),
        Size = new Vector2(800, 240),
        PivotOffset = new Vector2(400, 120),
        RotationDegrees = -3,
    };
    private readonly Label _message = Look.Label("", Look.Shout, 46, Colors.White);

    public WaitingNotice()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;

        var shade = new ColorRect { Color = new Color("080a0b80") };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);

        _banner.AddChild(new TextureRect
        {
            Texture = Look.Load<Texture2D>("ink-stroke.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(-40, -10),
            Size = new Vector2(880, 260),
        });
        _message.SetAnchorsPreset(LayoutPreset.FullRect);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.VerticalAlignment = VerticalAlignment.Center;
        _banner.AddChild(_message);
        AddChild(_banner);
    }

    /// <summary>Shows the notice, or hides it if there is no name.</summary>
    public void Show(string? name)
    {
        if (name is not null)
        {
            _message.Text = $"Waiting for {name}...";
            if (!Visible)
                Slam();
        }

        Visible = name is not null;
    }

    private void Slam()
    {
        _banner.Scale = SlamScale * Vector2.One;
        CreateTween().TweenProperty(_banner, "scale", Vector2.One, SlamSeconds)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
}
