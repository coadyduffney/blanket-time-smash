using Bts.Rollback;
using Godot;

namespace Bts.Game;

/// <summary>One match as this player sees it, from the first tick to the message about how it ended.</summary>
public sealed partial class MatchScreen : Control
{
    /// <summary>Shorter waits than this are not worth a message.</summary>
    private const int TicksBeforeNotice = 30;

    private readonly IReadOnlyList<string> _names;
    private readonly int _localPlayer;
    private readonly SessionRunner _runner;
    private readonly EventFeed _events = new();
    private readonly LocalInput _input = new();

    private readonly BoxArena _arena = new();
    private readonly Control _keyHints = CreateKeyHints();
    private readonly DebugOverlay _overlay = new() { Visible = false };
    private readonly WaitingNotice _waitingNotice = new();

    /// <summary>Updates that could not run a tick: all so far, and those since the last one that could.</summary>
    private int _waitingTicks;
    private int _waitingStreak;

    private bool _showsEnd;

    public MatchScreen(SessionConfig config, ITransport transport, IReadOnlyList<string> names)
    {
        _names = names;
        _localPlayer = config.LocalPlayer;
        _runner = new SessionRunner(new RollbackSession(config, transport));
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_arena);
        AddChild(_keyHints);
        AddChild(_waitingNotice);
        AddChild(_overlay);
    }

    /// <summary>The player wants to go back to the menu.</summary>
    public event Action? Left;

    private RollbackSession Session => _runner.Session;

    public override void _Ready() => ShowMatch();

    /// <summary>Plays one tick. Call it 60 times a second.</summary>
    public void Advance(long nowMs)
    {
        if (_runner.HasStopped)
            return;

        var result = _runner.Update(_input.Read(), nowMs);
        _waitingStreak = result == StepResult.Waiting ? _waitingStreak + 1 : 0;
        if (result == StepResult.Waiting)
            _waitingTicks++;

        ShowMatch();
        if (result == StepResult.Ended && !_showsEnd)
            ShowEnd();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        if (key.Keycode == Key.F3)
            _overlay.Visible = _arena.ShowsHitAreas = !_overlay.Visible;
        else if (key.Keycode == Key.Escape)
        {
            Sounds.Play("menu_choose");
            Leave();
        }
    }

    private void ShowMatch()
    {
        var events = _events.Read(Session.Current);
        foreach (var matchEvent in events)
            MatchSounds.Play(matchEvent, Session.Current, _localPlayer);
        _arena.Show(Session.Current, _names, events, _localPlayer);
        _overlay.Show(Session, _waitingTicks);
        _waitingNotice.Show(
            _waitingStreak > TicksBeforeNotice && Session.WaitingFor is { } player ? _names[player] : null);
    }

    private void ShowEnd()
    {
        _showsEnd = true;
        _keyHints.Hide();
        if (Session.DesyncReport is { } report)
            GD.PushError(report);

        var shade = new ColorRect { Color = new Color("080a0b99") };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);

        var reason = Session.EndReason == EndReason.Desync ? "The games stopped matching." : "You lost connection.";
        var message = Look.Label(reason, Look.Shout, 50, Colors.White);
        message.HorizontalAlignment = HorizontalAlignment.Center;
        message.VerticalAlignment = VerticalAlignment.Center;
        message.Position = new Vector2(0, 195);
        message.Size = new Vector2(1280, 71);
        AddChild(message);

        var back = InkButton.ForDark("Back to menu");
        back.Position = new Vector2((1280 - back.CustomMinimumSize.X) / 2, 295);
        back.Pressed += Leave;
        AddChild(back);
        back.SelectQuietly();
    }

    private void Leave()
    {
        Session.Leave();
        Left?.Invoke();
    }

    private static HBoxContainer CreateKeyHints()
    {
        var hints = new HBoxContainer { Position = new Vector2(36, 678) };
        hints.AddThemeConstantOverride("separation", 26);
        foreach (var (key, action) in new[]
            { ("WASD", "Move"), ("Ctrl", "Walk"), ("Space", "Jump"), ("J", "Attack"), ("L", "Air dodge"), ("F3", "Overlay"), ("Esc", "Leave") })
        {
            var cap = Look.Label(key, Look.PlainBold, 14, Look.Soot);
            cap.AddThemeStyleboxOverride("normal", CreateKeyCap());
            var hint = new HBoxContainer();
            hint.AddThemeConstantOverride("separation", 7);
            hint.AddChild(cap);
            hint.AddChild(Look.Label(action, Look.Plain, 16, Look.Cream));
            hints.AddChild(hint);
        }

        return hints;
    }

    private static StyleBoxFlat CreateKeyCap()
    {
        var cap = new StyleBoxFlat
        {
            BgColor = Look.Cream,
            BorderColor = new Color("8d8467"),
            BorderWidthBottom = 3,
            ContentMarginLeft = 8,
            ContentMarginTop = 3,
            ContentMarginRight = 8,
            ContentMarginBottom = 6,
        };
        cap.SetCornerRadiusAll(4);
        return cap;
    }
}
