using Bts.Sim;

namespace Bts.Rollback;

public enum StepResult
{
    Advanced,
    /// <summary>Too far ahead of the known inputs, so no tick was simulated.</summary>
    Waiting,
    Ended,
}

public enum EndReason { None, Desync, LostConnection }

/// <summary>
/// Runs one PC's copy of the match. Only inputs are shared: missing ones are predicted, and when a
/// prediction turns out wrong the match is restored to that tick and run again.
/// </summary>
public sealed class RollbackSession
{
    /// <summary>
    /// Ticks of history kept. A peer can leave at most 2 * (MaxPrediction + InputDelay) of our inputs
    /// unacknowledged, so the largest allowed settings need 60. One packet must be able to carry them all.
    /// </summary>
    private const int RingSize = Packets.MaxInputs;

    private const int MaxInputDelay = 10;
    private const int MaxMaxPrediction = 20;

    private static readonly InputFrame Gone = new(0, 0, Buttons.Gone);

    private readonly SessionConfig _config;
    private readonly ITransport _transport;

    /// <summary>The state before each recent tick.</summary>
    private readonly MatchState[] _states = new MatchState[RingSize];

    /// <summary>Each player's input for each recent tick: the real one if known, otherwise the prediction used.</summary>
    private readonly InputFrame[][] _inputs;

    /// <summary>For each player, the last tick up to which every input is known.</summary>
    private readonly int[] _lastKnown;

    /// <summary>For each player, the last tick of our input they are known to have.</summary>
    private readonly int[] _lastAcked;

    /// <summary>For each player, when their last packet was read, or null before the first.</summary>
    private readonly long?[] _lastHeardMs;

    /// <summary>
    /// The most ticks that a drop can take back. Say the slowest survivor has the lost player's inputs up to
    /// tick T. It runs no further than T + MaxPrediction, and so sends its own inputs up to
    /// T + MaxPrediction + InputDelay. We run no further than MaxPrediction ticks past that, which makes the
    /// present T + 2 * MaxPrediction + InputDelay + 1, and then go back to T + 1.
    /// </summary>
    private readonly int _maxDropRollback;

    private readonly InputFrame[] _stepInputs;
    private readonly TimeSync _timeSync;
    private readonly DesyncDetector _desyncDetector = new();
    private readonly DropCoordinator _drops;

    /// <summary>Only used during an update, to tell <see cref="_drops"/> who is silent.</summary>
    private readonly long?[] _silentSince;

    private int _nextToConfirm;

    /// <summary>The first tick that was simulated with a wrong input, or the present.</summary>
    private int _firstWrongTick;

    /// <summary>How many players have dropped out. Sums are compared with care across this.</summary>
    private byte _dropEpoch;

    private bool _hasLeft;

    /// <summary>The time of the first <see cref="Update"/>.</summary>
    private long? _startMs;

    /// <summary>The time of the latest <see cref="Update"/>, or null before the first.</summary>
    private long? _lastUpdateMs;

    public RollbackSession(SessionConfig config, ITransport transport)
    {
        CheckRange(config.PlayerCount, 1, BoxRules.MaxPlayers, nameof(config.PlayerCount));
        CheckRange(config.LocalPlayer, 0, config.PlayerCount - 1, nameof(config.LocalPlayer));
        CheckRange(config.InputDelay, 0, MaxInputDelay, nameof(config.InputDelay));
        CheckRange(config.MaxPrediction, 1, MaxMaxPrediction, nameof(config.MaxPrediction));

        _config = config;
        _transport = transport;
        Current = MatchState.Create(config.PlayerCount, config.Seed, config.Rules, config.Kinds, config.Stage);
        for (var i = 0; i < RingSize; i++)
            _states[i] = MatchState.Create(config.PlayerCount, config.Seed, config.Rules, config.Kinds, config.Stage);

        _inputs = new InputFrame[config.PlayerCount][];
        for (var player = 0; player < config.PlayerCount; player++)
            _inputs[player] = new InputFrame[RingSize];
        _stepInputs = new InputFrame[config.PlayerCount];

        // Everyone is neutral before the input delay, so those ticks are known from the start.
        ConfirmedTick = config.InputDelay - 1;
        _lastKnown = new int[config.PlayerCount];
        _lastAcked = new int[config.PlayerCount];
        Array.Fill(_lastKnown, ConfirmedTick);
        Array.Fill(_lastAcked, ConfirmedTick);
        _lastHeardMs = new long?[config.PlayerCount];
        _maxDropRollback = 2 * config.MaxPrediction + config.InputDelay;
        _silentSince = new long?[config.PlayerCount];
        _timeSync = new TimeSync(config.PlayerCount);
        _drops = new DropCoordinator(config.MatchId, config.PlayerCount, config.LocalPlayer, config.TimeoutMs);
    }

    /// <summary>The present, including predictions. Its Tick is the next one to simulate. Read only.</summary>
    public MatchState Current { get; }

    /// <summary>
    /// The last tick up to which every active player's input is known. This can be ahead of Current.Tick, because
    /// the input delay means that inputs are known before the tick they take effect on.
    /// </summary>
    public int ConfirmedTick { get; private set; }

    /// <summary>How many ticks the latest <see cref="Update"/> had to run again.</summary>
    public int LastRollbackTicks { get; private set; }

    /// <summary>The player whose missing inputs keep the next tick from running, or null if it can run.</summary>
    public int? WaitingFor
    {
        get
        {
            if (HasEnded || Current.Tick - ConfirmedTick <= _config.MaxPrediction)
                return null;

            for (var player = 0; player < _lastKnown.Length; player++)
            {
                if (_drops.IsActive(player) && _lastKnown[player] == ConfirmedTick)
                    return player;
            }

            return null;
        }
    }

    public EndReason EndReason { get; private set; }

    /// <summary>What this PC had when the match ended as a desync, as readable text. Null until then.</summary>
    public string? DesyncReport { get; private set; }

    /// <summary>
    /// Called for every tick, in order, with the state before that tick once every earlier input is known.
    /// A drop can take back inputs that were known. The ticks after the drop tick are then reported again,
    /// and the latest report counts. The state is only valid during the call.
    /// </summary>
    internal Action<int, MatchState>? TickConfirmed { get; set; }

    /// <summary>
    /// Call 60 times a second. The local input is dropped if the result is not Advanced. Keep calling for a
    /// while after a desync, so that the others learn of it even if packets are lost.
    /// </summary>
    public StepResult Update(InputFrame local, long nowMs)
    {
        _startMs ??= nowMs;
        LastRollbackTicks = 0;

        // Everyone gave up on us during such a freeze. What arrived meanwhile must not be acted on, because we
        // would do so as if no time had passed, perhaps even as the arbiter of a drop that is long over.
        if (!HasEnded && nowMs - _lastUpdateMs > _config.TimeoutMs && HasOthers())
            LoseConnection();
        _lastUpdateMs = nowMs;

        var result = Play(local, nowMs);

        // To the others, a player who is out of the match has to fall silent.
        if (!_hasLeft && EndReason != EndReason.LostConnection)
            SendInputs();
        return result;
    }

    /// <summary>Whether a player is still in the match, as far as this PC knows.</summary>
    public bool IsActive(int player) => _drops.IsActive(player);

    /// <summary>The first tick without the player, or null if they are active.</summary>
    internal int? DropTickOf(int player) => _drops.DropTickOf(player);

    /// <summary>Tells the others that we are going, so that they need not wait. Does nothing after the end.</summary>
    public void Leave()
    {
        if (HasEnded)
            return;

        _hasLeft = true;
        SendLeave();
    }

    /// <summary>Ends our match, and tells whoever can still hear us not to wait.</summary>
    private void LoseConnection()
    {
        EndReason = EndReason.LostConnection;
        SendLeave();
    }

    private void SendLeave()
    {
        for (var peer = 0; peer < _config.PlayerCount; peer++)
        {
            if (IsOtherActive(peer))
                _transport.Send(peer, Packets.Write(new Leave(_config.MatchId)), reliable: true);
        }
    }

    private bool HasOthers()
    {
        for (var peer = 0; peer < _config.PlayerCount; peer++)
        {
            if (IsOtherActive(peer))
                return true;
        }

        return false;
    }

    private bool HasEnded => _hasLeft || EndReason != EndReason.None;

    private bool IsOtherActive(int peer) => peer != _config.LocalPlayer && _drops.IsActive(peer);

    /// <summary>
    /// Whether a player has been quiet for too long. Ask after reading packets: a PC back from its own
    /// freeze then finds what the others sent meanwhile, and does not blame them.
    /// </summary>
    internal bool IsSilent(int peer, long nowMs)
    {
        if (peer == _config.LocalPlayer)
            return false;

        return _lastHeardMs[peer] is { } lastHeardMs
            ? nowMs - lastHeardMs > _config.TimeoutMs
            : nowMs - _startMs > _config.StartGraceMs;
    }

    /// <summary>Everything an update does before sending. Does nothing once the session has ended.</summary>
    private StepResult Play(InputFrame local, long nowMs)
    {
        _firstWrongTick = Current.Tick;
        ReadPackets(nowMs);
        if (!HasEnded)
            HandleDrops(nowMs);
        if (HasEnded)
            return StepResult.Ended;

        RollBackTo(_firstWrongTick);
        UpdateConfirmedTick();

        var result = StepResult.Waiting;
        if (Current.Tick - ConfirmedTick <= _config.MaxPrediction && !_timeSync.ShouldSkip(Current.Tick))
        {
            ScheduleLocalInput(local);
            UpdateConfirmedTick();
            StepOnce();
            result = StepResult.Advanced;
        }

        ReportConfirmedStates();
        return EndReason == EndReason.None ? result : StepResult.Ended;
    }

    /// <summary>Takes in everything that has arrived.</summary>
    private void ReadPackets(long nowMs)
    {
        while (!HasEnded && _transport.TryReceive(out var peer, out var data))
        {
            if (peer < 0 || peer >= _config.PlayerCount || peer == _config.LocalPlayer)
                continue;
            if (!Packets.TryRead(data, out var packet))
                continue;
            if (packet is not Packet message || message.MatchId != _config.MatchId)
                continue;

            _lastHeardMs[peer] = nowMs;
            if (message is not InputPacket input)
            {
                _drops.Receive(peer, message);
                continue;
            }

            // Someone being dropped may no longer be playing the same match as we are.
            if (!_drops.AcceptsInputsFrom(peer))
                continue;

            // Believing one absurd tick would make every later one look old.
            if (input.SenderTick <= Current.Tick + RingSize)
                _timeSync.Record(peer, Current.Tick, input.SenderTick, input.TickAdvantage);
            ReadChecksum(input);
            ReadAck(peer, input.AckTick);
            ReadInputs(peer, input);
        }
    }

    private void HandleDrops(long nowMs)
    {
        for (var peer = 0; peer < _silentSince.Length; peer++)
            _silentSince[peer] = IsSilent(peer, nowMs) ? _lastHeardMs[peer] ?? _startMs + _config.StartGraceMs : null;
        if (!_drops.Update(nowMs, _silentSince, _lastKnown))
        {
            LoseConnection();
            return;
        }

        foreach (var (peer, packet) in _drops.ToSend)
            _transport.Send(peer, Packets.Write(packet), reliable: true);
        foreach (var (player, dropTick) in _drops.ToApply)
            ApplyDrop(player, dropTick);
    }

    /// <summary>Takes a player out from the tick on, even if we had their inputs for later ones.</summary>
    private void ApplyDrop(int player, int dropTick)
    {
        if (!CanRestore(player, dropTick))
        {
            var problem = $"Player {player} dropped out at tick {dropTick}, which cannot be restored.\n";
            EndWithDesync(DesyncDetector.Describe(_config.MatchId, problem, Current));
            return;
        }

        _dropEpoch++;
        _timeSync.Forget(player);
        _firstWrongTick = Math.Min(_firstWrongTick, dropTick);
        _nextToConfirm = Math.Min(_nextToConfirm, dropTick + 1);
        if (_desyncDetector.ApplyDrop(dropTick))
            EndWithMismatch();
    }

    /// <summary>
    /// Whether we still have everyone else's inputs from the tick on, and the state before it. Our own inputs
    /// reach the present, so states are kept for at least as long. This is always true for the last
    /// <see cref="_maxDropRollback"/> ticks.
    /// </summary>
    private bool CanRestore(int player, int dropTick)
    {
        for (var other = 0; other < _lastKnown.Length; other++)
        {
            if (other != player && _lastKnown[other] - dropTick >= RingSize)
                return false;
        }

        return true;
    }

    private void ReadChecksum(InputPacket packet)
    {
        if (packet.ChecksumTick >= 0
            && _desyncDetector.RecordRemote(packet.ChecksumTick, packet.Checksum, packet.DropEpoch))
            EndWithMismatch();
    }

    private void ReadAck(int peer, int ackTick)
    {
        var lastSent = _lastKnown[_config.LocalPlayer];
        if (ackTick <= lastSent)
            _lastAcked[peer] = Math.Max(_lastAcked[peer], ackTick);
    }

    /// <summary>Stores the inputs that are new, and notes the first wrongly predicted tick.</summary>
    private void ReadInputs(int peer, InputPacket packet)
    {
        if (packet.FirstTick > _lastKnown[peer] + 1)
            return;

        // Overwriting a tick that a rollback may still need would ruin it. Inputs from too far ahead are sent
        // again later. ConfirmedTick is still the one from before this Update.
        var oldestNeeded = Math.Min(ConfirmedTick + 1, Math.Max(0, Current.Tick - _maxDropRollback));
        var end = Math.Min(packet.FirstTick + packet.Inputs.Length, oldestNeeded + RingSize);
        for (var tick = _lastKnown[peer] + 1; tick < end; tick++)
        {
            var input = packet.Inputs[tick - packet.FirstTick];
            ref var stored = ref _inputs[peer][tick % RingSize];
            if (tick < _firstWrongTick && stored != input)
                _firstWrongTick = tick;

            stored = input;
            _lastKnown[peer] = tick;
        }
    }

    /// <summary>Goes back to the state before the tick and runs up to the present again.</summary>
    private void RollBackTo(int tick)
    {
        var present = Current.Tick;
        LastRollbackTicks = present - tick;
        if (tick == present)
            return;

        Current.CopyFrom(_states[tick % RingSize]);
        while (Current.Tick < present)
            StepOnce();
    }

    private void UpdateConfirmedTick()
    {
        var confirmed = int.MaxValue;
        for (var player = 0; player < _lastKnown.Length; player++)
        {
            if (_drops.IsActive(player))
                confirmed = Math.Min(confirmed, _lastKnown[player]);
        }

        ConfirmedTick = confirmed;
    }

    private void ScheduleLocalInput(InputFrame input)
    {
        var tick = Current.Tick + _config.InputDelay;
        _inputs[_config.LocalPlayer][tick % RingSize] = Sanitise(input);
        _lastKnown[_config.LocalPlayer] = tick;
    }

    private static InputFrame Sanitise(InputFrame input) => new(
        Math.Clamp(input.StickX, (sbyte)-BoxRules.StickRange, (sbyte)BoxRules.StickRange),
        Math.Clamp(input.StickY, (sbyte)-BoxRules.StickRange, (sbyte)BoxRules.StickRange),
        input.Buttons & Buttons.Playable);

    /// <summary>Saves the state, then simulates one tick, predicting any input that is missing.</summary>
    private void StepOnce()
    {
        var tick = Current.Tick;
        _states[tick % RingSize].CopyFrom(Current);
        for (var player = 0; player < _stepInputs.Length; player++)
        {
            if (tick >= _drops.DropTickOf(player))
            {
                _stepInputs[player] = Gone;
                continue;
            }

            ref var input = ref _inputs[player][tick % RingSize];
            if (tick > _lastKnown[player])
                input = LastKnownInput(player);
            _stepInputs[player] = input;
        }

        Simulation.Step(Current, _stepInputs);
    }

    private InputFrame LastKnownInput(int player)
    {
        var tick = _lastKnown[player];
        return tick < 0 ? InputFrame.Neutral : _inputs[player][tick % RingSize];
    }

    private void ReportConfirmedStates()
    {
        // The state before a tick is final once every earlier input is known.
        var last = Math.Min(Current.Tick, ConfirmedTick + 1);
        for (; _nextToConfirm <= last; _nextToConfirm++)
        {
            var tick = _nextToConfirm;
            var state = tick == Current.Tick ? Current : _states[tick % RingSize];
            TickConfirmed?.Invoke(tick, state);
            if (tick > 0 && tick % DesyncDetector.IntervalTicks == 0)
                RecordChecksum(state);
        }
    }

    private void RecordChecksum(MatchState state)
    {
        _desyncDetector.KeepState(state);
        if (_desyncDetector.RecordLocal(state.Tick, state.Checksum(), _dropEpoch))
            EndWithMismatch();
    }

    private void EndWithMismatch() => EndWithDesync(_desyncDetector.Report(_config.MatchId));

    private void EndWithDesync(string report)
    {
        EndReason = EndReason.Desync;
        DesyncReport = report;
    }

    /// <summary>Sends each peer every input they have not acknowledged, so a lost packet needs no resend.</summary>
    private void SendInputs()
    {
        var local = _config.LocalPlayer;
        var end = _lastKnown[local] + 1;
        var (checksumTick, checksum, checksumEpoch) = _desyncDetector.Latest;
        for (var peer = 0; peer < _config.PlayerCount; peer++)
        {
            if (!IsOtherActive(peer))
                continue;

            // Only a misbehaving peer can fall further behind than the ring holds.
            var firstTick = Math.Max(_lastAcked[peer] + 1, end - RingSize);
            var inputs = new InputFrame[end - firstTick];
            for (var i = 0; i < inputs.Length; i++)
                inputs[i] = _inputs[local][(firstTick + i) % RingSize];

            var packet = new InputPacket(
                _config.MatchId,
                SenderTick: Current.Tick,
                AckTick: _lastKnown[peer],
                _timeSync.AdvantageOver(peer, Current.Tick),
                checksumEpoch,
                checksumTick,
                checksum,
                firstTick,
                inputs);
            _transport.Send(peer, Packets.Write(packet), reliable: false);
        }
    }

    private static void CheckRange(int value, int min, int max, string name)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(name, value, $"Must be from {min} to {max}.");
    }
}
