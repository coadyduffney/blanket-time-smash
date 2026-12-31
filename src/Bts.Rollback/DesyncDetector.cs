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

    /// <summary>Our own sums, oldest overwritten first.</summary>
    private readonly Entry[] _local = new Entry[History];

    /// <summary>
    /// Sums that arrived before ours, oldest overwritten first. Repeats are left out, and there is room for
    /// every peer to report a different sum each time.
    /// </summary>
    private readonly Entry[] _remote = new Entry[History * (BoxRules.MaxPlayers - 1)];

    /// <summary>The states behind our own sums, for the report.</summary>
    private readonly MatchState[] _states = new MatchState[History];

    private int _nextLocal;
    private int _nextRemote;

    public DesyncDetector()
    {
        Array.Fill(_local, Empty);
        Array.Fill(_remote, Empty);
        for (var i = 0; i < History; i++)
            _states[i] = MatchState.Create(playerCount: 1, seed: 0);
    }

    /// <summary>The latest mismatch found. Only meaningful once a Record call has returned true.</summary>
    public (int Tick, ulong Local, ulong Remote) Mismatch { get; private set; }

    /// <summary>Our own checksum for the newest tick, or tick -1 if there is none.</summary>
    public (int Tick, ulong Sum) Latest
    {
        get
        {
            var latest = Empty;
            foreach (var entry in _local)
            {
                if (entry.Tick > latest.Tick)
                    latest = entry;
            }

            return (latest.Tick, latest.Sum);
        }
    }

    /// <summary>Records our own sum. Returns true if a peer has already sent a different one.</summary>
    public bool RecordLocal(int tick, ulong sum, byte epoch)
    {
        _local[_nextLocal] = new Entry(tick, sum, epoch);
        _nextLocal = (_nextLocal + 1) % _local.Length;

        foreach (var remote in _remote)
        {
            if (remote.Tick == tick && remote.Epoch == epoch && Differs(tick, sum, remote.Sum))
                return true;
        }

        return false;
    }

    /// <summary>Records a peer's sum. Returns true if ours is known and different.</summary>
    public bool RecordRemote(int tick, ulong sum, byte epoch)
    {
        foreach (var local in _local)
        {
            if (local.Tick == tick && local.Epoch == epoch)
                return Differs(tick, local.Sum, sum);
        }

        var entry = new Entry(tick, sum, epoch);
        if (Array.IndexOf(_remote, entry) < 0)
        {
            _remote[_nextRemote] = entry;
            _nextRemote = (_nextRemote + 1) % _remote.Length;
        }

        return false;
    }

    /// <summary>Forgets every sum at or after the tick, because those states are about to change.</summary>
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
        var state = StateFor(Mismatch.Tick);
        var text = new StringBuilder()
            .Append($"Match: {matchId}\n")
            .Append($"Tick: {Mismatch.Tick}\n")
            .Append($"Local checksum: {Mismatch.Local:X16}\n")
            .Append($"Remote checksum: {Mismatch.Remote:X16}\n")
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

    private MatchState StateFor(int tick) => _states[tick / IntervalTicks % History];

    private bool Differs(int tick, ulong local, ulong remote)
    {
        if (local == remote)
            return false;

        Mismatch = (tick, local, remote);
        return true;
    }

    private static void ClearFrom(Entry[] entries, int tick)
    {
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i].Tick >= tick)
                entries[i] = Empty;
        }
    }

    private readonly record struct Entry(int Tick, ulong Sum, byte Epoch);
}
