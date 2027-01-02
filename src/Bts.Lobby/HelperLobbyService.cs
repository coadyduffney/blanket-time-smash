using System.Diagnostics.CodeAnalysis;

namespace Bts.Lobby;

/// <summary>The program at the other end of the link.</summary>
public interface IHelperProcess
{
    bool HasExited { get; }

    /// <summary>Ends it, whatever it is doing.</summary>
    void Stop();
}

/// <summary>
/// A lobby service that really runs in another program, the helper, which is started when it is first needed. To the
/// game it looks like any other service.
/// </summary>
/// <param name="start">Starts the helper, which connects to the link with this name. Null if that fails.</param>
public sealed class HelperLobbyService(Func<string, IHelperProcess?> start) : ILobbyService
{
    /// <summary>How long the helper may take to start and answer.</summary>
    internal const int AnswerMs = 20000;

    private const int GoodbyeMs = 1500;

    private readonly Queue<(ulong From, byte[] Data)>[] _inbox = [new(), new()];

    /// <summary>Also of those who left, whom the results of a match still show.</summary>
    private readonly Dictionary<ulong, string> _names = [];
    private readonly Dictionary<ulong, ConnectionQuality> _qualities = [];

    private HelperLink? _link;
    private IHelperProcess? _helper;
    private ulong[] _members = [];

    /// <summary>Counts what was asked for. News from before the last of it is out of date.</summary>
    private int _asked;
    private int _answered;
    private long? _askedMs;

    public LobbyStatus Status { get; private set; }
    public LobbyError Error { get; private set; }
    public ulong LocalId { get; private set; }
    public string Code { get; private set; } = "";
    public IReadOnlyList<ulong> Members => _members;
    public ulong Owner { get; private set; }

    public string NameOf(ulong member) => _names.GetValueOrDefault(member, "Player");

    public ConnectionQuality ConnectionTo(ulong member) => _qualities.GetValueOrDefault(member);

    public void Host() => Ask(HelperMessage.Host, _ => { });

    public void Join(string code) => Ask(HelperMessage.Join, writer => writer.Write(code));

    public void Leave()
    {
        if (Status != LobbyStatus.Closed)
            _link?.Send(HelperWriter.Write(HelperMessage.Leave, writer => writer.Write(++_asked)));
        Close(LobbyError.None);
    }

    public void SetPlaying(bool isPlaying) =>
        _link?.Send(HelperWriter.Write(HelperMessage.SetPlaying, writer => writer.Write(isPlaying)));

    public void Update(long nowMs)
    {
        if (_link is null)
            return;

        var isGone = _link.IsClosed || _helper!.HasExited; // Asked first, so that its last words still count.
        while (_link.TryTake(out var message))
            Hear(message);
        if (isGone)
        {
            StopHelper();
            if (Status != LobbyStatus.Closed)
                Close(Status == LobbyStatus.Open ? LobbyError.Lost : LobbyError.Broken);
            return;
        }

        if (_answered == _asked)
            return;

        _askedMs ??= nowMs;
        if (Status == LobbyStatus.Opening && nowMs - _askedMs > AnswerMs)
        {
            StopHelper();
            Close(LobbyError.Broken);
        }
    }

    public void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable)
    {
        if (member == LocalId || !_members.Contains(member))
            return;

        var copy = data.ToArray();
        _link?.Send(HelperWriter.Write(HelperMessage.Send, writer =>
        {
            writer.Write(member);
            writer.Write((byte)channel);
            writer.Write(reliable);
            writer.Write(copy);
        }));
    }

    public bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data)
    {
        while (_inbox[(int)channel].TryDequeue(out var message))
        {
            (member, data) = message;
            if (_members.Contains(member))
                return true;
        }

        (member, data) = (0, null);
        return false;
    }

    /// <summary>Waits a moment for the helper, so that what was sent last gets out.</summary>
    public void Dispose()
    {
        if (_link is not null)
        {
            _link.Send(HelperWriter.Write(HelperMessage.Goodbye));
            SpinWait.SpinUntil(() => _helper!.HasExited, GoodbyeMs);
            StopHelper();
        }

        Close(LobbyError.None);
    }

    private void Ask(HelperMessage what, Action<BinaryWriter> write)
    {
        Leave();
        if (_link is not null && (_link.IsClosed || _helper!.HasExited))
            StopHelper();
        if (_link is null && !TryStartHelper())
        {
            Close(LobbyError.Broken);
            return;
        }

        _asked++;
        _askedMs = null; // The time of the last update may be long ago.
        _link!.Send(HelperWriter.Write(what, writer =>
        {
            writer.Write(_asked);
            write(writer);
        }));
        Status = LobbyStatus.Opening;
    }

    private bool TryStartHelper()
    {
        var name = HelperLink.NewName();
        _link = HelperLink.Listen(name);
        _helper = start(name);
        if (_helper is not null)
            return true;

        StopHelper();
        return false;
    }

    private void StopHelper()
    {
        _link?.Abort();
        if (_helper is { HasExited: false })
            _helper.Stop();
        (_link, _helper) = (null, null);
    }

    private void Hear(byte[] message)
    {
        using var reader = HelperWriter.Open(message, out var type);
        if (type == HelperMessage.State)
        {
            var state = HelperState.Read(reader);
            _answered = state.Answers;
            if (_answered == _asked)
                Show(state);
        }
        else if (type == HelperMessage.Received && _answered == _asked)
        {
            var (from, channel) = (reader.ReadUInt64(), reader.ReadByte());
            _inbox[channel].Enqueue((from, reader.ReadRest()));
        }
    }

    private void Show(HelperState state)
    {
        LocalId = state.LocalId;
        if (state.Status != LobbyStatus.Open)
        {
            Close(state.Error);
            Status = state.Status;
            return;
        }

        (Status, Error, Code, Owner) = (state.Status, state.Error, state.Code, state.Owner);
        _members = [.. state.Members.Select(member => member.Id)];
        _qualities.Clear();
        foreach (var member in state.Members)
            (_names[member.Id], _qualities[member.Id]) = (member.Name, member.Quality);
    }

    private void Close(LobbyError error)
    {
        foreach (var inbox in _inbox)
            inbox.Clear();
        _members = [];
        _qualities.Clear();
        Owner = 0;
        Code = "";
        Status = LobbyStatus.Closed;
        Error = error;
    }
}
