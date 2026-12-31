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
    /// unacknowledged, so the largest allowed settings need 60.
    /// </summary>
    private const int RingSize = 64;

    private const int MaxInputDelay = 10;
    private const int MaxMaxPrediction = 20;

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

    private readonly InputFrame[] _stepInputs;
    private int _nextToConfirm;

    public RollbackSession(SessionConfig config, ITransport transport)
    {
        CheckRange(config.PlayerCount, 1, BoxRules.MaxPlayers, nameof(config.PlayerCount));
        CheckRange(config.LocalPlayer, 0, config.PlayerCount - 1, nameof(config.LocalPlayer));
        CheckRange(config.InputDelay, 0, MaxInputDelay, nameof(config.InputDelay));
        CheckRange(config.MaxPrediction, 1, MaxMaxPrediction, nameof(config.MaxPrediction));

        _config = config;
        _transport = transport;
        Current = MatchState.Create(config.PlayerCount, config.Seed);
        for (var i = 0; i < RingSize; i++)
            _states[i] = MatchState.Create(config.PlayerCount, config.Seed);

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
    }

    /// <summary>The present, including predictions. Its Tick is the next one to simulate. Read only.</summary>
    public MatchState Current { get; }

    /// <summary>The last tick up to which every player's input is known.</summary>
    public int ConfirmedTick { get; private set; }

    /// <summary>How many ticks the latest <see cref="Update"/> had to run again.</summary>
    public int LastRollbackTicks { get; private set; }

    public EndReason EndReason { get; private set; }

    /// <summary>
    /// Called once for every tick, in order, with the state before that tick once it can no longer change.
    /// The state is only valid during the call.
    /// </summary>
    internal Action<int, MatchState>? TickConfirmed { get; set; }

    /// <summary>Call 60 times a second. The local input is dropped if the result is not Advanced.</summary>
    public StepResult Update(InputFrame local, long nowMs)
    {
        var firstWrongTick = ReadPackets();
        RollBackTo(firstWrongTick);
        UpdateConfirmedTick();

        var result = StepResult.Waiting;
        if (Current.Tick - ConfirmedTick <= _config.MaxPrediction)
        {
            ScheduleLocalInput(local);
            UpdateConfirmedTick();
            StepOnce();
            result = StepResult.Advanced;
        }

        ReportConfirmedStates();
        SendInputs();
        return result;
    }

    /// <summary>Takes in everything that has arrived. Returns the first wrongly predicted tick, or the present.</summary>
    private int ReadPackets()
    {
        var firstWrongTick = Current.Tick;
        while (_transport.TryReceive(out var peer, out var data))
        {
            if (peer < 0 || peer >= _config.PlayerCount || peer == _config.LocalPlayer)
                continue;
            if (!Packets.TryRead(data, out var packet))
                continue;
            if (packet is not InputPacket input || input.MatchId != _config.MatchId)
                continue;

            ReadAck(peer, input.AckTick);
            firstWrongTick = Math.Min(firstWrongTick, ReadInputs(peer, input));
        }

        return firstWrongTick;
    }

    private void ReadAck(int peer, int ackTick)
    {
        var lastSent = _lastKnown[_config.LocalPlayer];
        if (ackTick <= lastSent)
            _lastAcked[peer] = Math.Max(_lastAcked[peer], ackTick);
    }

    /// <summary>Stores the inputs that are new. Returns the first wrongly predicted tick, or the present.</summary>
    private int ReadInputs(int peer, InputPacket packet)
    {
        var firstWrongTick = Current.Tick;
        if (packet.FirstTick > _lastKnown[peer] + 1)
            return firstWrongTick;

        // ConfirmedTick is still the one from before this Update, so every tick a rollback may need is kept.
        var oldestNeeded = Math.Min(Current.Tick, ConfirmedTick + 1);
        var end = Math.Min(packet.FirstTick + packet.Inputs.Length, oldestNeeded + RingSize);
        for (var tick = _lastKnown[peer] + 1; tick < end; tick++)
        {
            var input = packet.Inputs[tick - packet.FirstTick];
            ref var stored = ref _inputs[peer][tick % RingSize];
            if (tick < firstWrongTick && stored != input)
                firstWrongTick = tick;

            stored = input;
            _lastKnown[peer] = tick;
        }

        return firstWrongTick;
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
        foreach (var tick in _lastKnown)
            confirmed = Math.Min(confirmed, tick);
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
        input.Buttons & (Buttons.Jump | Buttons.Attack));

    /// <summary>Saves the state, then simulates one tick, predicting any input that is missing.</summary>
    private void StepOnce()
    {
        var tick = Current.Tick;
        _states[tick % RingSize].CopyFrom(Current);
        for (var player = 0; player < _stepInputs.Length; player++)
        {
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
        if (TickConfirmed is { } report)
        {
            for (var tick = _nextToConfirm; tick <= last; tick++)
                report(tick, tick == Current.Tick ? Current : _states[tick % RingSize]);
        }

        _nextToConfirm = last + 1;
    }

    /// <summary>Sends each peer every input they have not acknowledged, so a lost packet needs no resend.</summary>
    private void SendInputs()
    {
        var local = _config.LocalPlayer;
        var end = _lastKnown[local] + 1;
        for (var peer = 0; peer < _config.PlayerCount; peer++)
        {
            if (peer == local)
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
                TickAdvantage: 0,
                DropEpoch: 0,
                ChecksumTick: -1,
                Checksum: 0,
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
