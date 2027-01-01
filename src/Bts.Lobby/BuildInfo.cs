using System.Globalization;
using Bts.Sim;

namespace Bts.Lobby;

/// <summary>Tells which copies of the game can play together.</summary>
public static class BuildInfo
{
    public const string Version = "0.1.0";

    /// <summary>Raise this when the packets or lobby messages change.</summary>
    private const int Protocol = 2;

    private const int TrialTicks = 900;

    private static readonly Lazy<string> LazyCompatibility = new(
        () => string.Create(CultureInfo.InvariantCulture, $"{Version}/{Protocol}/{RunTrial():x16}"));

    /// <summary>
    /// The same in two copies of the game only if their fights go the same way. Nobody has to remember to raise
    /// a number when a move changes, and two copies that would drift apart never get to play each other.
    /// </summary>
    public static string Compatibility => LazyCompatibility.Value;

    /// <summary>Plays 15 seconds on every stage with every character and made-up inputs, and sums up how it went.</summary>
    private static ulong RunTrial()
    {
        var kinds = new FighterKind[BoxRules.MaxPlayers];
        for (var i = 0; i < kinds.Length; i++)
            kinds[i] = (FighterKind)(i % Enum.GetValues<FighterKind>().Length);

        var random = 1u;
        ulong sum = 0;
        foreach (var stage in Enum.GetValues<StageId>())
        {
            var state = MatchState.Create(kinds.Length, seed: 1, default, kinds, stage);
            var inputs = new InputFrame[kinds.Length];
            for (var tick = 0; tick < TrialTicks; tick++)
            {
                for (var player = 0; player < inputs.Length; player++)
                {
                    // The system's Random may change between versions of .NET, so this has its own.
                    random = unchecked(random * 1664525 + 1013904223);
                    if (random >> 29 == 0)
                        inputs[player] = ToInput(random >> 8);
                }

                Simulation.Step(state, inputs);
                if (tick % 60 == 59)
                    sum = unchecked(sum * 31 + state.Checksum());
            }
        }

        return sum;
    }

    private static InputFrame ToInput(uint bits)
    {
        var x = (sbyte)((int)(bits % 3 - 1) * BoxRules.StickRange);
        var y = (sbyte)((int)(bits / 3 % 3 - 1) * BoxRules.StickRange);
        var button = (Buttons)(1 << (int)(bits / 9 % 8)) & Buttons.Playable; // Sometimes none.
        return new InputFrame(x, y, button);
    }
}
