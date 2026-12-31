using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

/// <summary>
/// Plays a whole match in one process on a virtual clock: one session per player, random inputs and a
/// simulated network. The same arguments always give the same match.
/// </summary>
internal sealed class SessionHarness
{
    public const uint MatchId = 77;
    private const uint MatchSeed = 5;

    /// <summary>Three updates take 50 ms, which is 60 per second.</summary>
    private static readonly int[] StepMs = [16, 17, 17];

    private readonly Peer[] _peers;
    private long _targetMs;
    private int _steps;

    /// <summary>Time during which some peer was paused, so nobody could play on.</summary>
    private long _pausedMs;

    public SessionHarness(
        int players, int oneWayMs, int jitterMs, int loss, int seed, int inputDelay = 2, int maxPrediction = 8)
    {
        Network = new LoopbackNetwork(players, seed)
        {
            OneWayMs = oneWayMs, JitterMs = jitterMs, LossPercent = loss,
        };
        _peers = new Peer[players];
        for (var i = 0; i < players; i++)
        {
            var config = new SessionConfig(players, i, MatchId, MatchSeed)
            {
                InputDelay = inputDelay, MaxPrediction = maxPrediction,
            };
            _peers[i] = new Peer(config, Network.For(i), new RandomInputs(seed * 100 + i));
        }
    }

    public LoopbackNetwork Network { get; }

    public RollbackSession Session(int peer) => _peers[peer].Session;

    public StepResult LastResult(int peer) => _peers[peer].LastResult;

    /// <summary>Runs until this much more time has passed, calling back after each round of updates.</summary>
    public void RunMs(int ms, Action? afterStep = null)
    {
        _targetMs += ms;
        while (Network.NowMs < _targetMs)
        {
            var stepMs = StepMs[_steps++ % StepMs.Length];
            Network.Advance(stepMs);
            if (_peers.Any(peer => peer.Paused))
                _pausedMs += stepMs;
            foreach (var peer in _peers)
                peer.RunStep(Network.NowMs);

            afterStep?.Invoke();
        }
    }

    /// <summary>Freezes a peer: it neither updates nor reads its messages.</summary>
    public void Pause(int peer) => _peers[peer].Paused = true;

    public void Resume(int peer) => _peers[peer].Paused = false;

    /// <summary>Makes a peer update more or less often than the 60 times a second that 100% gives.</summary>
    public void SetSpeed(int peer, int percent) => _peers[peer].SpeedPercent = percent;

    /// <summary>The checksum of the confirmed state before the tick was simulated.</summary>
    public ulong ConfirmedChecksum(int peer, int tick) => _peers[peer].Checksums[tick];

    /// <summary>Checks that every peer confirmed the same states, and at nearly full speed.</summary>
    public void AssertInSync()
    {
        var ticks = ComparableTicks();
        for (var tick = 0; tick < ticks; tick++)
        {
            for (var peer = 1; peer < _peers.Length; peer++)
                AssertSameChecksum(ConfirmedChecksum(0, tick), peer, tick);
        }
    }

    /// <summary>
    /// Checks every peer against a straight run of the rules. The inputs come from what the harness handed
    /// to each session, so nothing the sessions worked out is trusted.
    /// </summary>
    public void AssertMatchesPlainSimulation()
    {
        var ticks = ComparableTicks();
        var state = MatchState.Create(_peers.Length, MatchSeed);
        var inputs = new InputFrame[_peers.Length];
        for (var tick = 0; tick < ticks; tick++)
        {
            var expected = state.Checksum();
            for (var peer = 0; peer < _peers.Length; peer++)
                AssertSameChecksum(expected, peer, tick);

            for (var peer = 0; peer < _peers.Length; peer++)
                inputs[peer] = _peers[peer].Scheduled[tick];
            Simulation.Step(state, inputs);
        }
    }

    /// <summary>
    /// How many ticks every peer confirmed. Fails if that is under 90% of the time in which nobody was
    /// paused, or if any session ended.
    /// </summary>
    private int ComparableTicks()
    {
        Assert.All(_peers, peer => Assert.Equal(EndReason.None, peer.Session.EndReason));
        var ticks = _peers.Min(peer => peer.Checksums.Count);
        var expected = (Network.NowMs - _pausedMs) * 60 / 1000;
        Assert.True(ticks >= expected * 0.9, $"Only {ticks} of about {expected} ticks were confirmed.");
        return ticks;
    }

    private void AssertSameChecksum(ulong expected, int peer, int tick) =>
        Assert.True(expected == ConfirmedChecksum(peer, tick), $"Player {peer} differs before tick {tick}.");

    private sealed class Peer
    {
        private readonly RandomInputs _inputs;
        private int _updateCredit;

        public Peer(SessionConfig config, ITransport transport, RandomInputs inputs)
        {
            _inputs = inputs;
            Session = new RollbackSession(config, transport);
            Session.TickConfirmed = (tick, state) =>
            {
                Assert.Equal(Checksums.Count, tick);
                Assert.Equal(tick, state.Tick);
                Checksums.Add(state.Checksum());
            };
            Scheduled.AddRange(new InputFrame[config.InputDelay]);
        }

        public RollbackSession Session { get; }
        public bool Paused { get; set; }
        public int SpeedPercent { get; set; } = 100;
        public StepResult LastResult { get; private set; }

        /// <summary>Checksum of each confirmed state, indexed by tick.</summary>
        public List<ulong> Checksums { get; } = [];

        /// <summary>This player's input for each tick, as handed to the session.</summary>
        public List<InputFrame> Scheduled { get; } = [];

        /// <summary>Updates once per step, or slightly more or less often if the speed is not 100%.</summary>
        public void RunStep(long nowMs)
        {
            if (Paused)
                return;

            for (_updateCredit += SpeedPercent; _updateCredit >= 100; _updateCredit -= 100)
                Update(nowMs);
        }

        private void Update(long nowMs)
        {
            var input = _inputs.Next();
            LastResult = Session.Update(input, nowMs);
            if (LastResult == StepResult.Advanced)
                Scheduled.Add(input);
        }
    }

    /// <summary>Random inputs that are each held for a while, so that predictions are often right.</summary>
    private sealed class RandomInputs(int seed)
    {
        private readonly Random _random = new(seed);
        private InputFrame _held;
        private int _ticksLeft;

        public InputFrame Next()
        {
            if (_ticksLeft == 0)
            {
                _ticksLeft = _random.Next(3, 20);
                _held = new InputFrame(
                    (sbyte)(_random.Next(-2, 3) * 50), (sbyte)_random.Next(-100, 101), (Buttons)_random.Next(4));
            }

            _ticksLeft--;
            return _held;
        }
    }
}
