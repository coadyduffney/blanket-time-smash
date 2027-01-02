namespace Bts.Sim;

/// <summary>
/// What ends a match. Zero lives or ticks means that they never run out, which is the default. The countdown is
/// the number of ticks at the start in which nobody can move, and the time limit only starts after it.
/// </summary>
public readonly record struct MatchRules(int Lives, int Ticks, int Countdown = 0)
{
    /// <summary>Three seconds, for "3, 2, 1" before the fight.</summary>
    public const int StartCountdown = 3 * 60;

    private const int EightMinutes = 8 * 60 * 60;

    /// <summary>The normal rules for this many players. Someone alone has nobody to beat, and just practises.</summary>
    public static MatchRules Standard(int players) => players switch
    {
        1 => default,
        <= 4 => new MatchRules(4, EightMinutes, StartCountdown),
        _ => new MatchRules(2, EightMinutes, StartCountdown),
    };
}
