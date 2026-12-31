using System.Diagnostics.CodeAnalysis;

namespace Bts.Rollback;

/// <summary>
/// An in-memory network for tests, with delay, jitter and loss. Time only moves when <see cref="Advance"/>
/// is called, and the same seed with the same calls gives the same deliveries.
/// </summary>
public sealed class LoopbackNetwork
{
    private readonly Random _random;
    private readonly Endpoint[] _endpoints;
    private readonly bool[,] _cut;
    private readonly long[,] _lastReliableDue;
    private long _sends;

    public LoopbackNetwork(int peers, int seed)
    {
        _random = new Random(seed);
        _cut = new bool[peers, peers];
        _lastReliableDue = new long[peers, peers];
        _endpoints = new Endpoint[peers];
        for (var i = 0; i < peers; i++)
            _endpoints[i] = new Endpoint(this, i);
    }

    /// <summary>Delay applied to every message. Changes affect later sends.</summary>
    public int OneWayMs { get; set; }

    /// <summary>Each message is delayed by up to this much extra. Changes affect later sends.</summary>
    public int JitterMs { get; set; }

    /// <summary>Chance of losing each unreliable message. Changes affect later sends.</summary>
    public int LossPercent { get; set; }

    public long NowMs { get; private set; }

    public ITransport For(int peer)
    {
        CheckPeer(peer);
        return _endpoints[peer];
    }

    public void Advance(int ms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ms);
        NowMs += ms;
    }

    /// <summary>Permanently drops everything to and from the peer, including messages in flight.</summary>
    public void Cut(int peer)
    {
        CheckPeer(peer);
        for (var other = 0; other < _endpoints.Length; other++)
            CutLink(peer, other);
    }

    /// <summary>Permanently drops everything between two peers, in both directions.</summary>
    public void CutLink(int a, int b)
    {
        CutOneWay(a, b);
        CutOneWay(b, a);
    }

    /// <summary>Permanently drops everything that one peer sends to another, but nothing sent back.</summary>
    public void CutOneWay(int from, int to)
    {
        CheckPeer(from);
        CheckPeer(to);
        _cut[from, to] = true;
    }

    private void CheckPeer(int peer)
    {
        if (peer < 0 || peer >= _endpoints.Length)
            throw new ArgumentOutOfRangeException(nameof(peer), peer, "No such peer.");
    }

    private void Send(int from, int to, ReadOnlySpan<byte> data, bool reliable)
    {
        CheckPeer(to);
        if (to == from)
            throw new ArgumentOutOfRangeException(nameof(to), to, "A peer cannot send to itself.");
        if (!reliable && _random.Next(100) < LossPercent)
            return;

        var due = NowMs + OneWayMs + _random.Next(JitterMs + 1);
        if (reliable)
        {
            // A reliable message waits for the ones sent before it.
            due = Math.Max(due, _lastReliableDue[from, to]);
            _lastReliableDue[from, to] = due;
        }

        _endpoints[to].Inbox.Enqueue((from, data.ToArray()), (due, _sends++));
    }

    private sealed class Endpoint(LoopbackNetwork network, int index) : ITransport
    {
        /// <summary>Messages on their way here, ordered by arrival time and then by send order.</summary>
        public PriorityQueue<(int From, byte[] Data), (long Due, long Order)> Inbox { get; } = new();

        public void Send(int peer, ReadOnlySpan<byte> data, bool reliable) =>
            network.Send(index, peer, data, reliable);

        public bool TryReceive(out int peer, [MaybeNullWhen(false)] out byte[] data)
        {
            while (Inbox.TryPeek(out var message, out var key) && key.Due <= network.NowMs)
            {
                Inbox.Dequeue();
                if (network._cut[message.From, index])
                    continue;

                (peer, data) = message;
                return true;
            }

            peer = -1;
            data = null;
            return false;
        }
    }
}
