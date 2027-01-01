using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Switches between the menu, the select screen and a match, and keeps the match running.</summary>
public sealed partial class Main : Node
{
    /// <summary>The screen that is open. There is always exactly one.</summary>
    private Node? _screen;
    private OfflineTest? _offlineTest;

    /// <summary>Lasts until the game is closed, so that nobody has to choose again for every match.</summary>
    private FighterChoice _choice = new(Roster.All[0], Color: 0, BotCount: 3);

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false; // Closing the window goes through Quit, like the menu does.
        AddChild(new Sounds());
        AddChild(new Music());
        ShowMenu();
    }

    public override void _PhysicsProcess(double delta)
    {
        var nowMs = _offlineTest?.Update() ?? (long)Time.GetTicksMsec();
        (_screen as MatchScreen)?.Advance(nowMs);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
            Quit();
    }

    /// <summary>Gives the audio a moment to let go of the music, which would otherwise be reported as leaked.</summary>
    private async void Quit()
    {
        Music.Silence();
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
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
        var menu = new MenuScreen();
        menu.PracticeChosen += ShowSelect;
        menu.TwentyXxChosen += () => StartOffline(() => OfflineTest.TwentyXx(GD.Randi()), ShowMenu, "Back to menu");
        menu.QuitChosen += Quit;
        Open(menu);
    }

    private void ShowSelect()
    {
        _offlineTest = null;
        Music.Play(Music.Menu);
        var select = new SelectScreen(_choice);
        select.Left += choice =>
        {
            _choice = choice;
            ShowMenu();
        };
        select.Chosen += choice =>
        {
            _choice = choice;
            StartOffline(() => OfflineTest.WithRandomBots(choice, GD.Randi()), ShowSelect, "Change fighter");
        };
        Open(select);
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
