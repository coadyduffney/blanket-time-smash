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

    /// <summary>Sets up the same kind of match again.</summary>
    private Func<OfflineTest>? _createOfflineTest;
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
        _match?.QueueFree();
        _match = new MatchScreen(config, transport, names, autopilot, canRematch: _createOfflineTest is not null);
        _match.Left += ShowMenu;
        _match.RematchChosen += () => StartOffline(_createOfflineTest!);
        AddChild(_match);
    }

    private void StartOfflineTest(int botCount)
    {
        _botCount = botCount;
        StartOffline(() => OfflineTest.WithRandomBots(botCount, GD.Randi()));
    }

    private void StartOffline(Func<OfflineTest> create)
    {
        _createOfflineTest = create;
        var test = _offlineTest = create();
        StartMatch(test.Config, test.Transport, test.Names, test.Autopilot);
    }

    private void ShowMenu()
    {
        _match?.QueueFree();
        _match = null;
        _offlineTest = null;
        _createOfflineTest = null;
        _menu = new MenuScreen(_botCount);
        _menu.OfflineTestChosen += StartOfflineTest;
        _menu.TwentyXxChosen += () => StartOffline(() => OfflineTest.TwentyXx(GD.Randi()));
        _menu.QuitChosen += () => GetTree().Quit();
        AddChild(_menu);
    }
}
