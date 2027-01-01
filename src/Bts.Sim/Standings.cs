namespace Bts.Sim;

/// <summary>Who did better in a match, at its end or so far.</summary>
public static class Standings
{
    /// <summary>1 for the winner. Players who did equally well share a place, and the next one is left out.</summary>
    public static int PlaceOf(MatchState state, int player)
    {
        int place = 1;
        for (int other = 0; other < state.PlayerCount; other++)
        {
            if (Compare(state, other, player) > 0) place++;
        }
        return place;
    }

    /// <summary>More than 0 if the first player did better than the second.</summary>
    private static int Compare(MatchState state, int first, int second)
    {
        ref readonly BoxFighter a = ref state.Fighters[first];
        ref readonly BoxFighter b = ref state.Fighters[second];
        if (a.Active != b.Active) return a.Active ? 1 : -1;
        if (!a.Active) return a.OutTick.CompareTo(b.OutTick); // Whoever lasted longer did better.
        return a.Falls != b.Falls ? b.Falls.CompareTo(a.Falls) : b.Damage.CompareTo(a.Damage);
    }
}
