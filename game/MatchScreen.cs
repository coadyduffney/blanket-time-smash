using Bts.Lobby;
using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>One match as this player sees it, from the first tick to the message about how it ended.</summary>
public sealed partial class MatchScreen : Control
{
    /// <summary>Shorter waits than this are not worth a message.</summary>
    private const int TicksBeforeNotice = 30;

    /// <summary>
    /// How long the last moment stays before the results. It also covers the time in which news of someone who
    /// left online can still change how it ended.
    /// </summary>
    private const int FinishTicks = 130;

    private readonly Seat[] _seats;
    private readonly int _localPlayer;
    private readonly SessionRunner _runner;
    private readonly EventFeed _events = new();
    private readonly LocalInput _input = new();

    private readonly BoxArena _arena;
    private readonly DamagePanels _panels;
    private readonly MatchClock _clock = new();
    private readonly Control _outNotice = CreateOutNotice();
    private readonly ControlHints _hints = new();
    private readonly Label _watchHint = Look.Label("20XX. Press any control to take over from red.", Look.PlainBold, 18, Look.Cream);
    private readonly DebugOverlay _overlay = new() { Visible = false };
    private readonly WaitingNotice _waitingNotice = new();
    private readonly HowToPlayScreen _howToPlay;
    private readonly PauseMenu _pause;

    /// <summary>Only while it is open.</summary>
    private SettingsScreen? _settings;

    /// <summary>The last step of the countdown that was announced, counted in seconds from the start.</summary>
    private int _announcedStep = -1;
    private InkBanner? _countBanner;

    /// <summary>Updates that could not run a tick: all so far, and those since the last one that could.</summary>
    private int _waitingTicks;
    private int _waitingStreak;

    private bool _showsEnd;

    /// <summary>Updates since the match was surely over.</summary>
    private int _finishTicks;

    /// <summary>How long the sound for winning or losing lasts.</summary>
    private double _stingerSeconds;
    private readonly bool _canRematch;
    private readonly string _leaveText;
    private ResultsScreen? _results;

    private Func<MatchState, InputFrame>? _autopilot;

    /// <summary>The press that chose the match in the menu must be over before one counts as taking over.</summary>
    private bool _hasLetGo;

    public MatchScreen(
        SessionConfig config, ITransport transport, IReadOnlyList<Seat> seats,
        Func<MatchState, InputFrame>? autopilot, bool canRematch, string leaveText)
    {
        _canRematch = canRematch;
        _leaveText = leaveText;
        _seats = [.. seats];
        _autopilot = autopilot;
        _localPlayer = config.LocalPlayer;
        _runner = new SessionRunner(new RollbackSession(config, transport));
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_arena = new BoxArena());
        AddChild(_panels = new DamagePanels());
        AddChild(_clock);
        AddChild(_outNotice);
        AddChild(_hints);
        _watchHint.Visible = autopilot is not null;
        _watchHint.Position = new Vector2(0, 112);
        _watchHint.Size = new Vector2(1280, 24);
        _watchHint.HorizontalAlignment = HorizontalAlignment.Center;
        Look.Outline(_watchHint);
        AddChild(_watchHint);
        AddChild(_waitingNotice);
        AddChild(_overlay);
        _howToPlay = new HowToPlayScreen(_seats[_localPlayer].Character, _seats[_localPlayer].Color, isOverlay: true, startOnMoves: true)
        {
            Visible = false,
        };
        _howToPlay.Closed += CloseHowToPlay;
        _howToPlay.LeaveChosen += Leave;
        _howToPlay.SettingsChosen += () => OpenSettings(_howToPlay, () => OpenHowToPlay(showMoves: false));
        AddChild(_howToPlay);
        _pause = new PauseMenu(leaveText) { Visible = false };
        _pause.Resumed += ClosePause;
        _pause.LeaveChosen += Leave;
        _pause.SettingsChosen += () => OpenSettings(_pause, _pause.Reopen);
        AddChild(_pause);
    }

    /// <summary>The player wants to leave the match.</summary>
    public event Action? Left;

    /// <summary>Tells the others that this player is going, so that they need not wait.</summary>
    public void SayGoodbye() => Session.Leave();

    /// <summary>Lists how good the connections to the others are in the overlay.</summary>
    /// <param name="connectionTo">Takes the number of a player.</param>
    public void ShowConnections(Func<int, ConnectionQuality> connectionTo)
    {
        for (var i = 0; i < _seats.Length; i++)
        {
            var player = i;
            if (player != _localPlayer)
                _overlay.AddConnection(_seats[player].Name, () => connectionTo(player));
        }
    }

    /// <summary>The player wants the same match again.</summary>
    public event Action? RematchChosen;

    private RollbackSession Session => _runner.Session;

    public override void _Ready() => ShowMatch();

    /// <summary>Plays one tick. Call it 60 times a second.</summary>
    public void Advance(long nowMs)
    {
        var result = StepResult.Ended;
        if (!_runner.HasStopped)
        {
            result = _runner.Update(ReadInput(), nowMs);
            _waitingStreak = result == StepResult.Waiting ? _waitingStreak + 1 : 0;
            if (result == StepResult.Waiting)
                _waitingTicks++;
        }

        // The session goes on behind the results, so that the others surely get to theirs.
        if (_results is not null || _showsEnd)
            return;

        ShowMatch();
        var isDecided = Session.Current.HasEnded && Session.ConfirmedTick >= Session.Current.EndTick;
        if (isDecided && Session.EndReason != EndReason.Desync)
            Finish();
        else if (result == StepResult.Ended)
            ShowEnd();
    }

    /// <summary>What this PC does now: the person at it, or the autopilot until they touch a control.</summary>
    private InputFrame ReadInput()
    {
        if (Session.Current.HasEnded)
            return InputFrame.Neutral;
        if (_howToPlay.Visible || _pause.Visible || _settings is not null)
            return _autopilot is not null ? _autopilot(Session.Current) : InputFrame.Neutral;

        var input = _input.Read();
        if (_autopilot is null)
            return input;

        var isTouched = input != InputFrame.Neutral;
        _hasLetGo |= !isTouched;
        if (!isTouched || !_hasLetGo)
            return _autopilot(Session.Current);

        _autopilot = null;
        _seats[_localPlayer] = _seats[_localPlayer] with { Name = "You" };
        _watchHint.Hide();
        return input;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("open_moves") && _results is null && !_showsEnd && _settings is null)
        {
            GetViewport().SetInputAsHandled();
            Sounds.Play("menu_choose");
            if (_howToPlay.Visible)
                CloseHowToPlay();
            else
                OpenHowToPlay(showMoves: true);
        }
        else if (@event.IsActionPressed("show_connection") && _results is null)
        {
            _overlay.Visible = _arena.ShowsHitAreas = !_overlay.Visible;
            _hints.Visible = !_overlay.Visible && !_showsEnd; // They share a corner.
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            // How to play, the settings and the pause menu take this key first while they are open. A controller leaves from
            // How to play, because one press of a button that is so easy to hit must not end an online match.
            GetViewport().SetInputAsHandled();
            Sounds.Play("menu_choose");
            if (_results is null && !_showsEnd)
                _pause.Open();
            else
                Leave(); // Nothing is left to interrupt.
        }
    }

    private void OpenHowToPlay(bool showMoves)
    {
        _howToPlay.Visible = true;
        _howToPlay.OpenOn(_seats[_localPlayer].Character, _seats[_localPlayer].Color, showMoves);
    }

    /// <param name="from">What they were opened from, which hides meanwhile.</param>
    /// <param name="reopen">Shows that again.</param>
    private void OpenSettings(Control from, Action reopen)
    {
        from.Visible = false;
        _settings = new SettingsScreen(isOverlay: true);
        _settings.Closed += () =>
        {
            CloseSettings();
            reopen();
        };
        AddChild(_settings);
    }

    private void CloseSettings()
    {
        _settings?.QueueFree();
        _settings = null;
    }

    private void ClosePause()
    {
        _pause.Visible = false;
        _input.IgnoreHeld();
        GetViewport().GuiReleaseFocus();
    }

    private void CloseHowToPlay()
    {
        _howToPlay.Visible = false;
        _input.IgnoreHeld();
        GetViewport().GuiReleaseFocus();
    }

    /// <summary>Shows "3", "2", "1" and "Fight!" as the countdown reaches each, each of them once.</summary>
    private void AnnounceStart(MatchState state)
    {
        const int TicksPerSecond = 60;
        const int LatestFightSeconds = 1; // How late "Fight!" may still be announced.
        const float FightSeconds = 0.4f; // How long "Fight!" stays. Short, because the fighters can already move behind it.
        if (state.Rules.Countdown == 0 || state.Tick >= state.Rules.Countdown + LatestFightSeconds * TicksPerSecond)
            return;

        // A rollback re-plays ticks, but a step that was announced stays announced.
        var step = state.Tick / TicksPerSecond;
        if (step <= _announcedStep)
            return;
        _announcedStep = step;

        var fightStep = state.Rules.Countdown / TicksPerSecond;
        var isFight = step >= fightStep;
        var number = fightStep - step;
        Sounds.Play(isFight ? "go" : "count");
        if (IsInstanceValid(_countBanner))
            _countBanner!.QueueFree();
        _countBanner = new InkBanner(isFight ? "Fight!" : number.ToString(), isFight ? FightSeconds : 0);
        AddChild(_countBanner);
    }

    private void ShowMatch()
    {
        AnnounceStart(Session.Current);
        var events = _events.Read(Session.Current);
        foreach (var matchEvent in events)
            MatchSounds.Play(matchEvent, Session.Current, _localPlayer);
        _arena.Show(Session.Current, _seats, events, _localPlayer);
        _panels.Show(Session.Current, _seats);
        _clock.Show(Session.Current);
        Music.Follow(Session.Current);
        _outNotice.Visible = !Session.Current.HasEnded && !Session.Current.Fighters[_localPlayer].Active;
        _overlay.Show(Session, _waitingTicks);
        _waitingNotice.Show(
            _waitingStreak > TicksBeforeNotice && !Session.Current.HasEnded && Session.WaitingFor is { } player ? _seats[player].Name : null);
    }

    /// <summary>Lets the last moment sink in, and then shows the results.</summary>
    private void Finish()
    {
        if (_finishTicks++ == 0)
        {
            // Each PC plays it for its own player. Everyone sharing first place has won.
            _stingerSeconds = Sounds.Play(Standings.PlaceOf(Session.Current, _localPlayer) == 1 ? "match_won" : "match_lost");
            Music.Stop();
            var isTimeUp = Session.Current.Fighters.Count(fighter => fighter.Active) > 1;
            AddChild(new InkBanner(isTimeUp ? "Time's up!" : "Finished!"));
        }

        if (_finishTicks < FinishTicks)
            return;

        foreach (var child in GetChildren())
            child.QueueFree();
        _settings = null;
        _results = new ResultsScreen(Session.Current, _seats, _canRematch, _leaveText);
        _results.RematchChosen += () =>
        {
            Session.Leave();
            RematchChosen?.Invoke();
        };
        _results.LeaveChosen += Leave;
        AddChild(_results);
        Music.Play(Music.Menu, afterSeconds: _stingerSeconds - FinishTicks / 60.0); // After the win or lose sound.
    }

    private static Control CreateOutNotice()
    {
        var notice = new Control { Position = new Vector2(36, 66), RotationDegrees = -3, Visible = false };
        notice.AddChild(new TextureRect
        {
            Texture = Look.Load<Texture2D>("ink-stroke.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(-20, -12),
            Size = new Vector2(390, 112),
        });
        var title = Look.Label("You're out", Look.Shout, 32, Colors.White);
        title.Position = new Vector2(34, 8);
        notice.AddChild(title);
        var hint = Look.Label("Watching the rest of the match", Look.Plain, 17, Colors.White);
        hint.Position = new Vector2(36, 50);
        notice.AddChild(hint);
        return notice;
    }

    private void ShowEnd()
    {
        _showsEnd = true;
        _hints.Hide();
        CloseSettings();
        CloseHowToPlay();
        ClosePause();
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

        var back = InkButton.ForDark(_leaveText);
        back.Position = new Vector2((1280 - back.CustomMinimumSize.X) / 2, 295);
        back.Pressed += Leave;
        AddChild(back);
        back.SelectQuietly();
    }

    private void Leave()
    {
        SayGoodbye();
        Left?.Invoke();
    }
}
