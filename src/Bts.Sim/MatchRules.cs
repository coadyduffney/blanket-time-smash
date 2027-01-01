namespace Bts.Sim;

/// <summary>What ends a match. Zero lives or ticks means that they never run out, which is the default.</summary>
public readonly record struct MatchRules(int Lives, int Ticks)
{
    private const int EightMinutes = 8 * 60 * 60;

    /// <summary>The normal rules for this many players. Someone alone has nobody to beat, and just practises.</summary>
    public static MatchRules Standard(int players) => players switch
    {
        1 => default,
        <= 4 => new MatchRules(4, EightMinutes),
        _ => new MatchRules(2, EightMinutes),
    };
}
