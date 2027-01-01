using Bts.Rollback;
using Bts.Sim;
using Godot;

namespace Bts.Game;

/// <summary>Switches between the menu and a match, and keeps the match running.</summary>
public sealed partial class Main : Node
{
    private MenuScreen? _menu;
    private MatchScreen? _match;
    private OfflineTest? _offlineTest;
    private int _botCount = OfflineTest.MaxBots;

    public override void _Ready()
    {
        AddChild(new Sounds());
        ShowMenu();
    }

    public override void _PhysicsProcess(double delta)
    {
        var nowMs = _offlineTest?.Update() ?? (long)Time.GetTicksMsec();
        _match?.Advance(nowMs);
    }

    /// <summary>Leaves the menu for a match in which the config's local player is at this PC.</summary>
    /// <param name="autopilot">Plays for this PC until the person at it takes over, if given.</param>
    public void StartMatch(
        SessionConfig config, ITransport transport, IReadOnlyList<string> names,
        Func<MatchState, InputFrame>? autopilot = null)
    {
        _menu?.QueueFree();
        _menu = null;
        _match = new MatchScreen(config, transport, names, autopilot);
        _match.Left += ShowMenu;
        AddChild(_match);
    }

    private void StartOfflineTest(int botCount)
    {
        _botCount = botCount;
        StartOffline(OfflineTest.WithRandomBots(botCount, GD.Randi()));
    }

    private void StartOffline(OfflineTest test)
    {
        _offlineTest = test;
        StartMatch(test.Config, test.Transport, test.Names, test.Autopilot);
    }

    private void ShowMenu()
    {
        _match?.QueueFree();
        _match = null;
        _offlineTest = null;
        _menu = new MenuScreen(_botCount);
        _menu.OfflineTestChosen += StartOfflineTest;
        _menu.TwentyXxChosen += () => StartOffline(OfflineTest.TwentyXx(GD.Randi()));
        _menu.QuitChosen += () => GetTree().Quit();
        AddChild(_menu);
    }
}
