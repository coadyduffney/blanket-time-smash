using Bts.Rollback;
using Godot;

namespace Bts.Game;

/// <summary>Switches between the menu and a match, and keeps the match running.</summary>
public sealed partial class Main : Node
{
    private MenuScreen? _menu;
    private MatchScreen? _match;
    private OfflineTest? _offlineTest;

    public override void _Ready() => ShowMenu();

    public override void _PhysicsProcess(double delta)
    {
        var nowMs = _offlineTest?.Update() ?? (long)Time.GetTicksMsec();
        _match?.Advance(nowMs);
    }

    /// <summary>Leaves the menu for a match in which the config's local player is at this PC.</summary>
    public void StartMatch(SessionConfig config, ITransport transport, IReadOnlyList<string> names)
    {
        _menu?.QueueFree();
        _menu = null;
        _match = new MatchScreen(config, transport, names);
        _match.Left += ShowMenu;
        AddChild(_match);
    }

    private void StartOfflineTest()
    {
        _offlineTest = new OfflineTest(GD.Randi());
        StartMatch(_offlineTest.Config, _offlineTest.Transport, _offlineTest.Names);
    }

    private void ShowMenu()
    {
        _match?.QueueFree();
        _match = null;
        _offlineTest = null;
        _menu = new MenuScreen();
        _menu.OfflineTestChosen += StartOfflineTest;
        _menu.QuitChosen += () => GetTree().Quit();
        AddChild(_menu);
    }
}
