using Godot;

namespace Bts.Game;

/// <summary>Says that every token is down, and how to go on. Pressing it goes on too.</summary>
internal sealed partial class ReadyBanner : Control, IPointable
{
    private const float SlamSeconds = 0.18f;
    private const float SlamScale = 1.35f;
    private const float BlinkSeconds = 1.1f;

    private readonly Label _next = Look.Label("", Look.PlainBold, 19, Look.Cream);
    private double _time;

    /// <param name="middle">Where it is on the screen.</param>
    public ReadyBanner(Vector2 middle, float width)
    {
        Size = new Vector2(width, 104);
        Position = middle - Size / 2;
        PivotOffset = Size / 2;
        RotationDegrees = -2;
        Visible = false;

        var ink = new TextureRect
        {
            Texture = Look.Load<Texture2D>("ink-stroke.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(-width * 0.06f, -20),
            Size = new Vector2(width * 1.12f, 146),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(ink);
        var title = Look.Label("Ready to fight!", Look.Shout, 50, Colors.White);
        title.Size = new Vector2(width, 66);
        title.Position = new Vector2(0, 2);
        _next.Size = new Vector2(width, 26);
        _next.Position = new Vector2(0, 65);
        foreach (var label in new[] { title, _next })
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            AddChild(label);
        }
    }

    public bool IsPointed { get; set; }

    /// <param name="next">What has to happen now.</param>
    public void Show(bool isReady, string next)
    {
        _next.Text = next;
        if (isReady == Visible)
            return;

        Visible = isReady;
        if (!isReady)
            return;

        _time = 0;
        Sounds.Play("menu_choose", pitch: 1.3f);
        Scale = Vector2.One * SlamScale;
        CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out)
            .TweenProperty(this, "scale", Vector2.One, SlamSeconds);
    }

    /// <summary>How to say "press Start" for the device in use.</summary>
    public static string PressStart() => $"Press {(InputDevices.UsesPad ? InputDevices.Pad.Menu : "Enter")}";

    public override void _Process(double delta)
    {
        _time += delta;
        _next.Modulate = new Color(1, 1, 1, _time % BlinkSeconds < 0.75 * BlinkSeconds || IsPointed ? 1 : 0.25f);
    }
}
