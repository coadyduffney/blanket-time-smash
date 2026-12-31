using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Bts.Sim;

namespace Bts.Rollback;

/// <summary>What every packet carries. Packets from another match are ignored.</summary>
public abstract record Packet(uint MatchId);

/// <summary>A player's inputs from <paramref name="FirstTick"/> on, one per tick.</summary>
/// <param name="AckTick">The last unbroken tick received from the recipient, or -1.</param>
/// <param name="ChecksumTick">The tick <paramref name="Checksum"/> belongs to, or -1 for none.</param>
public record InputPacket(
    uint MatchId,
    int SenderTick,
    int AckTick,
    sbyte TickAdvantage,
    byte DropEpoch,
    int ChecksumTick,
    ulong Checksum,
    int FirstTick,
    InputFrame[] Inputs) : Packet(MatchId);

public record DropRequest(uint MatchId, byte Target) : Packet(MatchId);

public record DropPrepare(uint MatchId, byte Target) : Packet(MatchId);

/// <param name="LastTick">The last tick of the target's input the sender has, or -1.</param>
public record DropAck(uint MatchId, byte Target, int LastTick) : Packet(MatchId);

public record DropCommit(uint MatchId, byte Target, int DropTick) : Packet(MatchId);

public record Leave(uint MatchId) : Packet(MatchId);

/// <summary>
/// The wire format: one type byte, then the record's fields in order, little-endian. An input list is a
/// count byte followed by StickX, StickY and a 16-bit Buttons for each input.
/// </summary>
public static class Packets
{
    /// <summary>The most inputs one packet can carry.</summary>
    internal const int MaxInputs = 64;

    private const byte InputType = 1;
    private const byte DropRequestType = 2;
    private const byte DropPrepareType = 3;
    private const byte DropAckType = 4;
    private const byte DropCommitType = 5;
    private const byte LeaveType = 6;

    private const int InputHeaderSize = 32;
    private const int InputSize = 4;
    private const int MaxPlayers = 8;
    private const int MaxStick = 100;
    private const Buttons SendableButtons = Buttons.Jump | Buttons.Attack;

    public static byte[] Write(object packet)
    {
        if (!IsValid(packet))
            throw new ArgumentException($"Not a sendable packet: {packet}", nameof(packet));

        return packet switch
        {
            InputPacket p => WriteInput(p),
            DropRequest p => WriteHeader(DropRequestType, 6, p.MatchId, p.Target),
            DropPrepare p => WriteHeader(DropPrepareType, 6, p.MatchId, p.Target),
            DropAck p => WriteDropTick(DropAckType, p.MatchId, p.Target, p.LastTick),
            DropCommit p => WriteDropTick(DropCommitType, p.MatchId, p.Target, p.DropTick),
            Leave p => WriteHeader(LeaveType, 5, p.MatchId),
            _ => throw new ArgumentException($"Unknown packet type: {packet}", nameof(packet)),
        };
    }

    /// <summary>Reads a packet from the network. Returns false for anything <see cref="Write"/> cannot produce.</summary>
    public static bool TryRead(ReadOnlySpan<byte> data, [MaybeNullWhen(false)] out object packet)
    {
        packet = Parse(data);
        if (packet is not null && IsValid(packet))
            return true;

        packet = null;
        return false;
    }

    private static bool IsValid(object packet) => packet switch
    {
        InputPacket p => p.SenderTick >= 0 && p.AckTick >= -1 && p.ChecksumTick >= -1 && p.FirstTick >= 0
            && p.Inputs is { Length: <= MaxInputs }
            && p.FirstTick <= int.MaxValue - p.Inputs.Length
            && Array.TrueForAll(p.Inputs, IsValidInput),
        DropRequest p => p.Target < MaxPlayers,
        DropPrepare p => p.Target < MaxPlayers,
        DropAck p => p.Target < MaxPlayers && p.LastTick >= -1,
        DropCommit p => p.Target < MaxPlayers && p.DropTick >= 0,
        Leave => true,
        _ => false,
    };

    private static bool IsValidInput(InputFrame input) =>
        input.StickX is >= -MaxStick and <= MaxStick
        && input.StickY is >= -MaxStick and <= MaxStick
        && (input.Buttons & ~SendableButtons) == 0;

    /// <summary>Decodes the fields without judging their values. Null if the type or length is wrong.</summary>
    private static object? Parse(ReadOnlySpan<byte> data)
    {
        // Every packet starts with a type byte and a match ID.
        if (data.Length < 5)
            return null;

        var matchId = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
        return (data[0], data.Length) switch
        {
            (InputType, >= InputHeaderSize) => ParseInput(matchId, data),
            (DropRequestType, 6) => new DropRequest(matchId, data[5]),
            (DropPrepareType, 6) => new DropPrepare(matchId, data[5]),
            (DropAckType, 10) => new DropAck(matchId, data[5], ReadInt(data, 6)),
            (DropCommitType, 10) => new DropCommit(matchId, data[5], ReadInt(data, 6)),
            (LeaveType, 5) => new Leave(matchId),
            _ => null,
        };
    }

    private static InputPacket? ParseInput(uint matchId, ReadOnlySpan<byte> data)
    {
        var count = data[31];
        if (count > MaxInputs || data.Length != InputHeaderSize + count * InputSize)
            return null;

        var inputs = new InputFrame[count];
        for (var i = 0; i < count; i++)
        {
            var input = data[(InputHeaderSize + i * InputSize)..];
            inputs[i] = new InputFrame(
                (sbyte)input[0], (sbyte)input[1], (Buttons)BinaryPrimitives.ReadUInt16LittleEndian(input[2..]));
        }

        return new InputPacket(
            matchId,
            SenderTick: ReadInt(data, 5),
            AckTick: ReadInt(data, 9),
            TickAdvantage: (sbyte)data[13],
            DropEpoch: data[14],
            ChecksumTick: ReadInt(data, 15),
            Checksum: BinaryPrimitives.ReadUInt64LittleEndian(data[19..]),
            FirstTick: ReadInt(data, 27),
            inputs);
    }

    private static byte[] WriteInput(InputPacket p)
    {
        var data = WriteHeader(InputType, InputHeaderSize + p.Inputs.Length * InputSize, p.MatchId);
        WriteInt(data, 5, p.SenderTick);
        WriteInt(data, 9, p.AckTick);
        data[13] = (byte)p.TickAdvantage;
        data[14] = p.DropEpoch;
        WriteInt(data, 15, p.ChecksumTick);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(19), p.Checksum);
        WriteInt(data, 27, p.FirstTick);
        data[31] = (byte)p.Inputs.Length;
        for (var i = 0; i < p.Inputs.Length; i++)
        {
            var input = data.AsSpan(InputHeaderSize + i * InputSize);
            input[0] = (byte)p.Inputs[i].StickX;
            input[1] = (byte)p.Inputs[i].StickY;
            BinaryPrimitives.WriteUInt16LittleEndian(input[2..], (ushort)p.Inputs[i].Buttons);
        }

        return data;
    }

    private static byte[] WriteHeader(byte type, int size, uint matchId)
    {
        var data = new byte[size];
        data[0] = type;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(1), matchId);
        return data;
    }

    private static byte[] WriteHeader(byte type, int size, uint matchId, byte target)
    {
        var data = WriteHeader(type, size, matchId);
        data[5] = target;
        return data;
    }

    private static byte[] WriteDropTick(byte type, uint matchId, byte target, int tick)
    {
        var data = WriteHeader(type, 10, matchId, target);
        WriteInt(data, 6, tick);
        return data;
    }

    private static int ReadInt(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data[at..]);

    private static void WriteInt(byte[] data, int at, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), value);
}
