namespace Bts.Rollback;

/// <summary>
/// Agrees with the other PCs on the tick from which a player is gone. They may each have a different last
/// input from that player, so one PC, the arbiter, asks everyone and announces the lowest answer:
/// <code>
/// DropRequest  others to arbiter   "I have lost this player"
/// DropPrepare  arbiter to others   "stop taking their inputs; what is the last tick you have?"
/// DropAck      others to arbiter   "this one"
/// DropCommit   arbiter to all      "they are gone from this tick on"
/// </code>
/// The arbiter is the lowest player who is not gone quiet, and may change at any time. There is no way back
/// from a prepare, because someone may already have the commit, so the next arbiter finishes what it finds.
/// </summary>
internal sealed class DropCoordinator
{
    private const int ResendMs = 250;

    /// <summary>A requester who pauses for longer than this starts again.</summary>
    private const int RequestGapMs = 1000;

    /// <summary>A drop that takes longer than this is probably held up by the target being heard again.</summary>
    private const int StallMs = 1000;

    /// <summary>
    /// How many timeouts we wait for a silent player to be dropped, and how many after someone last worked
    /// with us on a drop. The second is longer, so that whoever is holding up the drop gives up before us.
    /// </summary>
    private const int TimeoutsUntilGivingUp = 4;
    private const int TimeoutsAfterProgress = 5;

    private readonly uint _matchId;
    private readonly int _localPlayer;
    private readonly int _timeoutMs;
    private readonly Player[] _players;

    /// <summary>When each player, first index, began to ask for another to be dropped, and last did.</summary>
    private readonly (long FirstMs, long LastMs)?[,] _requests;

    private readonly Queue<(int From, Packet Packet)> _inbox = new();
    private long _nowMs;
    private long _nextResendMs = long.MinValue;

    /// <summary>The target of the drop that we are carrying out as the arbiter.</summary>
    private int? _current;

    /// <summary>A dropped player whose commit may not have reached everyone.</summary>
    private int? _toRepeat;

    /// <summary>We were told that we were dropped, or can tell that we will be.</summary>
    private bool _isOut;

    /// <summary>When someone last worked with us on a drop for the first time.</summary>
    private long? _lastProgressMs;

    /// <summary>For each target, first index, the arbiters under whom that has happened.</summary>
    private readonly bool[,] _hasProgress;

    public DropCoordinator(uint matchId, int playerCount, int localPlayer, int timeoutMs)
    {
        _matchId = matchId;
        _localPlayer = localPlayer;
        _timeoutMs = timeoutMs;
        _requests = new (long, long)?[playerCount, playerCount];
        _hasProgress = new bool[playerCount, playerCount];
        _players = new Player[playerCount];
        for (var i = 0; i < playerCount; i++)
            _players[i] = new Player();
    }

    /// <summary>What to send after an <see cref="Update"/>, reliably and in this order.</summary>
    public List<(int To, Packet Packet)> ToSend { get; } = [];

    /// <summary>
    /// The drops to apply after an <see cref="Update"/>, in this order. We have the player's inputs for every
    /// tick before the drop.
    /// </summary>
    public List<(int Player, int DropTick)> ToApply { get; } = [];

    public bool IsActive(int player) => _players[player].DropTick is null;

    /// <summary>The first tick without the player, or null if they are active.</summary>
    public int? DropTickOf(int player) => _players[player].DropTick;

    /// <summary>False once we have agreed to drop the player. The last tick that we named must stay the last.</summary>
    public bool AcceptsInputsFrom(int player) =>
        _players[player] is { DropTick: null, HasLeft: false, PreparedBy: null };

    /// <summary>Takes in a drop message, to be handled in the next <see cref="Update"/>.</summary>
    public void Receive(int from, Packet packet) => _inbox.Enqueue((from, packet));

    /// <summary>
    /// Call after reading all packets, so that the silent players really are. Returns false if we have lost
    /// our place in the match. Whatever is in the two lists then no longer matters.
    /// </summary>
    /// <param name="silentSince">
    /// For each player who has been silent for too long, when that began. For the others, null.
    /// </param>
    /// <param name="lastTicks">For each player, the last tick up to which we have all their inputs.</param>
    public bool Update(long nowMs, ReadOnlySpan<long?> silentSince, ReadOnlySpan<int> lastTicks)
    {
        _nowMs = nowMs;
        ToSend.Clear();
        ToApply.Clear();
        for (var i = 0; i < _players.Length; i++)
        {
            _players[i].SilentSinceMs = silentSince[i];
            _players[i].LastTick = lastTicks[i];
        }

        while (_inbox.TryDequeue(out var message))
            Handle(message.From, message.Packet);
        if (_isOut || IsCutOff())
            return false;

        if (Arbiter() == _localPlayer)
            CarryOutDrops();
        else
            _current = null;
        if (HasWaitedTooLong())
            return false;

        if (nowMs >= _nextResendMs)
        {
            _nextResendMs = nowMs + ResendMs;
            SendRequests();
            SendPrepares();
            TellStalledTargets();
        }

        return true;
    }

    private void Handle(int from, Packet packet)
    {
        if (!IsActive(from))
            return;

        switch (packet)
        {
            case Leave:
                _players[from].HasLeft = true;
                break;
            case DropCommit { Target: var target } when target == _localPlayer:
                _isOut = true;
                break;
            case DropRequest { Target: var target } when IsOther(target, from):
                HandleRequest(from, target);
                break;
            case DropPrepare { Target: var target } when IsOther(target, from):
                HandlePrepare(from, target);
                break;
            case DropAck { Target: var target, LastTick: var lastTick } when target == _current:
                _players[from].Answer = lastTick;
                NoteProgress(target, arbiter: _localPlayer);
                break;
            case DropCommit { Target: var target, DropTick: var dropTick } when IsOther(target, from):
                HandleCommit(from, target, dropTick);
                break;
        }
    }

    /// <summary>Whether a message's target exists and is neither us nor the sender.</summary>
    private bool IsOther(int target, int from) =>
        target < _players.Length && target != _localPlayer && target != from;

    private void HandleRequest(int from, int target)
    {
        if (Arbiter() != _localPlayer)
            return;

        if (!IsActive(target))
        {
            // The commit has not reached them, or they could not accept it.
            if (_current != target)
                _toRepeat ??= target;
            return;
        }

        var firstMs = IsBlaming(from, target) ? _requests[from, target]!.Value.FirstMs : _nowMs;
        _requests[from, target] = (firstMs, _nowMs);
    }

    private void HandlePrepare(int from, int target)
    {
        if (from != Arbiter())
            return;

        if (IsActive(target))
        {
            _players[target].PreparedBy = from;
            _players[target].PreparedMs ??= _nowMs;
        }

        NoteProgress(target, arbiter: from);
        ToSend.Add((from, new DropAck(_matchId, (byte)target, LastTick(target))));
    }

    private void HandleCommit(int from, int target, int dropTick)
    {
        if (!IsActive(target) || _players[target].PreparedBy != from)
            return;

        // An arbiter waits for the answer of everyone it hears, so it had already given up on us.
        if (dropTick > LastTick(target) + 1)
        {
            _isOut = true;
            return;
        }

        // The arbiter may have dropped them because it cannot reach them, so we tell them too.
        ToSend.Add((target, new DropCommit(_matchId, (byte)target, dropTick)));
        Drop(target, dropTick);
        _toRepeat = target;
    }

    /// <summary>Whether everyone else fell silent, which means that the fault is ours. Leavers do not count.</summary>
    private bool IsCutOff()
    {
        var others = 0;
        for (var i = 0; i < _players.Length; i++)
        {
            if (i == _localPlayer || !IsActive(i) || _players[i].HasLeft)
                continue;
            if (!_players[i].IsSilent)
                return false;
            others++;
        }

        return others >= 2;
    }

    private int Arbiter()
    {
        for (var i = 0; i < _localPlayer; i++)
        {
            if (IsPresent(i))
                return i;
        }

        return _localPlayer;
    }

    /// <summary>Whether another player is active, not gone quiet, and not already being dropped.</summary>
    private bool IsPresent(int player) =>
        player != _localPlayer && AcceptsInputsFrom(player) && !_players[player].IsSilent;

    /// <summary>Carries out one drop after another, as far as the answers allow.</summary>
    private void CarryOutDrops()
    {
        while (true)
        {
            if (_current is null)
            {
                if (NextTarget() is not { } target)
                    return;
                Start(target);
            }

            if (IsWaitingForAnswers())
                return;
            Commit(_current!.Value);
        }
    }

    /// <summary>
    /// Whom to drop next. What an earlier arbiter began comes first and in its order, because everyone has
    /// to apply the drops in the same order.
    /// </summary>
    private int? NextTarget()
    {
        if (_toRepeat is not null)
            return _toRepeat;

        return LastWhere(player => player.PreparedBy is not null)
            ?? LastWhere(player => player.HasLeft)
            ?? LastWhere(player => player.IsSilent)
            ?? BlamedPlayer();
    }

    private int? LastWhere(Predicate<Player> condition)
    {
        for (var i = _players.Length - 1; i >= 0; i--)
        {
            if (IsActive(i) && condition(_players[i]))
                return i;
        }

        return null;
    }

    /// <summary>
    /// The highest player whom someone has asked us to drop for long enough, though we still hear them. Two
    /// players who blame each other lose only the higher one.
    /// </summary>
    private int? BlamedPlayer()
    {
        int? blamed = null;
        for (var from = 0; from < _players.Length; from++)
        {
            for (var target = 0; target < _players.Length; target++)
            {
                if (!IsActive(from) || !IsActive(target) || !IsBlaming(from, target))
                    continue;

                var (firstMs, lastMs) = _requests[from, target]!.Value;
                if (lastMs - firstMs < _timeoutMs)
                    continue;

                var loser = IsBlaming(target, from) ? Math.Max(from, target) : target;
                blamed = Math.Max(blamed ?? loser, loser);
            }
        }

        return blamed;
    }

    private bool IsBlaming(int from, int target) =>
        _requests[from, target] is { LastMs: var lastMs } && _nowMs - lastMs <= RequestGapMs;

    private void Start(int target)
    {
        _current = target;
        foreach (var player in _players)
            player.Answer = null;

        // If an earlier arbiter prepared this drop, its commit may still arrive and is as good as ours.
        _players[target].PreparedBy ??= _localPlayer;
        _players[target].PreparedMs ??= _nowMs;
        SendPrepares();
    }

    /// <summary>
    /// Counts once for each target and arbiter, so that nobody can be kept waiting for ever. A new arbiter
    /// counts again, because it starts by repeating the last drop.
    /// </summary>
    private void NoteProgress(int target, int arbiter)
    {
        if (_hasProgress[target, arbiter])
            return;

        _hasProgress[target, arbiter] = true;
        _lastProgressMs = _nowMs;
    }

    /// <summary>
    /// Whether a silent player is still in the match long after they should have been dropped. That happens
    /// if only we have stopped hearing them, and they still hear us. The others will not drop them, so it is
    /// for us to go. If the others do work with us, someone else is holding up the drops, which are carried
    /// out one at a time.
    /// </summary>
    private bool HasWaitedTooLong()
    {
        if (_nowMs - _lastProgressMs <= TimeoutsAfterProgress * _timeoutMs)
            return false;

        for (var i = 0; i < _players.Length; i++)
        {
            if (IsActive(i) && _players[i].SilentSinceMs is { } sinceMs
                && _nowMs - sinceMs > TimeoutsUntilGivingUp * _timeoutMs)
                return true;
        }

        return false;
    }

    private bool IsWaitingForAnswers()
    {
        for (var i = 0; i < _players.Length; i++)
        {
            if (IsAwaited(i))
                return true;
        }

        return false;
    }

    private bool IsAwaited(int player) =>
        player != _current && IsPresent(player) && _players[player].Answer is null;

    private void Commit(int target)
    {
        var lowest = LastTick(target);
        foreach (var player in _players)
            lowest = Math.Min(lowest, player.Answer ?? lowest);
        var dropTick = DropTickOf(target) ?? lowest + 1;

        for (var i = 0; i < _players.Length; i++)
        {
            if (i != _localPlayer && (i == target || IsActive(i)))
                ToSend.Add((i, new DropCommit(_matchId, (byte)target, dropTick)));
        }

        if (IsActive(target))
            Drop(target, dropTick);
        if (_toRepeat == target)
            _toRepeat = null;
        _current = null;
    }

    private void Drop(int target, int dropTick)
    {
        _players[target].DropTick = dropTick;
        ToApply.Add((target, dropTick));
    }

    /// <summary>The last tick we have from a player. If they were dropped, that is the one before the drop.</summary>
    private int LastTick(int player) => DropTickOf(player) - 1 ?? _players[player].LastTick;

    private void SendRequests()
    {
        var arbiter = Arbiter();
        if (arbiter == _localPlayer)
            return;

        for (var i = 0; i < _players.Length; i++)
        {
            if (i != _localPlayer && IsActive(i) && !IsPresent(i))
                ToSend.Add((arbiter, new DropRequest(_matchId, (byte)i)));
        }
    }

    private void SendPrepares()
    {
        if (_current is not { } target)
            return;

        for (var i = 0; i < _players.Length; i++)
        {
            if (IsAwaited(i))
                ToSend.Add((i, new DropPrepare(_matchId, (byte)target)));
        }
    }

    /// <summary>
    /// A target who is heard again too soon may still be the arbiter to those who never missed them, and they
    /// will not agree to the drop. Telling the target ends that: they stop, and then everyone misses them.
    /// </summary>
    private void TellStalledTargets()
    {
        for (var i = 0; i < _players.Length; i++)
        {
            if (IsActive(i) && _nowMs - _players[i].PreparedMs >= StallMs)
                ToSend.Add((i, new DropCommit(_matchId, (byte)i, LastTick(i) + 1)));
        }
    }

    private sealed class Player
    {
        public bool HasLeft;
        public long? SilentSinceMs;
        public int LastTick;

        public bool IsSilent => SilentSinceMs is not null;

        /// <summary>Whose drop of this player we last agreed to, and when we first agreed to one.</summary>
        public int? PreparedBy;
        public long? PreparedMs;

        public int? DropTick;

        /// <summary>The last tick this player has from the current target.</summary>
        public int? Answer;
    }
}
