using Bts.Rollback;

namespace Bts.Rollback.Tests;

public class LoopbackTests
{
    /// <summary>Takes every delivery that is due, as (sender, first byte) pairs.</summary>
    private static List<(int From, byte Value)> Drain(ITransport transport)
    {
        var received = new List<(int, byte)>();
        while (transport.TryReceive(out var from, out var data))
            received.Add((from, data[0]));
        return received;
    }

    [Fact]
    public void DeliversAfterDelay()
    {
        var network = new LoopbackNetwork(2, seed: 1) { OneWayMs = 50 };
        network.For(0).Send(1, new byte[] { 7, 8 }, reliable: false);

        network.Advance(49);
        Assert.False(network.For(1).TryReceive(out _, out _));

        network.Advance(1);
        Assert.Equal(50, network.NowMs);
        Assert.True(network.For(1).TryReceive(out var from, out var data));
        Assert.Equal(0, from);
        Assert.Equal(new byte[] { 7, 8 }, data);
        Assert.False(network.For(1).TryReceive(out _, out _));
    }

    [Fact]
    public void LosesOnlyUnreliablePackets()
    {
        var network = new LoopbackNetwork(2, seed: 1) { LossPercent = 100 };
        network.For(0).Send(1, new byte[] { 1 }, reliable: false);
        network.For(0).Send(1, new byte[] { 2 }, reliable: true);

        Assert.Equal(new[] { (0, (byte)2) }, Drain(network.For(1)));
    }

    [Fact]
    public void SameSeedSameDelivery()
    {
        static List<(long At, int To, int From, int Id)> Run(int seed)
        {
            var network = new LoopbackNetwork(3, seed) { OneWayMs = 20, JitterMs = 30, LossPercent = 20 };
            var log = new List<(long, int, int, int)>();
            for (var i = 0; i < 1100; i++)
            {
                if (i < 1000)
                {
                    var data = new[] { (byte)i, (byte)(i >> 8) };
                    network.For(i % 3).Send((i + 1) % 3, data, reliable: i % 7 == 0);
                }
                network.Advance(1);
                for (var peer = 0; peer < 3; peer++)
                    while (network.For(peer).TryReceive(out var from, out var data))
                        log.Add((network.NowMs, peer, from, data[0] | (data[1] << 8)));
            }
            return log;
        }

        var first = Run(5);
        Assert.InRange(first.Count, 700, 950); // some lost, most delivered
        Assert.Equal(first, Run(5));
        Assert.NotEqual(first, Run(6));
    }

    [Fact]
    public void CutPeerSendsAndReceivesNothing()
    {
        var network = new LoopbackNetwork(3, seed: 1) { OneWayMs = 10 };
        // Already in flight when the peer is cut.
        network.For(1).Send(0, new byte[] { 1 }, reliable: true);
        network.For(0).Send(1, new byte[] { 2 }, reliable: false);

        network.Cut(1);
        network.For(1).Send(2, new byte[] { 3 }, reliable: true);
        network.For(2).Send(1, new byte[] { 4 }, reliable: true);
        network.For(2).Send(0, new byte[] { 5 }, reliable: false);
        network.Advance(10);

        Assert.Equal(new[] { (2, (byte)5) }, Drain(network.For(0)));
        Assert.Empty(Drain(network.For(1)));
        Assert.Empty(Drain(network.For(2)));
    }

    [Fact]
    public void CutLinkDropsOnlyThatPairInBothDirections()
    {
        var network = new LoopbackNetwork(3, seed: 1) { OneWayMs = 10 };
        network.For(0).Send(1, new byte[] { 1 }, reliable: true);
        network.CutLink(0, 1);
        network.For(1).Send(0, new byte[] { 2 }, reliable: true);
        network.For(0).Send(2, new byte[] { 3 }, reliable: true);
        network.For(2).Send(1, new byte[] { 4 }, reliable: true);
        network.Advance(10);

        Assert.Empty(Drain(network.For(0)));
        Assert.Equal(new[] { (2, (byte)4) }, Drain(network.For(1)));
        Assert.Equal(new[] { (0, (byte)3) }, Drain(network.For(2)));
    }

    [Fact]
    public void CutOneWayLeavesTheOtherDirection()
    {
        var network = new LoopbackNetwork(3, seed: 1) { OneWayMs = 10 };
        network.For(0).Send(1, new byte[] { 1 }, reliable: true);
        network.CutOneWay(0, 1);
        network.For(1).Send(0, new byte[] { 2 }, reliable: true);
        network.For(0).Send(2, new byte[] { 3 }, reliable: true);
        network.Advance(10);

        Assert.Equal(new[] { (1, (byte)2) }, Drain(network.For(0)));
        Assert.Empty(Drain(network.For(1)));
        Assert.Equal(new[] { (0, (byte)3) }, Drain(network.For(2)));
    }

    [Fact]
    public void ReliableMessagesArriveInSendOrder()
    {
        var network = new LoopbackNetwork(2, seed: 3) { OneWayMs = 10, JitterMs = 100 };
        for (byte i = 0; i < 100; i++)
        {
            network.For(0).Send(1, new[] { i }, reliable: true);
            network.Advance(1);
        }
        network.Advance(200);

        Assert.Equal(Enumerable.Range(0, 100), Drain(network.For(1)).Select(d => (int)d.Value));
    }

    [Fact]
    public void UnreliablePacketsMayOvertakeEachOther()
    {
        var network = new LoopbackNetwork(2, seed: 3) { OneWayMs = 10, JitterMs = 100 };
        for (byte i = 0; i < 100; i++)
            network.For(0).Send(1, new[] { i }, reliable: false);
        network.Advance(110);

        var order = Drain(network.For(1)).Select(d => (int)d.Value).ToList();
        Assert.Equal(Enumerable.Range(0, 100), order.Order());
        Assert.NotEqual(Enumerable.Range(0, 100), order);
    }

    [Fact]
    public void JitterStaysWithinItsRangeAndReachesBothEnds()
    {
        var network = new LoopbackNetwork(2, seed: 4) { OneWayMs = 10, JitterMs = 3 };
        for (var i = 0; i < 200; i++)
            network.For(0).Send(1, new byte[] { 0 }, reliable: false);

        var arrivals = new List<int>();
        for (var ms = 0; ms <= 20; ms++)
        {
            arrivals.Add(Drain(network.For(1)).Count);
            network.Advance(1);
        }

        Assert.Equal(200, arrivals.Skip(10).Take(4).Sum());
        Assert.All(arrivals.Skip(10).Take(4), count => Assert.True(count > 0));
    }

    [Fact]
    public void SettingsChangesAffectOnlyLaterSends()
    {
        var network = new LoopbackNetwork(2, seed: 1) { OneWayMs = 50 };
        network.For(0).Send(1, new byte[] { 1 }, reliable: false);
        network.OneWayMs = 5;
        network.For(0).Send(1, new byte[] { 2 }, reliable: false);

        network.Advance(5);
        Assert.Equal(new[] { (0, (byte)2) }, Drain(network.For(1)));
        network.Advance(45);
        Assert.Equal(new[] { (0, (byte)1) }, Drain(network.For(1)));
    }

    [Fact]
    public void SendCopiesTheData()
    {
        var network = new LoopbackNetwork(2, seed: 1);
        var buffer = new byte[] { 1 };
        network.For(0).Send(1, buffer, reliable: false);
        buffer[0] = 9;

        Assert.Equal(new[] { (0, (byte)1) }, Drain(network.For(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2)]
    public void SendingToYourselfOrOutOfRangeThrows(int target)
    {
        var network = new LoopbackNetwork(2, seed: 1);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => network.For(0).Send(target, new byte[] { 1 }, reliable: false));
    }

    [Fact]
    public void BadPeerIndexesAndNegativeTimeThrow()
    {
        var network = new LoopbackNetwork(2, seed: 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => network.For(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => network.Cut(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => network.CutLink(0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => network.CutOneWay(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => network.Advance(-1));
    }
}
