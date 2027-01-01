using System.Diagnostics;

namespace Bts.Lobby.Tests;

/// <summary>These use real sockets, so they fail while copies of the game are connected on this PC.</summary>
public sealed class LocalLobbyTests : IDisposable
{
    private readonly List<LocalLobbyService> _services = [];

    public void Dispose() => _services.ForEach(service => service.Dispose());

    [Fact]
    public void FindsTheLobbyByItsCode()
    {
        var host = Create();
        var guest = Create();
        host.Host();
        Assert.Equal(LobbyStatus.Open, host.Status);
        Assert.True(JoinCode.TryNormalize(host.Code, out _));

        guest.Join(host.Code);
        RunUntil(() => host.Members.Count == 2 && guest.Members.Count == 2);
        Assert.Equal(host.Members, guest.Members);
        Assert.Equal(host.LocalId, guest.Owner);

        guest.Send(host.LocalId, Channel.Lobby, [1, 2, 3], reliable: true);
        (ulong From, byte[]? Data) got = default;
        RunUntil(() => host.TryReceive(Channel.Lobby, out got.From, out got.Data));
        Assert.Equal(guest.LocalId, got.From);
        Assert.Equal([1, 2, 3], got.Data);

        host.Leave();
        RunUntil(() => guest.Members.Count == 1);
        Assert.Equal(guest.LocalId, guest.Owner);
    }

    [Fact]
    public void SaysWhyJoiningFailed()
    {
        var host = Create();
        host.Host();
        var guest = Create();
        guest.Join("ZZZZZ");
        Assert.Equal(LobbyStatus.Opening, guest.Status);
        RunUntil(() => guest.Status == LobbyStatus.Closed);
        Assert.Equal(LobbyError.NotFound, guest.Error);

        var old = Create("old");
        old.Join(host.Code);
        RunUntil(() => old.Status == LobbyStatus.Closed);
        Assert.Equal(LobbyError.WrongVersion, old.Error);

        host.SetPlaying(true);
        guest.Join(host.Code);
        RunUntil(() => guest.Status == LobbyStatus.Closed);
        Assert.Equal(LobbyError.Playing, guest.Error);

        host.SetPlaying(false);
        guest.Join(host.Code);
        RunUntil(() => guest.Status == LobbyStatus.Open);
        Assert.Equal(LobbyError.None, guest.Error);
    }

    private LocalLobbyService Create(string version = "new")
    {
        var service = new LocalLobbyService(version, delayMs: 20);
        _services.Add(service);
        return service;
    }

    private void RunUntil(Func<bool> isDone)
    {
        var clock = Stopwatch.StartNew();
        while (!isDone())
        {
            Assert.True(clock.ElapsedMilliseconds < 5000, "It never happened.");
            _services.ForEach(service => service.Update(Environment.TickCount64));
            Thread.Sleep(5);
        }
    }
}
