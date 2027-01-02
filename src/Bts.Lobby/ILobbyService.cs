using System.Diagnostics.CodeAnalysis;

namespace Bts.Lobby;

public enum LobbyStatus
{
    /// <summary>In no lobby. <see cref="ILobbyService.Error"/> says why, if something went wrong.</summary>
    Closed,
    Opening,
    Open,
}

public enum LobbyError
{
    None,

    /// <summary>The service itself cannot be used, for example because Steam is not running.</summary>
    Unavailable,

    /// <summary>The service runs, but does not answer or is not online.</summary>
    Offline,
    NotFound,
    Full,
    WrongVersion,

    /// <summary>Those in the lobby are in a match right now.</summary>
    Playing,

    /// <summary>The connection to the lobby broke.</summary>
    Lost,

    /// <summary>The part of the game that talks to the service did not start.</summary>
    Broken,
}

/// <summary>Messages of one kind never get in the way of the other.</summary>
public enum Channel
{
    Match,
    Lobby,
}

/// <param name="PingMs">The time there and back, or null while it is unknown.</param>
public readonly record struct ConnectionQuality(int? PingMs, bool IsRelayed);

/// <summary>Brings players together by a code, and carries bytes between them. Everyone has an ID.</summary>
public interface ILobbyService : IDisposable
{
    LobbyStatus Status { get; }

    /// <summary>Why the last lobby did not open or was lost.</summary>
    LobbyError Error { get; }

    ulong LocalId { get; }

    /// <summary>What others type to join, or nothing while no lobby is open.</summary>
    string Code { get; }

    /// <summary>Everyone in the lobby, including this player.</summary>
    IReadOnlyList<ulong> Members { get; }

    /// <summary>The host. If they leave, someone else becomes it.</summary>
    ulong Owner { get; }

    string NameOf(ulong member);

    ConnectionQuality ConnectionTo(ulong member);

    void Host();

    /// <param name="code">As <see cref="JoinCode.TryNormalize"/> returns it.</param>
    void Join(string code);

    void Leave();

    /// <summary>Lets new players in, or not. Only for the owner.</summary>
    void SetPlaying(bool isPlaying);

    /// <summary>Call this once per tick, before reading messages.</summary>
    void Update(long nowMs);

    /// <summary>Sends a copy of the data. Does nothing if the recipient is not in the lobby.</summary>
    void Send(ulong member, Channel channel, ReadOnlySpan<byte> data, bool reliable);

    /// <summary>Takes the next message, which is always from a current member.</summary>
    bool TryReceive(Channel channel, out ulong member, [MaybeNullWhen(false)] out byte[] data);
}
