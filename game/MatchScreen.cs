using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>One match as this player sees it, from the first tick to the message about how it ended.</summary>
public sealed partial class MatchScreen : Control
{
    /// <summary>Shorter waits than this are not worth a message.</summary>
    private const int TicksBeforeNotice = 30;

    private readonly string[] _names;
    private readonly int _localPlayer;
    private readonly SessionRunner _runner;
    private readonly EventFeed _events = new();
    private readonly LocalInput _input = new();

    private readonly BoxArena _arena;
    private readonly DamagePanels _panels;
    private readonly Control _keyHints = CreateKeyHints();
    private readonly Label _watchHint = Look.Label("20XX. Press any control to take over from red.", Look.PlainBold, 18, Look.Cream);
    private readonly DebugOverlay _overlay = new() { Visible = false };
    private readonly WaitingNotice _waitingNotice = new();

    /// <summary>Updates that could not run a tick: all so far, and those since the last one that could.</summary>
    private int _waitingTicks;
    private int _waitingStreak;

    private bool _showsEnd;

    private Func<MatchState, InputFrame>? _autopilot;

    /// <summary>The press that chose the match in the menu must be over before one counts as taking over.</summary>
    private bool _hasLetGo;

    public MatchScreen(
        SessionConfig config, ITransport transport, IReadOnlyList<string> names,
        Func<MatchState, InputFrame>? autopilot)
    {
        _names = [.. names];
        _autopilot = autopilot;
        _localPlayer = config.LocalPlayer;
        _runner = new SessionRunner(new RollbackSession(config, transport));
        SetAnchorsPreset(LayoutPreset.FullRect);
        var sprites = new FighterSprites();
        AddChild(_arena = new BoxArena(sprites));
        AddChild(_panels = new DamagePanels(sprites));
        AddChild(_keyHints);
        _watchHint.Visible = autopilot is not null;
        _watchHint.Position = new Vector2(0, 60);
        _watchHint.Size = new Vector2(1280, 24);
        _watchHint.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(_watchHint);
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

        var result = _runner.Update(ReadInput(), nowMs);
        _waitingStreak = result == StepResult.Waiting ? _waitingStreak + 1 : 0;
        if (result == StepResult.Waiting)
            _waitingTicks++;

        ShowMatch();
        if (result == StepResult.Ended && !_showsEnd)
            ShowEnd();
    }

    /// <summary>What this PC does now: the person at it, or the autopilot until they touch a control.</summary>
    private InputFrame ReadInput()
    {
        var input = _input.Read();
        if (_autopilot is null)
            return input;

        var isTouched = input != InputFrame.Neutral;
        _hasLetGo |= !isTouched;
        if (!isTouched || !_hasLetGo)
            return _autopilot(Session.Current);

        _autopilot = null;
        _names[_localPlayer] = "You";
        _watchHint.Hide();
        return input;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        if (key.Keycode == Key.F3)
        {
            _overlay.Visible = _arena.ShowsHitAreas = !_overlay.Visible;
            _keyHints.Visible = !_overlay.Visible && !_showsEnd; // They share a corner.
        }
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
        _panels.Show(Session.Current, _names);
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
        var hints = new HBoxContainer { Position = new Vector2(36, 16) };
        hints.AddThemeConstantOverride("separation", 26);
        foreach (var (key, action) in new[]
            { ("WASD", "Move"), ("Ctrl", "Walk"), ("Space", "Jump"), ("J", "Attack"), ("K", "Smash"), ("L", "Shield, dodge"),
              ("H", "Grab"), ("F3", "Overlay"), ("Esc", "Leave") })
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
