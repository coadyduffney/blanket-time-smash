using System.Text;
using Bts.Sim;

namespace Bts.Rollback;

/// <summary>
/// Compares checksums of confirmed states between PCs. A difference means that the matches have gone
/// separate ways, which nothing can repair.
/// </summary>
internal sealed class DesyncDetector
{
    /// <summary>A checksum is taken every this many ticks.</summary>
    public const int IntervalTicks = 30;

    /// <summary>How many of our own checksums are kept, for peers whose sums arrive late.</summary>
    private const int History = 8;

    private static readonly Entry Empty = new(-1, 0, 0);

    /// <summary>Our own sums. As with <see cref="_states"/>, the tick decides the slot.</summary>
    private readonly Entry[] _local = new Entry[History];

    /// <summary>
    /// Sums that arrived before ours, lowest tick overwritten first. Repeats are left out, and there is room for
    /// every peer to report a different sum each time.
    /// </summary>
    private readonly Entry[] _remote = new Entry[History * (BoxRules.MaxPlayers - 1)];

    /// <summary>The states behind our own sums, for the report.</summary>
    private readonly MatchState[] _states = new MatchState[History];

    /// <summary>The tick of each drop so far. The first one started epoch 1, and so on.</summary>
    private readonly List<int> _dropTicks = [];

    public DesyncDetector()
    {
        Array.Fill(_local, Empty);
        Array.Fill(_remote, Empty);
        for (var i = 0; i < History; i++)
            _states[i] = MatchState.Create(playerCount: 1, seed: 0);
    }

    /// <summary>The latest mismatch found. Only meaningful once a Record call has returned true.</summary>
    public (int Tick, ulong Local, ulong Remote) Mismatch { get; private set; }

    /// <summary>
    /// Our own checksum for the newest tick and the epoch it was recorded under, or tick -1 if there is none.
    /// </summary>
    public (int Tick, ulong Sum, byte Epoch) Latest
    {
        get
        {
            var latest = Empty;
            foreach (var entry in _local)
            {
                if (entry.Tick > latest.Tick)
                    latest = entry;
            }

            return (latest.Tick, latest.Sum, latest.Epoch);
        }
    }

    /// <summary>Records our own sum. Returns true if a peer has already sent a different one.</summary>
    public bool RecordLocal(int tick, ulong sum, byte epoch)
    {
        var entry = new Entry(tick, sum, epoch);
        _local[SlotFor(tick)] = entry;
        return DiffersFromAnyRemote(entry);
    }

    /// <summary>Records a peer's sum. Returns true if ours is known and different.</summary>
    public bool RecordRemote(int tick, ulong sum, byte epoch)
    {
        var entry = new Entry(tick, sum, epoch);
        foreach (var local in _local)
        {
            if (AreComparable(local, entry))
                return Differs(tick, local.Sum, sum);
        }

        if (Array.IndexOf(_remote, entry) < 0)
            _remote[LowestTickIndex(_remote)] = entry;

        return false;
    }

    /// <summary>
    /// Starts the next epoch, in which a player is gone from the tick on. The state before that tick, and all
    /// earlier ones, stay as they were. Returns true if a peer who dropped the player sooner than us has
    /// already sent a different sum for one of those.
    /// </summary>
    public bool ApplyDrop(int dropTick)
    {
        ClearFrom(dropTick + 1);
        _dropTicks.Add(dropTick);
        return Array.Exists(_local, DiffersFromAnyRemote);
    }

    /// <summary>
    /// Forgets every sum at or after the tick, because those states are about to change. Sums from an epoch
    /// that we have yet to reach already have the change.
    /// </summary>
    public void ClearFrom(int tick)
    {
        ClearFrom(_local, tick);
        ClearFrom(_remote, tick);
    }

    /// <summary>Keeps a copy of a state whose checksum is being recorded.</summary>
    public void KeepState(MatchState state) => StateFor(state.Tick).CopyFrom(state);

    /// <summary>Describes the mismatch in plain text, so that the reports of two PCs can be compared line by line.</summary>
    public string Report(uint matchId)
    {
        var checksums = $"Local checksum: {Mismatch.Local:X16}\nRemote checksum: {Mismatch.Remote:X16}\n";
        return Describe(matchId, checksums, StateFor(Mismatch.Tick));
    }

    /// <summary>Lists what went wrong, one item per line, and then the whole state.</summary>
    public static string Describe(uint matchId, string problem, MatchState state)
    {
        var text = new StringBuilder()
            .Append($"Match: {matchId}\n")
            .Append($"Tick: {state.Tick}\n")
            .Append(problem)
            .Append($"Players: {state.PlayerCount}\n")
            .Append($"Rng: {state.Rng}\n");

        // Every slot and field that the checksum covers, including any added later.
        for (var i = 0; i < state.Fighters.Length; i++)
        {
            text.Append($"Fighter {i}\n");
            foreach (var field in typeof(BoxFighter).GetFields())
                text.Append($"  {field.Name}: {field.GetValue(state.Fighters[i])}\n");
        }

        return text.ToString();
    }

    private MatchState StateFor(int tick) => _states[SlotFor(tick)];

    private static int SlotFor(int tick) => tick / IntervalTicks % History;

    private bool DiffersFromAnyRemote(Entry local)
    {
        foreach (var remote in _remote)
        {
            if (AreComparable(local, remote) && Differs(local.Tick, local.Sum, remote.Sum))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether two sums are of the same moment in the same match. Sums from different epochs are, if every
    /// drop between them came later. A drop we have not heard of yet might not have.
    /// </summary>
    private bool AreComparable(Entry a, Entry b)
    {
        if (a.Tick != b.Tick)
            return false;

        for (var epoch = Math.Min(a.Epoch, b.Epoch) + 1; epoch <= Math.Max(a.Epoch, b.Epoch); epoch++)
        {
            if (epoch > _dropTicks.Count || a.Tick > _dropTicks[epoch - 1])
                return false;
        }

        return true;
    }

    private static int LowestTickIndex(Entry[] entries)
    {
        var lowest = 0;
        for (var i = 1; i < entries.Length; i++)
        {
            if (entries[i].Tick < entries[lowest].Tick)
                lowest = i;
        }

        return lowest;
    }

    private bool Differs(int tick, ulong local, ulong remote)
    {
        if (local == remote)
            return false;

        Mismatch = (tick, local, remote);
        return true;
    }

    private void ClearFrom(Entry[] entries, int tick)
    {
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i].Tick >= tick && entries[i].Epoch <= _dropTicks.Count)
                entries[i] = Empty;
        }
    }

    private readonly record struct Entry(int Tick, ulong Sum, byte Epoch);
}
