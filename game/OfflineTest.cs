using Bts.Rollback;

namespace Bts.Game;

/// <summary>
/// Bots to play against, each with its own session, and a simulated bad connection between everyone.
/// Time only moves with <see cref="Update"/>, so a stalled window is not mistaken for a lost connection.
/// </summary>
internal sealed class OfflineTest
{
    public const int MaxBots = 7;
    private const int You = 0;

    /// <summary>Three updates take 50 ms, which is 60 per second.</summary>
    private static readonly int[] StepMs = [16, 17, 17];

    private readonly LoopbackNetwork _network;
    private readonly (int Player, SessionRunner Runner, BotInput Input)[] _bots;
    private int _steps;

    public OfflineTest(int botCount, uint seed)
    {
        var playerCount = botCount + 1;
        var networkSeed = unchecked((int)seed);
        _network = new LoopbackNetwork(playerCount, networkSeed) { OneWayMs = 50, JitterMs = 10, LossPercent = 2 };
        Config = new SessionConfig(playerCount, You, MatchId: seed, Seed: seed);
        Transport = _network.For(You);
        Names = ["You", .. Enumerable.Range(1, botCount).Select(bot => $"Bot {bot}")];
        _bots =
        [
            .. Enumerable.Range(1, botCount).Select(bot => (
                bot,
                new SessionRunner(new RollbackSession(Config with { LocalPlayer = bot }, _network.For(bot))),
                new BotInput(unchecked(networkSeed + bot)))),
        ];
    }

    /// <summary>The human player's place in the match.</summary>
    public SessionConfig Config { get; }
    public ITransport Transport { get; }
    public IReadOnlyList<string> Names { get; }

    /// <summary>Moves time and all the bots on by one tick, and returns the new time.</summary>
    public long Update()
    {
        _network.Advance(StepMs[_steps++ % StepMs.Length]);
        foreach (var (player, runner, input) in _bots)
            runner.Update(input.Next(runner.Session.Current.Fighters[player]), _network.NowMs);

        return _network.NowMs;
    }
}
