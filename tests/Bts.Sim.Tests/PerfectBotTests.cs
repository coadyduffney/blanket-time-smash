using System.Diagnostics;
using Bts.Game;
using Xunit.Abstractions;

namespace Bts.Sim.Tests;

public class PerfectBotTests(ITestOutputHelper output)
{
    private const int InputDelay = 2;
    private const int Minute = 3600;

    private sealed record Result(int[] Falls, int[] OwnFaults, int[] HitsTaken, Dictionary<Motion, int> Motions, Dictionary<MoveId, int> Moves, double MsPerTick);

    /// <summary>Plays a match in which each side's inputs arrive after the input delay, as they do in the game.</summary>
    private static Result Play(int ticks, params Func<MatchState, InputFrame>[] players) =>
        Play(ticks, [], players);

    private static Result Play(
        int ticks, FighterKind[] kinds, Func<MatchState, InputFrame>[] players, StageId stage = default)
    {
        var state = MatchState.Create(2, 1, default, kinds, stage);
        var delayed = new Queue<InputFrame[]>();
        for (var i = 0; i < InputDelay; i++)
            delayed.Enqueue(new InputFrame[2]);
        int[] falls = new int[2], faults = new int[2], hits = new int[2], lastHit = [-1, -1];
        var motions = new Dictionary<Motion, int>();
        var moves = new Dictionary<MoveId, int>();
        var clock = Stopwatch.StartNew();
        for (var tick = 0; tick < ticks; tick++)
        {
            delayed.Enqueue([players[0](state), players[1](state)]);
            Simulation.Step(state, delayed.Dequeue());
            for (var i = 0; i < 2; i++)
            {
                ref var fighter = ref state.Fighters[i];
                if (fighter.HitTick == tick) { hits[i]++; lastHit[i] = tick; }
                // Taking the ledge from someone who needs it is as good as a hit.
                var isBelow = !fighter.Grounded && fighter.Pos.Y < default(Fix);
                if (isBelow && state.Fighters[1 - i].Motion is (Motion.LedgeHang or Motion.LedgeClimb or Motion.LedgeRoll or Motion.LedgeAttack))
                    lastHit[i] = tick;
                if (fighter.FallTick == tick)
                {
                    falls[i]++;
                    if (lastHit[i] < 0 || tick - lastHit[i] > 240) faults[i]++;
                }
                if (fighter.SwingTick == tick) moves[fighter.Move] = moves.GetValueOrDefault(fighter.Move) + 1;
                if (fighter.MotionTicks == 0) motions[fighter.Motion] = motions.GetValueOrDefault(fighter.Motion) + 1;
            }
        }
        return new Result(falls, faults, hits, motions, moves, clock.Elapsed.TotalMilliseconds / ticks);
    }

    private static Func<MatchState, InputFrame> Perfect(int self, int seed) =>
        new PerfectBot(self, InputDelay, seed).Next;

    private void Report(string name, Result r) => output.WriteLine(
        $"{name}: falls {string.Join("-", r.Falls)}, own faults {string.Join("-", r.OwnFaults)}, hits taken {string.Join("-", r.HitsTaken)}, "
        + $"{r.MsPerTick:F2} ms/tick, {string.Join(" ", r.Motions.OrderByDescending(m => m.Value).Select(m => $"{m.Key}:{m.Value}"))} "
        + string.Join(" ", r.Moves.OrderByDescending(m => m.Value).Select(m => $"{m.Key}:{m.Value}")));

    [Fact]
    public void TwoOfThemPutUpAFight()
    {
        var results = new Result[4];
        Parallel.For(0, results.Length, seed =>
            results[seed] = Play(
                Minute, [], [Perfect(0, seed), Perfect(1, seed + 100)], StageId.ThreeAm)); // Where 20XX takes place.

        foreach (var result in results)
        {
            Report("match", result);
            Assert.True(result.HitsTaken.Sum() >= 10, "They hardly fight.");
        }

        Assert.True(results.Sum(r => r.Falls.Sum()) >= 4, "Nobody gets knocked out.");
        Assert.True(results.Sum(r => r.OwnFaults.Sum()) <= 1, "They fall off by themselves.");
        Assert.All(
            new[] { Motion.Dash, Motion.JumpSquat, Motion.AirDodge, Motion.HeavyLanding, Motion.Hold },
            motion => Assert.Contains(results, r => r.Motions.ContainsKey(motion)));
        Assert.All(
            new[] { MoveId.NeutralSpecial, MoveId.SideSpecial, MoveId.UpSpecial, MoveId.DownSpecial },
            move => Assert.Contains(results, r => r.Moves.ContainsKey(move)));
    }

    /// <summary>Nobody can tech right after pressing shield for something else, so that does not count as a miss.</summary>
    [Fact]
    public void TheyNeverMissATechOrACancel()
    {
        int techs = 0, cancels = 0;
        var missed = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 4, seed =>
        {
            var state = MatchState.Create(2, 1, stage: StageId.ThreeAm);
            for (var i = 0; i < 2; i++) state.Fighters[i].Damage = 60; // So that they get knocked down from the start.
            Func<MatchState, InputFrame>[] players = [Perfect(0, seed), Perfect(1, seed + 100)];
            var delayed = new Queue<InputFrame[]>([new InputFrame[2], new InputFrame[2]]);
            var lockedUntil = new int[2];
            for (var tick = 0; tick < Minute; tick++)
            {
                delayed.Enqueue([players[0](state), players[1](state)]);
                Simulation.Step(state, delayed.Dequeue());
                for (var i = 0; i < 2; i++)
                {
                    ref var fighter = ref state.Fighters[i];
                    // The bot can only react once what it chose before has happened.
                    if (fighter.HitTick >= tick - InputDelay) lockedUntil[i] = tick + Math.Max(fighter.TechLockout, InputDelay) + 2;
                    if (fighter.TechTick == tick) Interlocked.Increment(ref techs);
                    if (fighter.DownTick == tick && tick > lockedUntil[i]) missed.Add($"{seed}: tech at {tick}");
                    if (fighter.LandTick != tick || fighter.Motion != Motion.AttackLanding) continue;
                    if (fighter.CancelTick == tick) Interlocked.Increment(ref cancels);
                    else if (fighter.LandingLag != Moves.Get(MoveId.UpSpecial).Landing) missed.Add($"{seed}: cancel at {tick}");
                }
            }
        });
        output.WriteLine($"{techs} techs, {cancels} cancels, missed {string.Join(", ", missed)}");
        Assert.Empty(missed);
        Assert.True(techs > 0 && cancels > 0);
    }

    /// <summary>Two equally good players, so that neither character is hopeless against the other.</summary>
    [Theory, InlineData(FighterKind.Meatball), InlineData(FighterKind.Anne), InlineData(FighterKind.Moss), InlineData(FighterKind.Drill), InlineData(FighterKind.Bert), InlineData(FighterKind.Lollzy)]
    public void EveryoneIsAMatchForJohn(FighterKind kind)
    {
        var results = new Result[6];
        Parallel.For(0, results.Length, seed => results[seed] = Play(
            Minute, [FighterKind.John, kind], [Perfect(0, seed + 50), Perfect(1, seed + 150)]));

        foreach (var result in results)
            Report($"John-{kind}", result);
        int john = results.Sum(r => r.Falls[0]), theirs = results.Sum(r => r.Falls[1]);
        Assert.True(john >= 2 && theirs >= 2, $"John fell {john} times and {kind} {theirs} times.");
        Assert.True(results.Sum(r => r.OwnFaults[1]) <= 1, $"{kind} falls off without being hit.");
    }

    [Fact]
    public void ItBeatsARandomPlayerEasily()
    {
        var random = new Random(5);
        var held = InputFrame.Neutral;
        InputFrame RandomPlayer(MatchState state)
        {
            if (state.Tick % 10 == 0)
                held = new InputFrame((sbyte)(random.Next(-1, 2) * 100), 0, (Buttons)random.Next(4));
            return held;
        }

        var result = Play(Minute / 2, Perfect(0, 1), RandomPlayer);
        Report("against random", result);
        Assert.True(result.Falls[1] >= 2);
        Assert.True(result.HitsTaken[1] >= 5 * Math.Max(1, result.HitsTaken[0]));
    }
}
