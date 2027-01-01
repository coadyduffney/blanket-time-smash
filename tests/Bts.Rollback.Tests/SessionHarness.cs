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

    /// <summary>Different characters, so that every test also covers what sets them apart.</summary>
    private static readonly FighterKind[] Kinds =
        [.. Enumerable.Range(0, BoxRules.MaxPlayers).Select(i => (FighterKind)(i % Enum.GetValues<FighterKind>().Length))];

    /// <summary>Every match is on another stage than the default, so that a session which ignores it is noticed.</summary>
    private const StageId Stage = StageId.Bog;

    private readonly Peer[] _peers;
    private readonly MatchRules _rules;
    private long _targetMs;
    private int _steps;

    /// <summary>Time during which some peer was paused, so nobody could play on.</summary>
    private long _pausedMs;

    /// <param name="wrongSeedFor">A player whose match is set up differently from everyone else's.</param>
    public SessionHarness(
        int players, int oneWayMs, int jitterMs, int loss, int seed, int inputDelay = 2, int maxPrediction = 8,
        int? wrongSeedFor = null, MatchRules rules = default)
    {
        Network = new LoopbackNetwork(players, seed)
        {
            OneWayMs = oneWayMs, JitterMs = jitterMs, LossPercent = loss,
        };
        _rules = rules;
        _peers = new Peer[players];
        for (var i = 0; i < players; i++)
        {
            var config = new SessionConfig(players, i, MatchId, i == wrongSeedFor ? MatchSeed + 1 : MatchSeed)
            {
                InputDelay = inputDelay, MaxPrediction = maxPrediction, Rules = rules, Kinds = Kinds, Stage = Stage,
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
        var state = MatchState.Create(_peers.Length, MatchSeed, _rules, Kinds, Stage);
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

    /// <summary>The survivors' common drop tick for a player. Fails if they do not all have the same one.</summary>
    public int AgreedDropTick(int dropped, int[] survivors)
    {
        var ticks = survivors.Select(peer => Session(peer).DropTickOf(dropped)).Distinct();
        return Assert.NotNull(Assert.Single(ticks));
    }

    /// <summary>
    /// Checks that everyone but the survivors was dropped, at ticks all survivors agree on, and that they
    /// then played on in the same match. As in <see cref="AssertMatchesPlainSimulation"/>, the expected
    /// states come from the rules and the inputs handed out, not from the sessions.
    /// </summary>
    public void AssertSurvivorsPlayOn(int[] survivors, int minTicksAfterDrop)
    {
        var dropTicks = new int[_peers.Length];
        for (var player = 0; player < _peers.Length; player++)
        {
            var survives = survivors.Contains(player);
            foreach (var peer in survivors)
            {
                Assert.Equal(EndReason.None, Session(peer).EndReason);
                Assert.True(survives == Session(peer).IsActive(player), $"Player {peer} is wrong about {player}.");
            }

            dropTicks[player] = survives ? int.MaxValue : AgreedDropTick(player, survivors);
        }

        var ticks = survivors.Min(peer => _peers[peer].Checksums.Count);
        var lastDrop = dropTicks.Where(tick => tick != int.MaxValue).Max();
        Assert.True(ticks - lastDrop >= minTicksAfterDrop, $"Only {ticks - lastDrop} ticks after the last drop.");

        var state = MatchState.Create(_peers.Length, MatchSeed, _rules, Kinds, Stage);
        var inputs = new InputFrame[_peers.Length];
        for (var tick = 0; tick < ticks; tick++)
        {
            var expected = state.Checksum();
            foreach (var peer in survivors)
                AssertSameChecksum(expected, peer, tick);

            for (var player = 0; player < _peers.Length; player++)
            {
                inputs[player] = tick < dropTicks[player]
                    ? _peers[player].Scheduled[tick]
                    : new InputFrame(0, 0, Buttons.Gone);
            }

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
            var drops = 0;
            Session.TickConfirmed = (tick, state) =>
            {
                // Only a new drop may take back what was reported, and only after its tick.
                var dropTicks = Enumerable.Range(0, config.PlayerCount)
                    .Select(player => Session.DropTickOf(player)).OfType<int>().ToList();
                if (tick < Checksums.Count)
                {
                    Assert.True(dropTicks.Count > drops, $"Tick {tick} was reported twice without a drop.");
                    Assert.Contains(tick - 1, dropTicks);
                    Checksums.RemoveRange(tick, Checksums.Count - tick);
                }

                drops = dropTicks.Count;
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

        /// <summary>Checksum of each confirmed state, indexed by tick. The latest report of a tick counts.</summary>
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
                    (sbyte)(_random.Next(-2, 3) * 50), (sbyte)_random.Next(-100, 101), (Buttons)_random.Next(64));
            }

            _ticksLeft--;
            return _held;
        }
    }
}
