using System.Diagnostics.CodeAnalysis;
using Bts.Rollback;

namespace Bts.Lobby;

/// <summary>Carries the packets of a match between lobby members.</summary>
/// <param name="playerIds">Who plays, in the order of the players.</param>
public sealed class MatchTransport(ILobbyService service, ulong[] playerIds) : ITransport
{
    public void Send(int peer, ReadOnlySpan<byte> data, bool reliable) =>
        service.Send(playerIds[peer], Channel.Match, data, reliable);

    public bool TryReceive(out int peer, [MaybeNullWhen(false)] out byte[] data)
    {
        while (service.TryReceive(Channel.Match, out var member, out data))
        {
            peer = Array.IndexOf(playerIds, member);
            if (peer >= 0 && member != service.LocalId)
                return true;
        }

        peer = -1;
        return false;
    }
}
