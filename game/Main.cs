using Bts.Lobby;
using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Switches between the menu, the select screen, the lobby and a match, and keeps them running.</summary>
public sealed partial class Main : Node
{
    /// <summary>The screen that is open. There is always exactly one.</summary>
    private Node? _screen;
    private OfflineTest? _offlineTest;

    /// <summary>The way to other players.</summary>
    private readonly ILobbyService _service = CreateService();

    /// <summary>The lobby that this player is in, also during a match that started from it.</summary>
    private LobbyRoom? _room;
    private string _typedCode = "";

    /// <summary>What the menu last explained, so that it says everything once.</summary>
    private LobbyError _shownError;

    /// <summary>Lasts until the game is closed, so that nobody has to choose again for every match.</summary>
    private FighterChoice _choice = new(Roster.All[0], Color: 0, BotCount: 3);

    public override void _Ready()
    {
        if (SteamHelper.TryRun())
        {
            GetTree().Quit();
            SetPhysicsProcess(false);
            return;
        }

        GetTree().AutoAcceptQuit = false; // Closing the window goes through Quit, like the menu does.
        GameWindow.Start(GetWindow());
        AddChild(new Sounds());
        AddChild(new Music());
        AddChild(new InputDevices());
        ShowMenu();
    }

    public override void _PhysicsProcess(double delta)
    {
        var realMs = (long)Time.GetTicksMsec();
        UpdateOnline(realMs);
        var nowMs = _offlineTest?.Update() ?? realMs;
        (_screen as MatchScreen)?.Advance(nowMs);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Quit();
    }

    /// <summary>Gives the audio a moment to let go of what is playing, which would otherwise be reported as leaked.</summary>
    private async void Quit()
    {
        (_screen as MatchScreen)?.SayGoodbye();
        Music.Silence();
        Sounds.Silence();
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        _service.Dispose(); // Only now, so that the goodbye gets out.
        GetTree().Quit();
    }

    private void Open(Node screen)
    {
        _screen?.QueueFree();
        _screen = screen;
        AddChild(screen);
    }

    private void ShowMenu()
    {
        _offlineTest = null;
        Music.Play(Music.Menu);
        var menu = new MenuScreen(_typedCode);
        menu.HostChosen += () =>
        {
            _shownError = LobbyError.None;
            menu.ShowNote("Opening a game...", isError: false);
            _service.Host();
        };
        menu.JoinChosen += code =>
        {
            _typedCode = code;
            _shownError = LobbyError.None;
            menu.ShowNote("Looking for that game...", isError: false);
            _service.Join(code);
        };
        menu.PracticeChosen += () =>
        {
            _service.Leave(); // It may still be looking for a game.
            ShowSelect(hasChosen: false);
        };
        menu.TwentyXxChosen += () =>
        {
            _service.Leave();
            StartOffline(() => OfflineTest.TwentyXx(GD.Randi()), ShowMenu, "Back to menu");
        };
        menu.HowToPlayChosen += () =>
        {
            _service.Leave();
            ShowHowToPlay();
        };
        menu.SettingsChosen += () =>
        {
            _service.Leave();
            ShowSettings();
        };
        menu.QuitChosen += Quit;
        Open(menu);
    }

    private void ShowSettings()
    {
        var settings = new SettingsScreen(isOverlay: false);
        settings.Closed += ShowMenu;
        Open(settings);
    }

    private void ShowHowToPlay()
    {
        _offlineTest = null;
        Music.Play(Music.Menu);
        var howToPlay = new HowToPlayScreen(_choice.Character, _choice.Color, isOverlay: false, startOnMoves: false);
        howToPlay.Closed += ShowMenu;
        Open(howToPlay);
    }

    /// <param name="hasChosen">Whether this follows a match, and not the menu.</param>
    private void ShowSelect(bool hasChosen)
    {
        _offlineTest = null;
        Music.Play(Music.Menu);
        var select = new SelectScreen(_choice, hasChosen);
        select.Left += choice =>
        {
            _choice = choice;
            ShowMenu();
        };
        select.Chosen += choice =>
        {
            _choice = choice;
            StartOffline(() => OfflineTest.WithRandomBots(choice, GD.Randi()), () => ShowSelect(hasChosen: true), "Change fighter");
        };
        Open(select);
    }

    /// <summary>
    /// Steam, unless the command line says otherwise. Copies of the game on this PC find each other with "-- --local" at the end of the command line, and
    /// "--local=50" also delays everything by 50 ms.
    /// </summary>
    private static ILobbyService CreateService()
    {
        const string option = "--local";
        foreach (var argument in OS.GetCmdlineUserArgs())
        {
            if (argument == option)
                return new LocalLobbyService(BuildInfo.Compatibility);
            if (argument.StartsWith(option + "=", StringComparison.Ordinal)
                && int.TryParse(argument.AsSpan(option.Length + 1), out var delayMs) && delayMs >= 0)
            {
                return new LocalLobbyService(BuildInfo.Compatibility, delayMs);
            }
        }

        return SteamHelper.CreateService();
    }

    private void UpdateOnline(long nowMs)
    {
        var wasOpening = _service.Status == LobbyStatus.Opening;
        _service.Update(nowMs);
        if (_service.Status == LobbyStatus.Open)
        {
            if (_room is null)
            {
                _room = new LobbyRoom(_service, _choice.Character.Kind, _choice.Color);
                _room.SetStage(_choice.Stage); // Only counts for the host.
                ShowLobby(_room, hasChosen: false);
            }

            _room.Update(nowMs);
            if (_screen is LobbyScreen lobby)
            {
                lobby.Refresh();
                if (_room.Match is { } match)
                    StartOnline(_room, match);
            }
        }
        else if (_service.Status == LobbyStatus.Closed)
        {
            // A match still has to notice by itself that it lost the others, and then says so.
            if (_screen is LobbyScreen)
                LeaveLobby();
            if (_screen is MenuScreen menu && (_service.Error != _shownError || wasOpening))
            {
                _shownError = _service.Error;
                if (ExplainError(_shownError) is { } explanation)
                    menu.ShowNote(explanation, isError: true);
            }
        }
    }

    private static string? ExplainError(LobbyError error) => error switch
    {
        LobbyError.Unavailable => "Steam isn't running. Open Steam, then try again.",
        LobbyError.Offline => "Steam isn't answering. Check your connection, then try again.",
        LobbyError.NotFound => "No game found with that code.",
        LobbyError.Full => "That game is full.",
        LobbyError.WrongVersion => "Your game and theirs are different versions. Everyone needs the latest one.",
        LobbyError.Playing => "They're in the middle of a match. Try again when it's over.",
        LobbyError.Lost => "You lost the connection to the lobby.",
        LobbyError.Broken => "Online play didn't start. Restart the game, then try again.",
        _ => null,
    };

    /// <param name="hasChosen">Whether this follows a match, and not the menu.</param>
    private void ShowLobby(LobbyRoom room, bool hasChosen)
    {
        _offlineTest = null;
        Music.Play(Music.Menu);
        var lobby = new LobbyScreen(_service, room, hasChosen);
        lobby.Left += () =>
        {
            _service.Leave();
            LeaveLobby();
        };
        Open(lobby);
    }

    private void LeaveLobby()
    {
        if (_room is { } room)
        {
            _choice = _choice with
            {
                Character = Array.Find(Roster.All, character => character.Kind == room.Mine.Kind)!, Color = room.Mine.Color,
            };
        }

        _room = null;
        _shownError = LobbyError.None;
        ShowMenu();
    }

    private void StartOnline(LobbyRoom room, StartMessage start)
    {
        var service = _service;
        ulong[] ids = [.. start.Seats.Select(seat => seat.Id)];
        var config = new SessionConfig(ids.Length, Array.IndexOf(ids, service.LocalId), start.MatchId, start.Seed)
        {
            Rules = start.Rules,
            Stage = start.Stage,
            Kinds = [.. start.Seats.Select(seat => seat.Kind)],
        };
        Seat[] seats =
        [
            .. start.Seats.Select(seat => new Seat(
                seat.Id == service.LocalId ? "You" : service.NameOf(seat.Id),
                Array.Find(Roster.All, character => character.Kind == seat.Kind)!, seat.Color)),
        ];

        Music.Play(Music.RandomBattle());
        var match = new MatchScreen(
            config, new MatchTransport(service, ids), seats, autopilot: null, canRematch: false, "Back to lobby");
        match.ShowConnections(player => service.ConnectionTo(ids[player]));
        match.Left += () =>
        {
            if (service.Status != LobbyStatus.Open)
            {
                LeaveLobby();
                return;
            }

            room.Return();
            ShowLobby(room, hasChosen: true);
        };
        Open(match);
    }

    /// <param name="create">Sets up the match, and the same kind of match again for a rematch.</param>
    /// <param name="leave">Opens the screen that comes after the match.</param>
    private void StartOffline(Func<OfflineTest> create, Action leave, string leaveText)
    {
        var test = _offlineTest = create();
        Music.Play(Music.RandomBattle());
        var match = new MatchScreen(test.Config, test.Transport, test.Seats, test.Autopilot, canRematch: true, leaveText);
        match.Left += leave;
        match.RematchChosen += () => StartOffline(create, leave, leaveText);
        Open(match);
    }
}
