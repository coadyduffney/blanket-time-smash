using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Bts.Lobby;

/// <summary>
/// Lobbies between copies of the game on this PC, to try out online play without Steam. Every copy takes one
/// of a few ports, which is also its ID, and keeps telling the others which lobby it is in. Nothing leaves
/// the PC, and nothing from outside is listened to.
/// </summary>
/// <param name="version">Only copies with the same one can play together.</param>
/// <param name="delayMs">Holds every message back for this long, like the internet would.</param>
public sealed class LocalLobbyService(string version, int delayMs = 0) : ILobbyService
{
    private const int FirstPort = 47811;
    private const int Ports = 8;

    private const byte HelloType = 1;
    private const byte DataType = 2;
    private const int DataHeaderSize = 2;

    private const int HelloEveryMs = 200;
    private const int SearchMs = 800;

    /// <summary>A window that is being dragged says nothing for a while, and must not lose its place.</summary>
    private const int ForgetMs = 10000;

    private static readonly IPEndPoint[] Addresses =
        [.. Enumerable.Range(FirstPort, Ports).Select(port => new IPEndPoint(IPAddress.Loopback, port))];

    private readonly Dictionary<ulong, (Hello Hello, long AtMs)> _others = [];
    private readonly Queue<(ulong From, byte[] Data)>[] _inbox = [new(), new()];
    private readonly Queue<(ulong From, byte[] Data, long DueMs)> _delayed = new();
    private readonly byte[] _buffer = new byte[2048];

    private Socket? _socket;
    private ulong[] _members = [];
    private long _nowMs;
    private long _helloMs = long.MinValue / 2;
    private long? _searchSinceMs;
    private long _joinedAt;
    private bool _isPlaying;

    public LobbyStatus Status { get; private set; }
    public LobbyError Error { get; private set; }
    public ulong LocalId { get; private set; }
    public string Code { get; private set; } = "";
    public IReadOnlyList<ulong> Members => _members;
    public ulong Owner => _members.Length > 0 ? _members[0] : 0;

    public string NameOf(ulong member) => $"Player {(int)member - FirstPort + 1}";

    public ConnectionQuality ConnectionTo(ulong member) => new(2 * delayMs, IsRelayed: false);

    public void Host()
    {
        if (!TryOpenSocket())
            return;

        Enter(JoinCode.Create(Random.Shared));
    }

    public void Join(string code)
    {
        if (!TryOpenSocket())
            return;

        Code = code;
        Status = LobbyStatus.Opening;
        _searchSinceMs = null; // The time of the last update may be long ago.
        _others.Clear();
    }

    public void Leave() => Close(LobbyError.None);

    public void SetPlaying(bool isPlaying)
    {
        _isPlaying = isPlaying;
        SayHello();
    }

    public void Update(long nowMs)
    {
        _nowMs = nowMs;
        if (_socket is null)
            return;

        Receive(_socket);
        if (Status == LobbyStatus.Opening)
            Search();
        if (Status != LobbyStatus.Open)
            return;

        foreach (var (id, other) in _others.ToArray())
        {
            if (nowMs - other.AtMs > ForgetMs)
                _others.Remove(id);
        }

        _members =
        [
            .. _others.Where(other => other.Value.Hello.Code == Code && other.Value.Hello.Version == version)
                .Select(other => (Id: other.Key, other.Value.Hello.JoinedAt))
                .Append((LocalId, _joinedAt))
                .OrderBy(member => member.Item2).ThenBy(member => member.Item1)
                .Select(member => member.Item1),
        ];
        if (nowMs - _helloMs >= HelloEveryMs)
            SayHello();

        while (_delayed.TryPeek(out var message) && message.DueMs <= nowMs)
        {
            _delayed.Dequeue();
            if (_members.Contains(message.From))
                _inbox[message.Data[1]].Enqueue((message.From, message.Data[DataHeaderSize..]));
        }
    }

    public void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable)
    {
        // Within one PC nothing gets lost, so reliable messages need no extra care.
        if (member != LocalId && _members.Contains(member))
            SendTo((int)member - FirstPort, [DataType, (byte)channel, .. data]);
    }

    public bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data)
    {
        var hasMessage = _inbox[(int)channel].TryDequeue(out var message);
        (member, data) = message;
        return hasMessage;
    }

    public void Dispose() => Leave();

    private bool TryOpenSocket()
    {
        Leave();
        foreach (var address in Addresses)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
            {
                Blocking = false, ExclusiveAddressUse = true, ReceiveBufferSize = 1 << 20,
            };
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    // Otherwise sending to a copy that was closed breaks our own socket.
                    const int ignoreUnreachable = -1744830452;
                    socket.IOControl(ignoreUnreachable, [0, 0, 0, 0], null);
                }

                socket.Bind(address);
                _socket = socket;
                LocalId = (ulong)address.Port;
                return true;
            }
            catch (SocketException)
            {
                socket.Dispose(); // Another copy has this one.
            }
        }

        Error = LobbyError.Full;
        return false;
    }

    private void Enter(string code)
    {
        Code = code;
        Status = LobbyStatus.Open;
        Error = LobbyError.None;
        _joinedAt = DateTime.UtcNow.Ticks;
        _members = [LocalId];
        SayHello();
    }

    private void Search()
    {
        _searchSinceMs ??= _nowMs;
        var found = _others.Values.Where(other => other.Hello.Code == Code).OrderBy(other => other.Hello.JoinedAt).ToArray();
        if (found.Length == 0 || _nowMs - _searchSinceMs < 2 * HelloEveryMs)
        {
            if (_nowMs - _searchSinceMs > SearchMs)
                Close(LobbyError.NotFound);
            return;
        }

        var host = found[0].Hello; // By now everyone in the lobby has said hello, so this is the first.
        if (host.Version != version)
            Close(LobbyError.WrongVersion);
        else if (host.IsPlaying)
            Close(LobbyError.Playing);
        else
            Enter(Code);
    }

    private void Close(LobbyError error)
    {
        if (Status == LobbyStatus.Open)
        {
            Code = "";
            SayHello(); // In no lobby any more.
        }

        _socket?.Dispose();
        _socket = null;
        _others.Clear();
        _delayed.Clear();
        foreach (var inbox in _inbox)
            inbox.Clear();
        _members = [];
        _isPlaying = false;
        Code = "";
        Status = LobbyStatus.Closed;
        Error = error;
    }

    private void Receive(Socket socket)
    {
        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
        while (socket.Available > 0)
        {
            int length;
            try
            {
                length = socket.ReceiveFrom(_buffer, ref from);
            }
            catch (SocketException)
            {
                continue; // Too long to be ours.
            }

            var id = (ulong)((IPEndPoint)from).Port;
            var data = _buffer.AsSpan(0, length);
            if (id is < FirstPort or >= FirstPort + Ports || id == LocalId || length < DataHeaderSize)
                continue;

            if (data[0] == HelloType && Hello.TryRead(data[1..], out var hello))
                _others[id] = (hello, _nowMs);
            else if (data[0] == DataType && data[1] < _inbox.Length)
                _delayed.Enqueue((id, data.ToArray(), _nowMs + delayMs));
        }
    }

    private void SayHello()
    {
        _helloMs = _nowMs;
        byte[] data = [HelloType, .. new Hello(Code, version, _joinedAt, _isPlaying).Write()];
        for (var i = 0; i < Ports; i++)
        {
            if (FirstPort + i != (int)LocalId)
                SendTo(i, data);
        }
    }

    private void SendTo(int index, byte[] data)
    {
        try
        {
            _socket?.SendTo(data, Addresses[index]);
        }
        catch (SocketException)
        {
            // Like a message that got lost.
        }
    }

    /// <summary>What a copy says about itself.</summary>
    private sealed record Hello(string Code, string Version, long JoinedAt, bool IsPlaying)
    {
        public byte[] Write() => Encoding.UTF8.GetBytes($"{Code}|{Version}|{JoinedAt}|{(IsPlaying ? 1 : 0)}");

        public static bool TryRead(ReadOnlySpan<byte> data, [MaybeNullWhen(false)] out Hello hello)
        {
            hello = null;
            var parts = Encoding.UTF8.GetString(data).Split('|');
            if (parts.Length != 4 || !long.TryParse(parts[2], out var joinedAt))
                return false;

            hello = new Hello(parts[0], parts[1], joinedAt, parts[3] == "1");
            return true;
        }
    }
}
