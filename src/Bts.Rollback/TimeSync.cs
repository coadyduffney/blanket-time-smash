namespace Bts.Rollback;

/// <summary>
/// Keeps everyone at the same pace. A PC that runs ahead of another skips a tick now and then until the
/// slower one catches up.
/// </summary>
internal sealed class TimeSync
{
    private const int LeadToSkip = 2;
    private const int TicksBetweenSkips = 10;

    /// <summary>For each peer, the newest tick they said they were at, or -1 before first contact.</summary>
    private readonly int[] _newestTick;

    /// <summary>For each peer, how many ticks we are ahead of them. Zero before first contact.</summary>
    private readonly long[] _lead;

    private int _nextSkipTick;

    public TimeSync(int playerCount)
    {
        _newestTick = new int[playerCount];
        _lead = new long[playerCount];
        Array.Fill(_newestTick, -1);
    }

    /// <summary>
    /// Takes in a packet's pace fields. Each side sees the other late by the network delay, so half the
    /// difference between the two views is the real lead. Packets that arrive out of order are ignored.
    /// </summary>
    public void Record(int peer, int localTick, int remoteTick, sbyte remoteAdvantage)
    {
        if (remoteTick < _newestTick[peer])
            return;

        _newestTick[peer] = remoteTick;
        long localAdvantage = localTick - remoteTick;
        _lead[peer] = (localAdvantage - remoteAdvantage) / 2;
    }

    /// <summary>Stops a player who has dropped out from holding us back.</summary>
    public void Forget(int peer)
    {
        _newestTick[peer] = -1;
        _lead[peer] = 0;
    }

    /// <summary>
    /// Whether to leave out the tick that is about to run. A true result counts as a skip, so ask only when
    /// the tick would otherwise run.
    /// </summary>
    public bool ShouldSkip(int localTick)
    {
        if (localTick < _nextSkipTick || _lead.Max() < LeadToSkip)
            return false;

        _nextSkipTick = localTick + TicksBetweenSkips;
        return true;
    }

    /// <summary>How far ahead of a peer we seem to be, to send to them. Zero before first contact.</summary>
    public sbyte AdvantageOver(int peer, int localTick)
    {
        var newest = _newestTick[peer];
        return newest < 0 ? (sbyte)0 : (sbyte)Math.Clamp(localTick - newest, sbyte.MinValue, sbyte.MaxValue);
    }
}
