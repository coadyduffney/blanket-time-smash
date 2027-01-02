using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Bts.Lobby.Tests;

/// <summary>A lobby service that runs elsewhere must look the same from here. These use a real pipe.</summary>
public sealed class HelperLobbyTests : IDisposable
{
    private readonly ScriptedService _real = new();
    private readonly List<Helper> _helpers = [];
    private readonly HelperLobbyService _lobby;

    public HelperLobbyTests() => _lobby = new HelperLobbyService(StartHelper);

    public void Dispose()
    {
        _lobby.Dispose();
        _helpers.ForEach(helper => helper.Dispose());
    }

    [Fact]
    public void StartsTheHelperOnlyForOnlinePlay()
    {
        _lobby.Update(0);
        _lobby.Leave();
        Assert.Empty(_helpers);

        _lobby.Host();
        Assert.Equal(LobbyStatus.Opening, _lobby.Status);
        Assert.Single(_helpers);
    }

    [Fact]
    public void ShowsTheLobbyOfTheHelper()
    {
        Open();
        Assert.Equal(7ul, _lobby.LocalId);
        Assert.Equal("ABCDE", _lobby.Code);
        Assert.Equal([7ul, 8ul], _lobby.Members);
        Assert.Equal(8ul, _lobby.Owner);
        Assert.Equal("Zoë", _lobby.NameOf(8));
        Assert.Equal("Player", _lobby.NameOf(99));
        RunUntil(() => _lobby.ConnectionTo(8) == new ConnectionQuality(42, IsRelayed: true));
        Assert.Equal(default, _lobby.ConnectionTo(99));

        _real.Do(real => real.MemberIds = [7]);
        RunUntil(() => _lobby.Members.Count == 1);
        Assert.Equal("Zoë", _lobby.NameOf(8)); // The results still show who left.
    }

    [Fact]
    public void CarriesMessagesBothWays()
    {
        Open();
        _lobby.Send(8, Channel.Match, [1, 2, 3], reliable: false);
        _lobby.Send(8, Channel.Lobby, [], reliable: true);
        RunUntil(() => _real.Sent.Count == 2);
        Assert.Equal(["8 Match 1,2,3 False", "8 Lobby  True"], _real.Sent);

        _real.Do(real =>
        {
            real.Arrive(8, Channel.Match, [4]);
            real.Arrive(8, Channel.Match, [5, 6]);
            real.Arrive(8, Channel.Lobby, [7]);
        });
        Assert.Equal([7], Receive(Channel.Lobby));
        Assert.Equal([4], Receive(Channel.Match));
        Assert.Equal([5, 6], Receive(Channel.Match));
    }

    [Fact]
    public void NeverHandsOutAMessageFromSomeoneWhoLeft()
    {
        Open();
        _real.Do(real => real.Arrive(8, Channel.Match, [4]));
        _real.Do(real => real.MemberIds = [7]);
        RunUntil(() => _lobby.Members.Count == 1);
        Assert.False(_lobby.TryReceive(Channel.Match, out _, out _));
    }

    [Theory]
    [InlineData(LobbyError.Unavailable)]
    [InlineData(LobbyError.NotFound)]
    [InlineData(LobbyError.WrongVersion)]
    public void SaysWhyItFailed(LobbyError error)
    {
        _real.JoinError = error;
        _lobby.Join("QWERT");
        Assert.Equal(LobbyStatus.Opening, _lobby.Status);
        RunUntil(() => _lobby.Status == LobbyStatus.Closed);
        Assert.Equal(error, _lobby.Error);
        Assert.Equal("QWERT", _real.JoinedCode);

        // The same helper can try again.
        Open();
        Assert.Equal(LobbyError.None, _lobby.Error);
        Assert.Single(_helpers);
    }

    [Fact]
    public void LeavesAtOnceAndForGood()
    {
        Open();
        _lobby.Leave();
        Assert.Equal(LobbyStatus.Closed, _lobby.Status);
        Assert.Empty(_lobby.Members);
        Assert.Equal("", _lobby.Code);

        // The news that the lobby is open may still be on its way, and must not bring it back.
        RunFor(300, () => Assert.Equal(LobbyStatus.Closed, _lobby.Status));
        Assert.Equal(LobbyStatus.Closed, _real.Status);
    }

    [Fact]
    public void PassesOnThatAMatchIsGoing()
    {
        Open();
        _lobby.SetPlaying(true);
        RunUntil(() => _real.IsPlaying);
        _lobby.SetPlaying(false);
        RunUntil(() => !_real.IsPlaying);
    }

    [Fact]
    public void LosesTheLobbyWithTheHelperAndStartsANewOne()
    {
        Open();
        _helpers[0].Crash();
        RunUntil(() => _lobby.Status == LobbyStatus.Closed);
        Assert.Equal(LobbyError.Lost, _lobby.Error);
        Assert.Empty(_lobby.Members);
        _lobby.Send(8, Channel.Match, [1], reliable: false); // Goes nowhere, and does no harm.

        Open();
        Assert.Equal(2, _helpers.Count);
    }

    [Fact]
    public void SaysThatTheHelperCannotStart()
    {
        using var broken = new HelperLobbyService(_ => null);
        broken.Host();
        broken.Update(0);
        Assert.Equal(LobbyStatus.Closed, broken.Status);
        Assert.Equal(LobbyError.Broken, broken.Error);

        // One that ends before it says anything.
        using var early = new HelperLobbyService(_ => new Silent { HasExited = true });
        early.Host();
        early.Update(0);
        Assert.Equal(LobbyError.Broken, early.Error);

        // One that never says anything.
        var silent = new Silent();
        using var stuck = new HelperLobbyService(_ => silent);
        stuck.Host();
        stuck.Update(1000);
        stuck.Update(1000 + HelperLobbyService.AnswerMs);
        Assert.Equal(LobbyStatus.Opening, stuck.Status);
        stuck.Update(1001 + HelperLobbyService.AnswerMs);
        Assert.Equal(LobbyError.Broken, stuck.Error);
        Assert.True(silent.IsStopped);
    }

    [Fact]
    public void SendsTheGoodbyeBeforeItCloses()
    {
        Open();
        _lobby.Send(8, Channel.Match, [9], reliable: true);
        _lobby.Dispose();
        Assert.Equal(["8 Match 9 True"], _real.Sent);
        Assert.True(_real.IsDisposed);
        Assert.True(_helpers[0].HasExited);
    }

    [Fact]
    public void TheHelperEndsWhenTheGameIsGone()
    {
        // The game crashed, so nothing says goodbye.
        var name = HelperLink.NewName();
        var game = HelperLink.Listen(name);
        using var helper = new Helper(name, _real);
        game.Abort();
        Assert.True(SpinWait.SpinUntil(() => helper.HasExited, 5000));
        Assert.True(_real.IsDisposed);
    }

    /// <summary>Windows makes a short wait last 16 ms, which would be a whole frame of extra delay online.</summary>
    [Fact]
    public void WaitsNoLongerThanItShould()
    {
        var link = HelperLink.Listen(HelperLink.NewName());
        var times = new double[101];
        for (var i = 0; i < times.Length; i++)
        {
            var clock = Stopwatch.StartNew();
            link.WaitForNews(1);
            times[i] = clock.Elapsed.TotalMilliseconds;
        }

        link.Abort();
        Array.Sort(times);
        // Not the middle one: on a busy PC many waits end late, but the rounding would make the quick ones long too.
        Assert.InRange(times[times.Length / 10], 0.5, 6);
    }

    private void Open()
    {
        _lobby.Host();
        RunUntil(() => _lobby.Status == LobbyStatus.Open);
    }

    private byte[] Receive(Channel channel)
    {
        (ulong From, byte[]? Data) got = default;
        RunUntil(() => _lobby.TryReceive(channel, out got.From, out got.Data));
        Assert.Equal(8ul, got.From);
        return got.Data!;
    }

    private void RunUntil(Func<bool> isDone)
    {
        var clock = Stopwatch.StartNew();
        while (!isDone())
        {
            Assert.True(clock.ElapsedMilliseconds < 5000, "It never happened.");
            _lobby.Update(Environment.TickCount64);
            Thread.Sleep(1);
        }
    }

    private void RunFor(int ms, Action check)
    {
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < ms; Thread.Sleep(1))
        {
            _lobby.Update(Environment.TickCount64);
            check();
        }
    }

    private Helper StartHelper(string name)
    {
        var helper = new Helper(name, _real);
        _helpers.Add(helper);
        return helper;
    }

    /// <summary>The other program, as a thread.</summary>
    private sealed class Helper : IHelperProcess, IDisposable
    {
        private readonly HelperLink _link;
        private readonly Thread _thread;

        public Helper(string name, ILobbyService service)
        {
            _link = HelperLink.Connect(name);
            _thread = new Thread(() => HelperLoop.Run(service, _link)) { IsBackground = true };
            _thread.Start();
        }

        public bool HasExited => !_thread.IsAlive;

        public void Crash() => _link.Abort();

        public void Stop() => Crash();

        public void Dispose()
        {
            _link.Abort();
            _thread.Join(5000);
        }
    }

    private sealed class Silent : IHelperProcess
    {
        public bool HasExited { get; init; }
        public bool IsStopped { get; private set; }
        public void Stop() => IsStopped = true;
    }

    /// <summary>Stands in for Steam. The helper's thread uses it, so the test changes it between two updates.</summary>
    private sealed class ScriptedService : ILobbyService
    {
        private readonly Queue<(ulong, byte[])>[] _inbox = [new(), new()];
        private readonly Queue<Action<ScriptedService>> _changes = new();
        private readonly List<string> _sent = [];

        public LobbyError JoinError { get; set; }
        public string JoinedCode { get; private set; } = "";
        public bool IsPlaying { get; private set; }
        public bool IsDisposed { get; private set; }
        public ulong[] MemberIds { get; set; } = [];

        public IReadOnlyList<string> Sent
        {
            get
            {
                lock (_sent)
                    return [.. _sent];
            }
        }

        public LobbyStatus Status { get; private set; }
        public LobbyError Error { get; private set; }
        public ulong LocalId => 7;
        public string Code => Status == LobbyStatus.Open ? "ABCDE" : "";
        public IReadOnlyList<ulong> Members => MemberIds;
        public ulong Owner => Status == LobbyStatus.Open ? 8ul : 0;

        public void Do(Action<ScriptedService> change)
        {
            lock (_changes)
                _changes.Enqueue(change);
        }

        public void Arrive(ulong from, Channel channel, byte[] data) => _inbox[(int)channel].Enqueue((from, data));

        public string NameOf(ulong member) => member == 8 ? "Zoë" : "Me";

        public ConnectionQuality ConnectionTo(ulong member) => member == 8 ? new(42, IsRelayed: true) : default;

        public void Host() => (Status, Error, MemberIds, IsDisposed) = (LobbyStatus.Open, LobbyError.None, [7, 8], false);

        public void Join(string code) => (Status, Error, JoinedCode) = (LobbyStatus.Closed, JoinError, code);

        public void Leave() => (Status, Error, MemberIds) = (LobbyStatus.Closed, LobbyError.None, []);

        public void SetPlaying(bool isPlaying) => IsPlaying = isPlaying;

        public void Update(long nowMs)
        {
            lock (_changes)
            {
                if (_changes.TryDequeue(out var change))
                    change(this);
            }
        }

        public void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable)
        {
            lock (_sent)
                _sent.Add($"{member} {channel} {string.Join(',', data.ToArray())} {reliable}");
        }

        public bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data)
        {
            var hasMessage = _inbox[(int)channel].TryDequeue(out var message);
            (member, data) = message;
            return hasMessage;
        }

        public void Dispose()
        {
            Leave();
            IsDisposed = true;
        }
    }
}
