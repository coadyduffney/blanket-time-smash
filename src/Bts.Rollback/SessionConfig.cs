using Bts.Sim;

namespace Bts.Rollback;

/// <summary>What a session needs to start. Everything but <paramref name="LocalPlayer"/> must match on every PC.</summary>
public record SessionConfig(int PlayerCount, int LocalPlayer, uint MatchId, uint Seed)
{
    /// <summary>What ends the match.</summary>
    public MatchRules Rules { get; init; }

    /// <summary>Who everyone plays as, in the order of the players. Every PC needs the same.</summary>
    public FighterKind[] Kinds { get; init; } = [];

    /// <summary>Where the match takes place.</summary>
    public StageId Stage { get; init; }

    /// <summary>Ticks between pressing a button and it taking effect. Hides some of the network delay.</summary>
    public int InputDelay { get; init; } = 2;

    /// <summary>The most ticks to run on guessed inputs before waiting for the real ones.</summary>
    public int MaxPrediction { get; init; } = 8;

    /// <summary>How long a player may be silent before being dropped.</summary>
    public int TimeoutMs { get; init; } = 3000;

    /// <summary>How long to wait for a player's first packet.</summary>
    public int StartGraceMs { get; init; } = 15000;
}
