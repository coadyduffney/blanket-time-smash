using System.Collections.Concurrent;
using Bts.Rollback;

namespace Bts.Rollback.Tests;

/// <summary>Matches with several overlapping faults. The seed decides everything.</summary>
public class RandomFaultTests
{
    [Fact]
    public void SampleOfFaultsEndsWell() => AssertAllEndWell(firstSeed: 1, count: 120);

    internal static void AssertAllEndWell(int firstSeed, int count)
    {
        var problems = new ConcurrentBag<string>();
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = 3 };
        Parallel.For(firstSeed, firstSeed + count, parallel, seed =>
        {
            var match = new FaultyMatch(seed);
            try
            {
                match.Play();
            }
            catch (Exception e)
            {
                problems.Add($"{match.Story}: {e.Message}");
            }
        });

        Assert.True(problems.IsEmpty, $"{problems.Count} bad matches\n{string.Join("\n", problems)}");
    }

    private sealed class FaultyMatch
    {
        private readonly Random _random;
        private readonly int _players;
        private readonly SessionHarness _harness;
        private readonly Dictionary<int, long> _resumeAtMs = [];
        private readonly HashSet<int> _left = [];

        /// <summary>Everyone who left, froze or had a link cut.</summary>
        private readonly HashSet<int> _faulty = [];

        public FaultyMatch(int seed)
        {
            _random = new Random(seed);
            _players = _random.Next(2, 9);
            var isLarge = _random.Next(2) == 0;
            var oneWayMs = _random.Next(isLarge ? 250 : 120);
            var jitterMs = _random.Next(isLarge ? 100 : 60);
            var loss = _random.Next(isLarge ? 25 : 15);
            Story = $"Seed {seed}: {_players} players, {(isLarge ? "10/20" : "2/8")}, {oneWayMs}+{jitterMs} ms, {loss}%";
            _harness = new SessionHarness(
                _players, oneWayMs, jitterMs, loss, seed, isLarge ? 10 : 2, isLarge ? 20 : 8);
        }

        /// <summary>What happened, for finding the cause of a failure.</summary>
        public string Story { get; private set; }

        public void Play()
        {
            Run(2_000);
            for (var faults = _random.Next(1, 4); faults > 0; faults--)
            {
                AddFault();
                Run(_random.Next(3) == 0 ? _random.Next(2_800, 3_500) : _random.Next(5_000));
            }

            Run(45_000);
            AssertEveryoneIsDoneOrPlaying();
        }

        private void AddFault()
        {
            var a = _random.Next(_players);
            var b = (a + 1 + _random.Next(_players - 1)) % _players;
            Story += $", at {_harness.Network.NowMs} ";
            _faulty.Add(a);
            switch (_random.Next(5))
            {
                case 0:
                    _harness.Network.Cut(a);
                    Story += $"cut {a}";
                    break;
                case 1:
                    _harness.Network.CutLink(a, b);
                    _faulty.Add(b);
                    Story += $"cut {a}-{b}";
                    break;
                case 2:
                    _harness.Network.CutOneWay(a, b);
                    _faulty.Add(b);
                    Story += $"cut {a}->{b}";
                    break;
                case 3:
                    _harness.Session(a).Leave();
                    _left.Add(a);
                    Story += $"{a} leaves";
                    break;
                case 4:
                    var ms = _random.Next(2) == 0 ? _random.Next(2_700, 3_600) : _random.Next(500, 6_000);
                    _harness.Pause(a);
                    _resumeAtMs[a] = _harness.Network.NowMs + ms;
                    Story += $"{a} freezes for {ms}";
                    break;
            }
        }

        private void Run(int ms)
        {
            for (; ms > 0; ms -= 50)
            {
                _harness.RunMs(50);
                foreach (var (peer, resumeAtMs) in _resumeAtMs.ToArray())
                {
                    if (_harness.Network.NowMs < resumeAtMs)
                        continue;
                    _harness.Resume(peer);
                    _resumeAtMs.Remove(peer);
                }
            }
        }

        /// <summary>Broken links can split a match, so each group that still plays is checked on its own.</summary>
        private void AssertEveryoneIsDoneOrPlaying()
        {
            var everyone = Enumerable.Range(0, _players).ToArray();
            Assert.All(everyone, peer => Assert.NotEqual(EndReason.Desync, _harness.Session(peer).EndReason));

            var playing = everyone
                .Where(peer => !_left.Contains(peer) && _harness.Session(peer).EndReason == EndReason.None).ToArray();

            // A player with no fault only loses the match if everyone else fell silent at once.
            var healthy = everyone.Except(_faulty).ToHashSet();
            if (healthy.Count >= 2)
                Assert.Subset(playing.ToHashSet(), healthy);
            var before = playing.ToDictionary(peer => peer, peer => _harness.Session(peer).Current.Tick);
            Run(2_000);
            Assert.All(playing, peer => Assert.InRange(_harness.Session(peer).Current.Tick - before[peer], 100, 130));

            foreach (var peer in playing)
            {
                var group = everyone.Where(_harness.Session(peer).IsActive).ToArray();
                Assert.Subset(playing.ToHashSet(), group.ToHashSet());
                if (group.Length == _players)
                    _harness.AssertMatchesPlainSimulation();
                else
                    _harness.AssertSurvivorsPlayOn(group, minTicksAfterDrop: 100);
            }
        }
    }
}
