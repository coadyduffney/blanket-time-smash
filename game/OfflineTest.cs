using Bts.Rollback;
using Bts.Sim;

namespace Bts.Game;

/// <summary>
/// Bots to play against or to watch, each with its own session, and a simulated connection between everyone.
/// Time only moves with <see cref="Update"/>, so a stalled window is not mistaken for a lost connection.
/// </summary>
internal sealed class OfflineTest
{
    public const int MaxBots = 7;
    private const int You = 0;

    /// <summary>Three updates take 50 ms, which is 60 per second.</summary>
    private static readonly int[] StepMs = [16, 17, 17];

    private readonly LoopbackNetwork _network;
    private readonly (SessionRunner Runner, Func<MatchState, InputFrame> ChooseInput)[] _bots;
    private int _steps;

    private OfflineTest(
        uint seed, LoopbackNetwork network, IReadOnlyList<string> names,
        Func<int, SessionConfig, Func<MatchState, InputFrame>> createBot)
    {
        _network = network;
        Config = new SessionConfig(names.Count, You, MatchId: seed, Seed: seed)
        {
            Rules = MatchRules.Standard(names.Count),
        };
        Transport = network.For(You);
        Names = names;
        _bots =
        [
            .. Enumerable.Range(1, names.Count - 1).Select(bot => (
                new SessionRunner(new RollbackSession(Config with { LocalPlayer = bot }, network.For(bot))),
                createBot(bot, Config))),
        ];
    }

    /// <summary>The place in the match that belongs to this PC.</summary>
    public SessionConfig Config { get; }
    public ITransport Transport { get; }
    public IReadOnlyList<string> Names { get; }

    /// <summary>Plays for this PC until the person at it takes over. Null if they play from the start.</summary>
    public Func<MatchState, InputFrame>? Autopilot { get; private init; }

    /// <summary>You against bots that press buttons at random, over a bad connection.</summary>
    public static OfflineTest WithRandomBots(int botCount, uint seed)
    {
        var networkSeed = unchecked((int)seed);
        return new OfflineTest(
            seed,
            new LoopbackNetwork(botCount + 1, networkSeed) { OneWayMs = 50, JitterMs = 10, LossPercent = 2 },
            ["You", .. Enumerable.Range(1, botCount).Select(bot => $"Bot {bot}")],
            (bot, _) =>
            {
                var input = new BotInput(unchecked(networkSeed + bot));
                return state => input.Next(state.Fighters[bot]);
            });
    }

    /// <summary>Two perfect bots against each other, without any delay that would blunt their reactions.</summary>
    public static OfflineTest TwentyXx(uint seed)
    {
        var botSeed = unchecked((int)seed);
        return new OfflineTest(
            seed, new LoopbackNetwork(2, botSeed), ["Bot 1", "Bot 2"],
            (bot, config) => new PerfectBot(bot, config.InputDelay, botSeed).Next)
        {
            Autopilot = new PerfectBot(You, new SessionConfig(2, You, seed, seed).InputDelay, unchecked(botSeed + 1)).Next,
        };
    }

    /// <summary>Moves time and all the bots on by one tick, and returns the new time.</summary>
    public long Update()
    {
        _network.Advance(StepMs[_steps++ % StepMs.Length]);
        foreach (var (runner, chooseInput) in _bots)
        {
            if (!runner.HasStopped)
                runner.Update(chooseInput(runner.Session.Current), _network.NowMs);
        }

        return _network.NowMs;
    }
}
