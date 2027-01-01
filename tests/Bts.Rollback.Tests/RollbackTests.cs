using Bts.Rollback;
using Bts.Sim;

namespace Bts.Rollback.Tests;

/// <summary>Whole matches, with a session for every player.</summary>
public class RollbackTests
{
    [Fact]
    public void PerfectNetworkStaysInSync()
    {
        var harness = new SessionHarness(players: 2, oneWayMs: 0, jitterMs: 0, loss: 0, seed: 1);
        harness.RunMs(10_000);
        harness.AssertInSync();
    }

    [Theory, InlineData(2), InlineData(4), InlineData(8)]
    public void BadNetworkStaysInSync(int players)
    {
        var harness = new SessionHarness(players, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 2);
        harness.RunMs(60_000);
        harness.AssertInSync();
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(10, 20, 400)]
    public void ExtremeSettingsStayInSync(int inputDelay, int maxPrediction, int oneWayMs)
    {
        var harness = new SessionHarness(4, oneWayMs, jitterMs: 0, loss: 0, seed: 3, inputDelay, maxPrediction);
        harness.RunMs(20_000);
        harness.AssertMatchesPlainSimulation();
    }

    [Fact]
    public void WrongPredictionRollsBack()
    {
        var harness = new SessionHarness(players: 2, oneWayMs: 50, jitterMs: 0, loss: 0, seed: 4);
        var rolledBack = 0;
        var updates = 0;
        harness.RunMs(5_000, () =>
        {
            updates++;
            if (harness.Session(0).LastRollbackTicks > 0)
                rolledBack++;
        });

        // Inputs are held for several ticks, so most predictions are right.
        Assert.InRange(rolledBack, 1, updates / 2);
    }

    [Fact]
    public void MatchesPlainSimulation()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 5);
        harness.RunMs(20_000);
        harness.AssertMatchesPlainSimulation();
    }

    [Fact]
    public void ShortFreezeStaysInSync()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 6);
        harness.RunMs(5_000);
        harness.Pause(2);
        harness.RunMs(500);
        Assert.Equal(StepResult.Waiting, harness.LastResult(0));

        harness.Resume(2);
        harness.RunMs(15_000);
        harness.AssertMatchesPlainSimulation();
    }

    [Fact]
    public void SaysWhoIsHoldingUpTheMatch()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 8);
        harness.RunMs(5_000);
        Assert.Null(harness.Session(0).WaitingFor);

        harness.Pause(2);
        harness.RunMs(500);
        Assert.Equal(2, harness.Session(0).WaitingFor);

        harness.Resume(2);
        harness.RunMs(1_000);
        Assert.Null(harness.Session(0).WaitingFor);
    }

    [Fact]
    public void LongFreezeAtTheLargestSettingsStaysInSync()
    {
        var harness = new SessionHarness(
            players: 4, oneWayMs: 200, jitterMs: 10, loss: 2, seed: 9, inputDelay: 10, maxPrediction: 20);
        harness.RunMs(5_000);
        harness.Pause(1);
        harness.RunMs(2_000);
        Assert.Equal(StepResult.Waiting, harness.LastResult(0));

        harness.Resume(1);
        harness.RunMs(15_000);
        harness.AssertMatchesPlainSimulation();
    }

    [Fact]
    public void WaitsAtPredictionLimit()
    {
        var harness = new SessionHarness(players: 2, oneWayMs: 50, jitterMs: 0, loss: 0, seed: 7);
        harness.RunMs(1_000);
        harness.Network.CutLink(0, 1);

        // Stays under the 3000 ms after which a silent player may be dropped.
        harness.RunMs(2_400, () =>
        {
            Assert.InRange(PredictedTicks(harness.Session(0)), 0, 8);
            Assert.InRange(PredictedTicks(harness.Session(1)), 0, 8);
        });

        for (var peer = 0; peer < 2; peer++)
        {
            Assert.Equal(8, PredictedTicks(harness.Session(peer)));
            Assert.Equal(StepResult.Waiting, harness.LastResult(peer));
            Assert.Equal(EndReason.None, harness.Session(peer).EndReason);
        }
    }

    private static int PredictedTicks(RollbackSession session) => session.Current.Tick - 1 - session.ConfirmedTick;

    [Fact]
    public void IgnoresPacketsFromAnotherMatch()
    {
        var harness = new SessionHarness(players: 2, oneWayMs: 50, jitterMs: 0, loss: 0, seed: 8);
        var inputs = new InputFrame[64];
        Array.Fill(inputs, new InputFrame(37, 0, Buttons.Attack));

        // These cover the next tick player 0 needs, so only the match ID keeps them out.
        harness.RunMs(5_000, () =>
        {
            var firstTick = Math.Max(0, harness.Session(0).ConfirmedTick - 10);
            var stale = new InputPacket(SessionHarness.MatchId + 1, 0, -1, 0, 0, -1, 0, firstTick, inputs);
            harness.Network.For(1).Send(0, Packets.Write(stale), reliable: true);
        });

        harness.AssertMatchesPlainSimulation();
    }
}
