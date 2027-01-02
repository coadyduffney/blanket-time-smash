namespace Bts.Lobby;

/// <summary>What the game tells its helper, and the other way round. Both are always the same version.</summary>
internal enum HelperMessage : byte
{
    // From the game. The first three have a number, which the next state repeats.
    Host,
    Join,
    Leave,
    SetPlaying,
    Send,
    Goodbye,

    // From the helper.
    State,
    Received,
}

internal readonly record struct HelperMember(ulong Id, string Name, ConnectionQuality Quality);

/// <summary>How the lobby is now.</summary>
/// <param name="Answers">The number of the last thing that was asked for.</param>
internal sealed record HelperState(
    int Answers, LobbyStatus Status, LobbyError Error, ulong LocalId, string Code, ulong Owner, HelperMember[] Members)
{
    public byte[] Write() => HelperWriter.Write(HelperMessage.State, writer =>
    {
        writer.Write(Answers);
        writer.Write((byte)Status);
        writer.Write((byte)Error);
        writer.Write(LocalId);
        writer.Write(Code);
        writer.Write(Owner);
        writer.Write((byte)Members.Length);
        foreach (var member in Members)
        {
            writer.Write(member.Id);
            writer.Write(member.Name);
            writer.Write(member.Quality.PingMs ?? -1);
            writer.Write(member.Quality.IsRelayed);
        }
    });

    public static HelperState Read(BinaryReader reader)
    {
        var state = new HelperState(
            reader.ReadInt32(), (LobbyStatus)reader.ReadByte(), (LobbyError)reader.ReadByte(), reader.ReadUInt64(),
            reader.ReadString(), reader.ReadUInt64(), new HelperMember[reader.ReadByte()]);
        for (var i = 0; i < state.Members.Length; i++)
        {
            var (id, name, ping) = (reader.ReadUInt64(), reader.ReadString(), reader.ReadInt32());
            state.Members[i] = new HelperMember(
                id, name, new ConnectionQuality(ping < 0 ? null : ping, reader.ReadBoolean()));
        }

        return state;
    }
}

internal static class HelperWriter
{
    public static byte[] Write(HelperMessage type, Action<BinaryWriter>? write = null)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)type);
        write?.Invoke(writer);
        return stream.ToArray();
    }

    public static BinaryReader Open(byte[] message, out HelperMessage type)
    {
        var reader = new BinaryReader(new MemoryStream(message));
        type = (HelperMessage)reader.ReadByte();
        return reader;
    }

    public static byte[] ReadRest(this BinaryReader reader) =>
        reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position));
}
