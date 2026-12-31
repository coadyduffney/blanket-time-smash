using System.Buffers.Binary;
using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

public class PacketTests
{
    // Byte offsets in a written InputPacket.
    private const int SenderTickAt = 5, AckTickAt = 9, ChecksumTickAt = 15, FirstTickAt = 27, CountAt = 31, InputsAt = 32;

    // Byte offsets in a written drop packet.
    private const int TargetAt = 5, DropTickAt = 6;

    private static InputPacket Input(params InputFrame[] inputs) =>
        new(0xDEADBEEF, 1234, 1200, -3, 2, 1180, 0x0123456789ABCDEF, 1230, inputs);

    private static InputFrame[] Frames(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new InputFrame((sbyte)(i - 30), (sbyte)(30 - i), (Buttons)(i % 4)))
            .ToArray();

    private static object[] Samples() => new object[]
    {
        Input(),
        Input(new InputFrame(-100, 100, Buttons.Jump | Buttons.Attack), InputFrame.Neutral),
        Input(Frames(64)),
        new InputPacket(0, 0, -1, sbyte.MinValue, byte.MaxValue, -1, ulong.MaxValue, 0, Frames(1)),
        new DropRequest(1, 0),
        new DropPrepare(uint.MaxValue, 7),
        new DropAck(2, 3, -1),
        new DropAck(2, 3, int.MaxValue),
        new DropCommit(3, 4, 0),
        new Leave(4),
    };

    private static void AssertSame(object expected, object actual)
    {
        if (expected is InputPacket e)
        {
            var a = Assert.IsType<InputPacket>(actual);
            Assert.Equal(e.Inputs, a.Inputs);
            Assert.Equal(e, a with { Inputs = e.Inputs });
        }
        else
        {
            Assert.Equal(expected, actual);
        }
    }

    private static byte[] Patch(byte[] data, int at, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), value);
        return data;
    }

    [Fact]
    public void EveryPacketTypeRoundTrips()
    {
        foreach (var sample in Samples())
        {
            Assert.True(Packets.TryRead(Packets.Write(sample), out var read), sample.ToString());
            AssertSame(sample, read);
        }
    }

    [Fact]
    public void WritesATypeByteThenLittleEndianFields()
    {
        var data = Packets.Write(new DropCommit(0x04030201, 5, 0x0A090807));

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 7, 8, 9, 10 }, data[1..]);
    }

    [Fact]
    public void RejectsTruncatedPackets()
    {
        foreach (var sample in Samples())
        {
            var data = Packets.Write(sample);
            for (var length = 0; length < data.Length; length++)
                Assert.False(Packets.TryRead(data.AsSpan(0, length), out _), $"{sample} cut to {length}");
        }
    }

    [Fact]
    public void RejectsTrailingBytes()
    {
        foreach (var sample in Samples())
        {
            var data = Packets.Write(sample);
            Assert.False(Packets.TryRead(data.Append((byte)0).ToArray(), out _), sample.ToString());
        }
    }

    [Fact]
    public void RandomBytesNeverThrow()
    {
        var random = new Random(12345);
        var types = Samples().Select(s => Packets.Write(s)[0]).Distinct().ToArray();
        for (var i = 0; i < 100_000; i++)
        {
            var data = new byte[random.Next(301)];
            random.NextBytes(data);
            // Half get a real type byte, so that field parsing is reached too.
            if (data.Length > 0 && i % 2 == 0)
                data[0] = types[random.Next(types.Length)];

            if (Packets.TryRead(data, out var packet))
                Assert.Equal(data, Packets.Write(packet));
        }
    }

    [Fact]
    public void RejectsUnknownTypeBytes()
    {
        var data = Packets.Write(new Leave(1));
        foreach (var type in new byte[] { 0, 7, 255 })
        {
            data[0] = type;
            Assert.False(Packets.TryRead(data, out _));
        }
    }

    [Theory]
    [InlineData(101, 0, 0)]
    [InlineData(-101, 0, 0)]
    [InlineData(0, 101, 0)]
    [InlineData(0, -101, 0)]
    [InlineData(0, -128, 0)]
    [InlineData(0, 0, (int)Buttons.Gone)]
    [InlineData(0, 0, (int)(Buttons.Jump | Buttons.Gone))]
    [InlineData(0, 0, 4)]
    public void RejectsInputsNoPlayerCanMake(int x, int y, int buttons)
    {
        var frame = new InputFrame((sbyte)x, (sbyte)y, (Buttons)buttons);
        Assert.Throws<ArgumentException>(() => Packets.Write(Input(InputFrame.Neutral, frame)));

        var data = Packets.Write(Input(InputFrame.Neutral, InputFrame.Neutral));
        var at = InputsAt + 4; // the second input
        data[at] = (byte)x;
        data[at + 1] = (byte)y;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at + 2), (ushort)buttons);
        Assert.False(Packets.TryRead(data, out _));
    }

    [Fact]
    public void RejectsMoreThan64Inputs()
    {
        Assert.Throws<ArgumentException>(() => Packets.Write(Input(Frames(65))));

        var data = Packets.Write(Input(Frames(64))).Concat(new byte[4]).ToArray();
        data[CountAt] = 65;
        Assert.False(Packets.TryRead(data, out _));
    }

    [Theory]
    [InlineData(SenderTickAt, -1)]
    [InlineData(AckTickAt, -2)]
    [InlineData(ChecksumTickAt, -2)]
    [InlineData(FirstTickAt, -1)]
    [InlineData(FirstTickAt, int.MaxValue)]
    public void RejectsBadTicksInInputPackets(int at, int value)
    {
        var good = Input(Frames(1));
        var bad = at switch
        {
            SenderTickAt => good with { SenderTick = value },
            AckTickAt => good with { AckTick = value },
            ChecksumTickAt => good with { ChecksumTick = value },
            _ => good with { FirstTick = value },
        };

        Assert.Throws<ArgumentException>(() => Packets.Write(bad));
        Assert.False(Packets.TryRead(Patch(Packets.Write(good), at, value), out _));
    }

    [Fact]
    public void AcceptsTheLargestFirstTickThatCannotOverflow()
    {
        var packet = Input(Frames(2)) with { FirstTick = int.MaxValue - 2 };

        Assert.True(Packets.TryRead(Packets.Write(packet), out var read));
        AssertSame(packet, read);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(255)]
    public void RejectsBadDropTargets(int target)
    {
        var bad = (byte)target;
        foreach (var packet in new object[]
                 {
                     new DropRequest(1, bad), new DropPrepare(1, bad), new DropAck(1, bad, 0), new DropCommit(1, bad, 0),
                 })
            Assert.Throws<ArgumentException>(() => Packets.Write(packet));

        foreach (var packet in new object[]
                 {
                     new DropRequest(1, 0), new DropPrepare(1, 0), new DropAck(1, 0, 0), new DropCommit(1, 0, 0),
                 })
        {
            var data = Packets.Write(packet);
            data[TargetAt] = bad;
            Assert.False(Packets.TryRead(data, out _), packet.ToString());
        }
    }

    [Fact]
    public void RejectsBadDropTicks()
    {
        Assert.Throws<ArgumentException>(() => Packets.Write(new DropAck(1, 0, -2)));
        Assert.Throws<ArgumentException>(() => Packets.Write(new DropCommit(1, 0, -1)));
        Assert.False(Packets.TryRead(Patch(Packets.Write(new DropAck(1, 0, 0)), DropTickAt, -2), out _));
        Assert.False(Packets.TryRead(Patch(Packets.Write(new DropCommit(1, 0, 0)), DropTickAt, -1), out _));
    }

    [Fact]
    public void WriteRejectsThingsThatAreNotPackets()
    {
        Assert.Throws<ArgumentException>(() => Packets.Write("hello"));
        Assert.Throws<ArgumentException>(() => Packets.Write(Input() with { Inputs = null! }));
    }
}
