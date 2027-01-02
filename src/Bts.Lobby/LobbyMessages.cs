using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Bts.Sim;

namespace Bts.Lobby;

public enum Presence : byte
{
    Choosing,
    Ready,

    /// <summary>Still in a match, or looking at its results.</summary>
    Playing,
}

/// <summary>A player in the lobby.</summary>
/// <param name="Revision">Counts the player's changes, so that they can tell which one this answers.</param>
public readonly record struct LobbySeat(ulong Id, FighterKind Kind, byte Color, Presence Presence, byte Revision);

/// <summary>A player in a match.</summary>
public readonly record struct MatchSeat(ulong Id, FighterKind Kind, byte Color);

/// <summary>What a player wants. Sent to the host.</summary>
public sealed record ChoiceMessage(FighterKind Kind, byte Color, Presence Presence, byte Revision)
{
    private const byte Type = 1;
    private const int Size = 5;

    public byte[] Write() => [Type, (byte)Kind, Color, (byte)Presence, Revision];

    public static bool TryRead(ReadOnlySpan<byte> data, [MaybeNullWhen(false)] out ChoiceMessage message)
    {
        message = null;
        if (data.Length != Size || data[0] != Type || !Wire.IsValid(data[1], data[2], data[3]))
            return false;

        message = new ChoiceMessage((FighterKind)data[1], data[2], (Presence)data[3], data[4]);
        return true;
    }
}

/// <summary>How the lobby is. Sent by the host.</summary>
/// <param name="Rules">Null for the normal rules, which depend on how many play.</param>
public sealed record StateMessage(MatchRules? Rules, StageId Stage, LobbySeat[] Seats)
{
    private const byte Type = 2;
    private const int HeaderSize = 5;
    private const int SeatSize = 12;

    public byte[] Write()
    {
        var data = new byte[HeaderSize + Seats.Length * SeatSize];
        data[0] = Type;
        Wire.WriteRules(data.AsSpan(1), Rules);
        data[3] = (byte)Stage;
        data[4] = (byte)Seats.Length;
        for (var i = 0; i < Seats.Length; i++)
        {
            var seat = data.AsSpan(HeaderSize + i * SeatSize);
            BinaryPrimitives.WriteUInt64LittleEndian(seat, Seats[i].Id);
            seat[8] = (byte)Seats[i].Kind;
            seat[9] = Seats[i].Color;
            seat[10] = (byte)Seats[i].Presence;
            seat[11] = Seats[i].Revision;
        }

        return data;
    }

    public static bool TryRead(ReadOnlySpan<byte> data, [MaybeNullWhen(false)] out StateMessage message)
    {
        message = null;
        if (data.Length < HeaderSize || data[0] != Type || !Wire.TryReadRules(data[1..], out var rules))
            return false;
        if (!Enum.IsDefined((StageId)data[3]))
            return false;
        if (data[4] > BoxRules.MaxPlayers || data.Length != HeaderSize + data[4] * SeatSize)
            return false;

        var seats = new LobbySeat[data[4]];
        for (var i = 0; i < seats.Length; i++)
        {
            var seat = data[(HeaderSize + i * SeatSize)..];
            if (!Wire.IsValid(seat[8], seat[9], seat[10]))
                return false;
            seats[i] = new LobbySeat(
                BinaryPrimitives.ReadUInt64LittleEndian(seat), (FighterKind)seat[8], seat[9], (Presence)seat[10], seat[11]);
        }

        if (seats.DistinctBy(seat => seat.Id).Count() != seats.Length)
            return false;

        message = new StateMessage(rules, (StageId)data[3], seats);
        return true;
    }
}

/// <summary>Starts a match. Sent by the host.</summary>
/// <param name="Seats">Who plays, in the order of the players.</param>
public sealed record StartMessage(uint MatchId, uint Seed, MatchRules Rules, StageId Stage, MatchSeat[] Seats)
{
    private const byte Type = 3;
    private const int HeaderSize = 13;
    private const int SeatSize = 10;

    public byte[] Write()
    {
        var data = new byte[HeaderSize + Seats.Length * SeatSize];
        data[0] = Type;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(1), MatchId);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(5), Seed);
        Wire.WriteRules(data.AsSpan(9), Rules);
        data[11] = (byte)Stage;
        data[12] = (byte)Seats.Length;
        for (var i = 0; i < Seats.Length; i++)
        {
            var seat = data.AsSpan(HeaderSize + i * SeatSize);
            BinaryPrimitives.WriteUInt64LittleEndian(seat, Seats[i].Id);
            seat[8] = (byte)Seats[i].Kind;
            seat[9] = Seats[i].Color;
        }

        return data;
    }

    public static bool TryRead(ReadOnlySpan<byte> data, [MaybeNullWhen(false)] out StartMessage message)
    {
        message = null;
        if (data.Length < HeaderSize || data[0] != Type)
            return false;
        if (!Wire.TryReadRules(data[9..], out var rules) || rules is null)
            return false;
        if (!Enum.IsDefined((StageId)data[11]))
            return false;
        if (data[12] is < LobbyRoom.MinPlayers or > BoxRules.MaxPlayers
            || data.Length != HeaderSize + data[12] * SeatSize)
        {
            return false;
        }

        var seats = new MatchSeat[data[12]];
        for (var i = 0; i < seats.Length; i++)
        {
            var seat = data[(HeaderSize + i * SeatSize)..];
            if (!Wire.IsValid(seat[8], seat[9], presence: 0))
                return false;
            seats[i] = new MatchSeat(BinaryPrimitives.ReadUInt64LittleEndian(seat), (FighterKind)seat[8], seat[9]);
        }

        if (seats.DistinctBy(seat => seat.Id).Count() != seats.Length)
            return false;

        message = new StartMessage(
            BinaryPrimitives.ReadUInt32LittleEndian(data[1..]), BinaryPrimitives.ReadUInt32LittleEndian(data[5..]),
            rules.Value, (StageId)data[11], seats);
        return true;
    }
}

internal static class Wire
{
    private const int TicksPerMinute = 60 * 60;

    public static bool IsValid(byte kind, byte color, byte presence) =>
        Enum.IsDefined((FighterKind)kind) && color < LobbyRoom.Colors && Enum.IsDefined((Presence)presence);

    /// <summary>Writes the lives and the minutes, or zeros for the normal rules.</summary>
    public static void WriteRules(Span<byte> data, MatchRules? rules)
    {
        data[0] = (byte)(rules?.Lives ?? 0);
        data[1] = (byte)(rules?.Ticks / TicksPerMinute ?? 0);
    }

    public static bool TryReadRules(ReadOnlySpan<byte> data, out MatchRules? rules)
    {
        rules = null;
        if (data[0] == 0 && data[1] == 0)
            return true;
        if (data[0] is 0 or > LobbyRoom.MaxLives || data[1] is 0 or > LobbyRoom.MaxMinutes)
            return false;

        rules = ToRules(data[0], data[1]);
        return true;
    }

    public static MatchRules ToRules(int lives, int minutes) => new(lives, minutes * TicksPerMinute, MatchRules.StartCountdown);

    public static int MinutesOf(MatchRules rules) => rules.Ticks / TicksPerMinute;
}
