using Godot;

namespace Bts.Game;

/// <summary>
/// The hand that points at things on the select screens. A stick moves it freely, and so do the keys and the mouse, so
/// everything on those screens works the same for every device. It can carry a token, which chooses a fighter.
/// Add it to a screen last: it lies over everything else and takes all the input.
/// </summary>
internal sealed partial class Hand : Control
{
    public const float TokenRadius = 23;

    /// <summary>How long to hold the back button to leave. A tap only calls the token back.</summary>
    private const double LeaveSeconds = 0.7;

    /// <summary>The ring that shows this only appears after a moment, so that a tap does not flash it.</summary>
    private const float RingFrom = 0.25f;

    private const float StickDeadZone = 0.2f;

    /// <summary>
    /// How far the mouse has to travel to take the hand over from a stick. A knock on the desk must not do that, nor a
    /// window that opens under a mouse that lies still.
    /// </summary>
    private const float MouseUsedPixels = 12;

    /// <summary>A longer frame than this does not move the hand further, or a hitch would fling it away.</summary>
    private const double LongestFrame = 0.05;

    private static readonly Vector2 Screen = new(1280, 720);

    /// <summary>Where the middle of a carried token is, from the tip of the finger.</summary>
    private static readonly Vector2 TokenOffset = new(-5, -7);

    /// <summary>The parts of the hand as thick lines, pointing up from the tip of the finger.</summary>
    private static readonly (Vector2 From, Vector2 To, float Radius)[] Fingers =
    [
        (new(0, 9), new(0, 40), 8.5f),
        (new(-13, 41), new(1, 56), 8),
        (new(9, 50), new(29, 51), 17),
        (new(15, 33), new(15, 44), 8),
        (new(28, 35), new(28, 45), 7.5f),
        (new(39, 39), new(39, 48), 6.5f),
    ];

    private readonly HandToken? _token;
    private readonly List<(Control Control, Action Press)> _targets = [];
    private readonly HoldTimer _leave = new(LeaveSeconds);
    private IReadOnlyList<FighterTile> _tiles = [];
    private Control? _pointed;

    /// <summary>Where the mouse was first seen since a stick or a key moved the hand.</summary>
    private Vector2? _mouseFrom;
    private int? _shownTile;
    private Vector2 _tip;
    private Vector2 _tokenPlace;
    private Color _color = Look.Paper;
    private string _label = "";

    /// <param name="tip">Where it points at first.</param>
    /// <param name="token">What it chooses a fighter with, if it does.</param>
    public Hand(Vector2 tip, HandToken? token = null)
    {
        _tip = tip;
        _token = token;
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>The token has come over this fighter, or has left all of them (null).</summary>
    public event Action<int?>? TokenMoved;

    /// <summary>The token now lies on this fighter.</summary>
    public event Action<int>? TokenPlaced;

    /// <summary>The token is in the hand again.</summary>
    public event Action? TokenTaken;

    /// <summary>The player wants the next colour (1) or the one before (-1).</summary>
    public event Action<int>? ColorChanged;

    public event Action? StartPressed;

    /// <summary>The player wants to go back. With a token they have to hold the button for it.</summary>
    public event Action? Left;

    /// <summary>Whether Start does something now. Otherwise Enter presses what is under the hand.</summary>
    public bool CanStart { get; set; }

    /// <summary>Where the mouse is, if that moved the hand last.</summary>
    public Vector2? MousePlace { get; private set; }

    /// <summary>The fighter that the token is on or over.</summary>
    public int? ShownTile => _token?.Tile ?? _shownTile;

    public bool IsHoldingToken => _token is { IsHeld: true };

    /// <summary>Gives the token the looks of its player.</summary>
    public void Dress(Color color, string label)
    {
        if (color == _color && label == _label)
            return;

        (_color, _label) = (color, label);
        QueueRedraw();
    }

    /// <summary>The fighters that the token can choose from, in order.</summary>
    public void UseTiles(IReadOnlyList<FighterTile> tiles)
    {
        _tiles = tiles;
        foreach (var tile in tiles)
            Claim(tile);
        if (_token?.Tile is { } chosen)
            _tokenPlace = tiles[chosen].Position + tiles[chosen].Size * new Vector2(0.72f, 0.34f);
    }

    public void AddTarget(InkButton button) =>
        AddTarget(button, () => button.EmitSignal(BaseButton.SignalName.Pressed));

    public void AddTarget(Control control, Action press)
    {
        Claim(control);
        _targets.Add((control, press));
    }

    public override void _ExitTree() => Input.MouseMode = Input.MouseModeEnum.Visible;

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _mouseFrom ??= motion.Position;
                if (MousePlace is null && motion.Position.DistanceTo(_mouseFrom.Value) < MouseUsedPixels)
                    break;
                MousePlace = motion.Position;
                MoveTo(motion.Position);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                MousePlace = click.Position;
                MoveTo(click.Position);
                Press();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                AcceptEvent();
                GoBack();
                break;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || ActionOf(@event) is not { } action)
            return;

        GetViewport().SetInputAsHandled(); // First, because the action may open another screen.
        if (!InputDevices.IsCopy)
            action();
    }

    private Action? ActionOf(InputEvent input) => input switch
    {
        InputEventJoypadButton { Pressed: true } button => button.ButtonIndex switch
        {
            JoyButton.A => Press,
            JoyButton.B => GoBack,
            JoyButton.X => () => ColorChanged?.Invoke(1),
            JoyButton.Y => () => ColorChanged?.Invoke(-1),
            JoyButton.Start => Start,
            _ => null,
        },
        InputEventKey { Pressed: true, Echo: false } key => key.PhysicalKeycode switch
        {
            Key.Space or Key.J => Press,
            Key.Enter or Key.KpEnter => CanStart ? Start : Press,
            Key.Escape or Key.Backspace => GoBack,
            Key.E => () => ColorChanged?.Invoke(1),
            Key.Q => () => ColorChanged?.Invoke(-1),
            _ => null,
        },
        _ => null,
    };

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
            return;

        if (Input.MouseMode != Input.MouseModeEnum.Hidden)
            Input.MouseMode = Input.MouseModeEnum.Hidden; // The hand is the pointer here.

        var stick = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down", StickDeadZone);
        stick.X += KeyAxis(Key.A, Key.D);
        stick.Y += KeyAxis(Key.W, Key.S);
        if (!stick.IsZeroApprox())
        {
            var (x, y) = HandMotion.Speed(stick.X, stick.Y);
            MousePlace = _mouseFrom = null;
            MoveTo(_tip + new Vector2(x, y) * (float)Math.Min(delta, LongestFrame));
        }

        Point(); // Also when it is still, because what is under it can come and go.

        var ring = _leave.Part;
        var isBackDown = Input.IsActionPressed("ui_cancel") || Input.IsPhysicalKeyPressed(Key.Backspace)
            || Input.IsMouseButtonPressed(MouseButton.Right);
        if (_leave.Advance(isBackDown, delta))
            Leave();
        if (ring != _leave.Part)
            QueueRedraw();
    }

    private static float KeyAxis(Key less, Key more) =>
        (Input.IsPhysicalKeyPressed(more) ? 1 : 0) - (Input.IsPhysicalKeyPressed(less) ? 1 : 0);

    /// <summary>Only the hand presses this from now on, and neither the mouse nor the focus by itself.</summary>
    private static void Claim(Control control)
    {
        control.MouseFilter = MouseFilterEnum.Ignore;
        control.FocusMode = FocusModeEnum.None;
    }

    private void MoveTo(Vector2 tip)
    {
        _tip = tip.Clamp(Vector2.Zero, Screen);
        Point();
        QueueRedraw();
    }

    /// <summary>Works out what is under the hand now.</summary>
    private void Point()
    {
        var tile = TileUnderHand();
        var pointed = tile is { } index ? _tiles[index] : _targets.Find(target => IsUnderHand(target.Control)).Control;
        if (pointed != _pointed)
        {
            if (_pointed is IPointable before)
                before.IsPointed = false;
            _pointed = pointed;
            if (_pointed is IPointable now)
                now.IsPointed = true;
        }

        if (tile == _shownTile)
            return;
        _shownTile = tile;
        if (IsHoldingToken)
            TokenMoved?.Invoke(tile);
    }

    private bool IsUnderHand(Control control) =>
        control.IsVisibleInTree() && control is not BaseButton { Disabled: true } && control.GetGlobalRect().HasPoint(_tip);

    private int? TileUnderHand()
    {
        for (var i = 0; i < _tiles.Count; i++)
        {
            if (IsUnderHand(_tiles[i]))
                return i;
        }

        return null;
    }

    private void Press()
    {
        Point();
        var isOnToken = _tip.DistanceTo(_tokenPlace - TokenOffset) <= TokenRadius + 4;
        switch (_token?.Press(_shownTile, isOnToken) ?? TokenMove.None)
        {
            case TokenMove.Placed:
                _tokenPlace = _tip + TokenOffset;
                QueueRedraw();
                Sounds.Play("menu_choose");
                TokenPlaced?.Invoke(_token!.Tile!.Value);
                return;
            case TokenMove.Taken:
                Take();
                return;
        }

        _targets.Find(target => IsUnderHand(target.Control)).Press?.Invoke();
    }

    private void Take()
    {
        QueueRedraw();
        Sounds.Play("menu_move");
        TokenTaken?.Invoke();
        TokenMoved?.Invoke(_shownTile);
    }

    private void GoBack()
    {
        if (_token is null)
        {
            Leave();
            return;
        }

        if (_token.TakeBack())
            Take();
        _leave.Press();
    }

    private void Leave()
    {
        Sounds.Play("menu_choose");
        Left?.Invoke();
    }

    private void Start()
    {
        if (CanStart)
            StartPressed?.Invoke();
    }

    public override void _Draw()
    {
        if (_token is not null)
            DrawToken(this, _token.IsHeld ? _tip + TokenOffset : _tokenPlace, _color, _label, TokenRadius);

        DrawSetTransform(_tip, Mathf.DegToRad(-32));
        DrawFingers(3.5f, Look.Soot);
        DrawCapsule(new Vector2(9, 77), new Vector2(31, 77), 11.5f, Look.Soot);
        DrawCapsule(new Vector2(9, 77), new Vector2(31, 77), 8, _token is null ? new Color("e58036") : _color);
        DrawFingers(0, Colors.White);
        foreach (var x in new[] { 21.7f, 33.8f })
            DrawLine(new Vector2(x, 36), new Vector2(x, 49), Look.Soot, 2.2f, antialiased: true);
        DrawLine(new Vector2(8, 38), new Vector2(8, 46), Look.Soot, 2.2f, antialiased: true);
        DrawSetTransform(Vector2.Zero);

        if (_leave.Part > RingFrom)
        {
            var part = (_leave.Part - RingFrom) / (1 - RingFrom);
            DrawArc(_tip, 36, 0, Mathf.Tau, 48, new Color(Look.Soot, 0.7f), 10, antialiased: true);
            DrawArc(_tip, 36, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * part, 48, Look.Paper, 6, antialiased: true);
        }
    }

    /// <summary>Draws the token of a player, with their number on it.</summary>
    public static void DrawToken(CanvasItem canvas, Vector2 middle, Color color, string label, float radius)
    {
        canvas.DrawCircle(middle + new Vector2(0, 2.5f), radius, new Color(Look.Soot, 0.5f), antialiased: true);
        canvas.DrawCircle(middle, radius, Look.Soot, antialiased: true);
        canvas.DrawCircle(middle, radius * 0.88f, color, antialiased: true);
        canvas.DrawCircle(middle, radius * 0.64f, Look.Paper, antialiased: true);
        var size = (int)(radius * 0.74f);
        canvas.DrawString(
            Look.Shout, middle + new Vector2(-radius, size * 0.36f), label, HorizontalAlignment.Center, 2 * radius, size, Look.Soot);
    }

    private void DrawFingers(float extra, Color color)
    {
        foreach (var (from, to, radius) in Fingers)
            DrawCapsule(from, to, radius + extra, color);
    }

    private void DrawCapsule(Vector2 from, Vector2 to, float radius, Color color)
    {
        DrawLine(from, to, color, 2 * radius, antialiased: true);
        DrawCircle(from, radius, color, antialiased: true);
        DrawCircle(to, radius, color, antialiased: true);
    }
}
