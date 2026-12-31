using System.Diagnostics.CodeAnalysis;

namespace Bts.Rollback;

/// <summary>Moves bytes between peers. A peer is identified by its player index.</summary>
public interface ITransport
{
    /// <summary>Sends a copy of the data. Unreliable messages may be lost or arrive out of order.</summary>
    void Send(int peer, ReadOnlySpan<byte> data, bool reliable);

    /// <summary>Takes the next message that has arrived, if any, and says who sent it.</summary>
    bool TryReceive(out int peer, [MaybeNullWhen(false)] out byte[] data);
}
