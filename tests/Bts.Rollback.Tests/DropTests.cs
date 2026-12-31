using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

/// <summary>Whole matches in which players leave, freeze or lose their connection.</summary>
public class DropTests
{
    /// <summary>Half a minute of play, less the time taken to notice and agree.</summary>
    private const int MostOfThirtySeconds = 1_500;

    private static SessionHarness Match(int players, int seed = 20)
    {
        var harness = new SessionHarness(players, oneWayMs: 50, jitterMs: 10, loss: 2, seed);
        harness.RunMs(5_000);
        return harness;
    }

    private static int[] Everyone(int players, params int[] except) =>
        Enumerable.Range(0, players).Except(except).ToArray();

    [Theory, InlineData(0), InlineData(3)] // 0 is the host and arbiter.
    public void MatchContinuesAfterDrop(int dropped)
    {
        var harness = Match(players: 4);
        harness.Network.Cut(dropped);
        harness.RunMs(33_500);

        harness.AssertSurvivorsPlayOn(Everyone(4, dropped), MostOfThirtySeconds);
    }

    [Fact]
    public void TwoPlayersDropTogether()
    {
        var harness = Match(players: 8);
        harness.Network.Cut(0);
        harness.Network.Cut(5);
        harness.RunMs(33_500);

        harness.AssertSurvivorsPlayOn(Everyone(8, 0, 5), MostOfThirtySeconds);
    }

    [Theory, InlineData(0), InlineData(2)]
    public void LeaveDropsWithoutTimeout(int leaver)
    {
        var harness = Match(players: 4);
        harness.Session(leaver).Leave();
        harness.RunMs(500);
        foreach (var peer in Everyone(4, leaver))
            Assert.False(harness.Session(peer).IsActive(leaver));
        Assert.Equal(StepResult.Ended, harness.LastResult(leaver));
        Assert.Equal(EndReason.None, harness.Session(leaver).EndReason);

        harness.RunMs(30_000);
        harness.AssertSurvivorsPlayOn(Everyone(4, leaver), MostOfThirtySeconds);
    }

    [Theory, InlineData(0), InlineData(2)]
    public void DroppedPlayerIsTold(int dropped)
    {
        var harness = Match(players: 4);
        harness.Network.Cut(dropped);
        harness.RunMs(4_000);

        Assert.Equal(StepResult.Ended, harness.LastResult(dropped));
        Assert.Equal(EndReason.LostConnection, harness.Session(dropped).EndReason);
    }

    [Theory] // With neither player the arbiter, and with one of them the arbiter.
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    public void OneBrokenLinkDropsOnePlayer(int a, int b)
    {
        var harness = Match(players: 4);
        harness.Network.CutLink(a, b);
        harness.RunMs(37_000);

        harness.AssertSurvivorsPlayOn(Everyone(4, b), MostOfThirtySeconds);
        Assert.Equal(EndReason.LostConnection, harness.Session(b).EndReason);
    }

    [Fact]
    public void PlayersTheArbiterCannotReachAreToldByTheOthers()
    {
        // Players 2 and 3 still hear each other, but must not play on as a second match.
        var harness = Match(players: 5);
        harness.Network.CutLink(0, 2);
        harness.Network.CutLink(0, 3);
        harness.RunMs(4_000);
        Assert.Equal(EndReason.LostConnection, harness.Session(2).EndReason);
        Assert.Equal(EndReason.LostConnection, harness.Session(3).EndReason);

        harness.RunMs(30_000);
        harness.AssertSurvivorsPlayOn([0, 1, 4], MostOfThirtySeconds);
    }

    [Theory] // Player 0 is the arbiter.
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    public void LinkThatFailsOneWayDropsOnePlayer(int from, int to)
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var harness = Match(players: 4, seed);
            harness.Network.CutOneWay(from, to);
            harness.RunMs(25_000);

            var survivors = Everyone(4)
                .Where(peer => harness.Session(peer).EndReason == EndReason.None).ToArray();
            Assert.Equal(3, survivors.Length);
            harness.AssertSurvivorsPlayOn(survivors, minTicksAfterDrop: 500);
        }
    }

    [Fact]
    public void LinkThatFailsOneWayBetweenTwoLeavesOnePlaying()
    {
        var harness = Match(players: 2);
        harness.Network.CutOneWay(0, 1);
        harness.RunMs(33_500);

        harness.AssertSurvivorsPlayOn([1], MostOfThirtySeconds);
        Assert.Equal(EndReason.LostConnection, harness.Session(0).EndReason);
    }

    [Fact]
    public void OnlyTheCutOffPlayerGivesUpWhenItHoldsUpOtherDrops()
    {
        // The arbiter waits for player 3, who cannot hear it, before it can drop 6 and then 5.
        for (var seed = 1; seed <= 5; seed++)
        {
            var harness = Match(players: 7, seed);
            harness.Network.CutOneWay(0, 3);
            harness.Network.Cut(5);
            harness.Network.Cut(6);
            harness.RunMs(30_000);

            harness.AssertSurvivorsPlayOn([0, 1, 2, 4], minTicksAfterDrop: 500);
            Assert.Equal(EndReason.LostConnection, harness.Session(3).EndReason);
        }
    }

    [Theory] // Player 1 cannot hear the arbiter, tries to take over, and holds up the drop of player 3.
    [InlineData(-1_500)]
    [InlineData(200)]
    [InlineData(1_500)]
    [InlineData(2_900)]
    [InlineData(3_100)]
    public void NobodyElseGivesUpWhateverTheOrderOfFaults(int linkFailsAfterMs)
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var harness = Match(players: 5, seed);
            void FailLink() => harness.Network.CutOneWay(0, 1);
            void Lose3() => harness.Network.Cut(3);
            (linkFailsAfterMs < 0 ? FailLink : (Action)Lose3)();
            harness.RunMs(Math.Abs(linkFailsAfterMs));
            (linkFailsAfterMs < 0 ? (Action)Lose3 : FailLink)();
            harness.RunMs(30_000);

            // One of the two at the ends of the broken link has to go.
            var goes = harness.Session(1).EndReason == EndReason.None ? 0 : 1;
            harness.AssertSurvivorsPlayOn(Everyone(5, goes, 3), minTicksAfterDrop: 500);
        }
    }

    [Fact]
    public void NobodyElseGivesUpWhenTheNextArbiterIsNotHeardByAll()
    {
        // Player 1 starts by repeating the drop of 4, and player 6 cannot hear it.
        for (var seed = 1; seed <= 5; seed++)
        {
            var harness = new SessionHarness(players: 7, oneWayMs: 75, jitterMs: 2, loss: 3, seed);
            harness.RunMs(2_000);
            harness.Session(4).Leave();
            harness.RunMs(3_000);
            harness.Network.Cut(0);
            harness.RunMs(2_050);
            harness.Network.CutOneWay(1, 6);
            harness.RunMs(30_000);

            harness.AssertSurvivorsPlayOn([1, 2, 3, 5], minTicksAfterDrop: 500);
        }
    }

    [Fact]
    public void ArbiterReturningDuringAnotherDropDoesNotSpoilTheMatch()
    {
        // The arbiter freezes just as it is dropping player 6, and the next one finishes that differently.
        var harness = new SessionHarness(7, 229, 98, 8, seed: 12733, inputDelay: 10, maxPrediction: 20);
        harness.RunMs(2_000);
        harness.Network.CutLink(6, 0);
        harness.RunMs(3_250);
        harness.Pause(0);
        harness.RunMs(3_050);
        harness.Session(3).Leave();
        harness.RunMs(1_450);
        harness.Resume(0);
        harness.RunMs(20_000);

        Assert.Equal(EndReason.LostConnection, harness.Session(0).EndReason);
        harness.AssertSurvivorsPlayOn([1, 2, 4, 5], minTicksAfterDrop: 600);
    }

    [Fact]
    public void ArbiterReturningAfterAnotherDropDoesNotEndAsDesync()
    {
        var harness = new SessionHarness(5, 203, 42, 12, seed: 16243, inputDelay: 10, maxPrediction: 20);
        harness.RunMs(2_000);
        harness.Network.CutLink(1, 4);
        harness.RunMs(4_500);
        harness.Pause(0);
        harness.RunMs(3_350);
        harness.Session(3).Leave();
        harness.RunMs(600);
        harness.Resume(0);
        harness.RunMs(20_000);

        Assert.Equal(EndReason.LostConnection, harness.Session(0).EndReason);
        harness.AssertSurvivorsPlayOn([1, 2], minTicksAfterDrop: 600);
    }

    [Fact]
    public void NextArbiterReturningDuringTwoDropsDoesNotSpoilTheMatch()
    {
        var harness = new SessionHarness(7, 124, 53, 14, seed: 11399, inputDelay: 10, maxPrediction: 20);
        harness.RunMs(2_000);
        harness.Network.Cut(0);
        harness.RunMs(3_300);
        harness.Pause(1);
        harness.RunMs(2_700);
        harness.Network.Cut(2);
        harness.RunMs(3_100);
        harness.Resume(1);
        harness.RunMs(20_000);

        Assert.Equal(EndReason.LostConnection, harness.Session(1).EndReason);
        harness.AssertSurvivorsPlayOn([3, 4, 5, 6], minTicksAfterDrop: 600);
    }

    [Theory, InlineData(0), InlineData(1)]
    public void SurvivorOfTwoStaysInMatch(int dropped)
    {
        var harness = Match(players: 2);
        harness.Network.Cut(dropped);
        harness.RunMs(33_500);

        harness.AssertSurvivorsPlayOn([1 - dropped], MostOfThirtySeconds);
    }

    [Theory, InlineData(2, 0), InlineData(2, 1), InlineData(4, 0), InlineData(4, 2)]
    public void LongFreezeEndsOnlyThatPlayersMatch(int players, int frozen)
    {
        var harness = Match(players);
        harness.Pause(frozen);
        harness.RunMs(4_000);
        harness.Resume(frozen);
        harness.RunMs(100);
        Assert.Equal(EndReason.LostConnection, harness.Session(frozen).EndReason);

        harness.RunMs(30_000);
        harness.AssertSurvivorsPlayOn(Everyone(players, frozen), MostOfThirtySeconds);
    }

    [Fact]
    public void PlayerWhoFrozeDuringAnotherDropLostTheirConnection()
    {
        // The return is swept across the moment when the others drop first player 4 and then player 3.
        for (var freezeMs = 3_000; freezeMs <= 3_400; freezeMs += 10)
        {
            var harness = new SessionHarness(5, oneWayMs: 80, jitterMs: 40, loss: 5, seed: freezeMs);
            harness.RunMs(2_000);
            harness.Network.Cut(4);
            harness.RunMs(2_500);
            harness.Pause(3);
            harness.RunMs(freezeMs);
            harness.Resume(3);
            harness.RunMs(10_000);

            var returned = harness.Session(3).EndReason;
            Assert.True(returned is EndReason.LostConnection or EndReason.None, $"{returned} after {freezeMs} ms.");
            harness.AssertSurvivorsPlayOn(
                returned == EndReason.None ? [0, 1, 2, 3] : [0, 1, 2], minTicksAfterDrop: 300);
        }
    }

    [Theory] // The others give up on the player at slightly different moments, some perhaps not at all.
    [InlineData(0)]
    [InlineData(2)]
    public void FreezeOfAboutTheTimeoutNeverHangsTheMatch(int frozen)
    {
        var dropped = 0;
        var kept = 0;
        for (var freezeMs = 2_800; freezeMs <= 3_300; freezeMs += 20)
        {
            var harness = new SessionHarness(4, oneWayMs: 50, jitterMs: 40, loss: 30, seed: freezeMs);
            harness.RunMs(3_000);
            harness.Pause(frozen);
            harness.RunMs(freezeMs);
            harness.Resume(frozen);
            harness.RunMs(20_000);

            if (harness.Session(frozen).EndReason == EndReason.None)
            {
                kept++;
                harness.AssertMatchesPlainSimulation();
            }
            else
            {
                dropped++;
                Assert.Equal(EndReason.LostConnection, harness.Session(frozen).EndReason);
                harness.AssertSurvivorsPlayOn(Everyone(4, frozen), minTicksAfterDrop: 600);
            }
        }

        Assert.True(dropped >= 5 && kept >= 5, $"Dropped {dropped} times and kept {kept} times.");
    }

    [Theory] // The next arbiter is 1, which either has the commit or has to learn of it.
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    public void NextArbiterFinishesAHalfDeliveredDrop(params int[] reached)
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var harness = Match(players: 6, seed);
            harness.Network.Cut(5);
            var committed = false;
            var cut = false;
            harness.RunMs(4_000, () =>
            {
                if (!committed && !harness.Session(0).IsActive(5))
                {
                    committed = true;
                    foreach (var peer in Everyone(5, [0, .. reached]))
                        harness.Network.CutLink(0, peer);
                }
                else if (!cut && reached.All(peer => !harness.Session(peer).IsActive(5)))
                {
                    cut = true;
                    harness.Network.Cut(0);
                    foreach (var peer in Everyone(5, 0))
                        Assert.Equal(!reached.Contains(peer), harness.Session(peer).IsActive(5));
                }
            });
            Assert.True(cut);

            var firstTick = harness.Session(0).DropTickOf(5);
            harness.RunMs(16_000);
            harness.AssertSurvivorsPlayOn([1, 2, 3, 4], minTicksAfterDrop: 600);
            Assert.Equal(firstTick, harness.Session(1).DropTickOf(5));
        }
    }

    [Theory, InlineData(0), InlineData(3)]
    public void PlayerWhoNeverConnectsIsDropped(int missing)
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 21);
        harness.Network.Cut(missing);
        harness.RunMs(14_900);
        foreach (var peer in Everyone(4, missing))
        {
            Assert.True(harness.Session(peer).IsActive(missing));
            Assert.Equal(StepResult.Waiting, harness.LastResult(peer));
        }

        harness.RunMs(31_000);
        harness.AssertSurvivorsPlayOn(Everyone(4, missing), MostOfThirtySeconds);
        Assert.Equal(2, harness.AgreedDropTick(missing, Everyone(4, missing)));
    }

    [Fact]
    public void PlayersLeaveOneAfterAnother()
    {
        var harness = Match(players: 8);
        foreach (var leaver in new[] { 0, 6, 1 })
        {
            harness.Session(leaver).Leave();
            harness.RunMs(3_000);
        }

        harness.RunMs(10_000);
        harness.AssertSurvivorsPlayOn(Everyone(8, 0, 6, 1), minTicksAfterDrop: 600);
    }

    [Fact]
    public void LastPlayerPlaysOnWhenAllTheOthersLeave()
    {
        var harness = Match(players: 4);
        foreach (var leaver in new[] { 0, 1, 3 })
            harness.Session(leaver).Leave();
        harness.RunMs(10_000);

        harness.AssertSurvivorsPlayOn([2], minTicksAfterDrop: 500);
    }

    [Fact]
    public void LeavingTwiceIsHarmless()
    {
        var harness = Match(players: 3);
        harness.Session(1).Leave();
        harness.Session(1).Leave();
        harness.RunMs(10_000);

        harness.AssertSurvivorsPlayOn([0, 2], minTicksAfterDrop: 500);
    }

    [Fact]
    public void LeavingAfterTheEndKeepsTheReason()
    {
        var harness = Match(players: 3);
        harness.Network.Cut(1);
        harness.RunMs(4_000);
        harness.Session(1).Leave();
        harness.RunMs(100);

        Assert.Equal(StepResult.Ended, harness.LastResult(1));
        Assert.Equal(EndReason.LostConnection, harness.Session(1).EndReason);
    }

    [Theory] // Two links break at different times, so that player 1 gets as far past player 2 as it can.
    [InlineData(2, 8)]
    [InlineData(10, 20)]
    public void DeepestRollbackIsRestored(int inputDelay, int maxPrediction)
    {
        var harness = new SessionHarness(
            players: 4, oneWayMs: 0, jitterMs: 0, loss: 0, seed: 22, inputDelay, maxPrediction);
        harness.RunMs(5_000);
        harness.Network.CutLink(2, 3);
        var deepest = 0;
        harness.RunMs(20_000, () => deepest = Math.Max(deepest, harness.Session(1).LastRollbackTicks));

        Assert.Equal(2 * maxPrediction + inputDelay, deepest);
        harness.AssertSurvivorsPlayOn([0, 1, 2], minTicksAfterDrop: 600);
    }

    [Fact]
    public void SlowPlayerDoesNotHoldTheOthersBackOnceDropped()
    {
        var harness = new SessionHarness(players: 3, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 23);
        harness.SetSpeed(2, 80);
        harness.RunMs(5_000);
        harness.Network.Cut(2);
        harness.RunMs(4_000);

        var before = harness.Session(0).Current.Tick;
        harness.RunMs(10_000);
        Assert.InRange(harness.Session(0).Current.Tick - before, 588, 610);
        harness.AssertSurvivorsPlayOn([0, 1], minTicksAfterDrop: 500);
    }

    [Fact]
    public void MismatchAfterADropIsStillFound()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 0, jitterMs: 0, loss: 0, seed: 24);
        harness.RunMs(5_000);
        harness.Network.Cut(1);
        harness.RunMs(6_000);
        harness.AssertSurvivorsPlayOn([0, 2, 3], minTicksAfterDrop: 100);

        // Unlike damage, falls are never reset.
        harness.Session(2).Current.Fighters[0].Falls++;
        harness.RunMs(2_000);
        foreach (var peer in Everyone(4, 1))
            Assert.Equal(EndReason.Desync, harness.Session(peer).EndReason);
    }

    [Theory]
    [InlineData(2, 8, 60)]
    [InlineData(10, 20, 150)]
    public void DropsAgreeWhateverTheTiming(int inputDelay, int maxPrediction, int oneWayMs)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            Check(4, [0], seed, harness => harness.Network.Cut(0));
            Check(4, [3], seed, harness => harness.Network.Cut(3));
            Check(4, [2], seed, harness => harness.Network.CutLink(1, 2));
            Check(4, [1], seed, harness => harness.Session(1).Leave());
            Check(8, [0, 5], seed, harness =>
            {
                harness.Network.Cut(0);
                harness.Network.Cut(5);
            });
        }

        void Check(int players, int[] dropped, int seed, Action<SessionHarness> fault)
        {
            var harness = new SessionHarness(
                players, oneWayMs, jitterMs: 40, loss: 5, seed, inputDelay, maxPrediction);
            harness.RunMs(1_500 + seed * 17);
            fault(harness);
            harness.RunMs(10_000);
            harness.AssertSurvivorsPlayOn(Everyone(players, dropped), minTicksAfterDrop: 150);
        }
    }
}
