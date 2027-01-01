using System.Globalization;
using Bts.Lobby;
using Bts.Rollback;
using Godot;

namespace Bts.Game;

/// <summary>A table of connection details in the top left corner. F3 toggles it.</summary>
public sealed partial class DebugOverlay : PanelContainer
{
    private readonly GridContainer _table = new() { Columns = 2 };
    private readonly Label _tick;
    private readonly Label _confirmedTick;
    private readonly Label _rollbackTicks;
    private readonly Label _waiting;
    private readonly Label _checksums;
    private readonly Label _frameTime;
    private readonly Label _frameRate;
    private readonly Label _input;
    private readonly List<(Label Value, Func<ConnectionQuality> Read)> _connections = [];

    public DebugOverlay()
    {
        Position = new Vector2(16, 16);
        CustomMinimumSize = new Vector2(231, 0);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("080a0be0"),
            ContentMarginLeft = 19,
            ContentMarginTop = 14,
            ContentMarginRight = 19,
            ContentMarginBottom = 14,
        });
        _table.AddThemeConstantOverride("h_separation", 20);
        _table.AddThemeConstantOverride("v_separation", 9);
        AddChild(_table);

        _tick = AddRow("Tick");
        _confirmedTick = AddRow("Confirmed tick");
        _rollbackTicks = AddRow("Rollback ticks");
        _waiting = AddRow("Waiting");
        _checksums = AddRow("Checksums");
        _frameTime = AddRow("Frame time");
        _frameRate = AddRow("Frame rate");
        _input = AddRow("Input");
    }

    /// <summary>Adds a line about the connection to another player.</summary>
    public void AddConnection(string name, Func<ConnectionQuality> read) => _connections.Add((AddRow(name), read));

    /// <param name="waitingTicks">How many updates so far could not run a tick.</param>
    public void Show(RollbackSession session, int waitingTicks)
    {
        _tick.Text = Number(session.Current.Tick);
        _confirmedTick.Text = Number(session.ConfirmedTick);
        _rollbackTicks.Text = Number(session.LastRollbackTicks);
        _waiting.Text = Number(waitingTicks);
        _checksums.Text = session.EndReason == EndReason.Desync ? "Mismatch" : "OK";
        _frameTime.Text = string.Create(CultureInfo.InvariantCulture, $"{FrameMs():0.0} ms");
        _frameRate.Text = Number((int)Engine.GetFramesPerSecond());
        _input.Text = InputText();
        foreach (var (value, read) in _connections)
        {
            var connection = read();
            value.Text = connection.PingMs is { } ping ? $"{ping} ms, {(connection.IsRelayed ? "relayed" : "direct")}" : "?";
        }
    }

    /// <summary>The device in use, and how many controllers there are if that is more than one: Steam can add a copy.</summary>
    private static string InputText()
    {
        if (!InputDevices.UsesPad)
            return "Keyboard";

        var name = InputDevices.PadName is { Length: > 0 } known ? known : "Controller";
        var count = Input.GetConnectedJoypads().Count;
        return (name.Length > 28 ? name[..27] + "…" : name) + (count > 1 ? $" (1 of {count})" : "");
    }

    /// <summary>
    /// The work in a frame: the slowest simulation step of the last second, plus drawing. It leaves out the
    /// wait for the screen, which would otherwise hide how much time is to spare.
    /// </summary>
    private double FrameMs() =>
        Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000
        + RenderingServer.GetFrameSetupTimeCpu()
        + RenderingServer.ViewportGetMeasuredRenderTimeCpu(GetViewport().GetViewportRid());

    public override void _Ready() =>
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);

    private Label AddRow(string name)
    {
        var value = Look.Label("", Look.PlainBold, 14, Look.Paper);
        _table.AddChild(Look.Label(name, Look.Plain, 14, Look.Paper));
        _table.AddChild(value);
        return value;
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
