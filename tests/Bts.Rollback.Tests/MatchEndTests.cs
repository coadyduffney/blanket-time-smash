using Bts.Sim;

namespace Bts.Rollback.Tests;

public class MatchEndTests
{
    [Fact]
    public void EveryoneAgreesOnTheEndOverABadNetwork()
    {
        var harness = new SessionHarness(
            4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 3, rules: new MatchRules(9, Ticks: 900));
        harness.RunMs(20_000);
        harness.AssertMatchesPlainSimulation();
        for (var peer = 0; peer < 4; peer++)
        {
            var state = harness.Session(peer).Current;
            Assert.Equal(899, state.EndTick);
            Assert.Equal(
                Enumerable.Range(0, 4).Select(player => Standings.PlaceOf(harness.Session(0).Current, player)),
                Enumerable.Range(0, 4).Select(player => Standings.PlaceOf(state, player)));
        }
    }

    [Fact]
    public void WhoeverIsLeftWhenTheOthersLeaveWins()
    {
        var harness = new SessionHarness(3, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 3, rules: new MatchRules(4, 0));
        harness.RunMs(2_000);
        harness.Session(1).Leave();
        harness.RunMs(2_000);
        Assert.False(harness.Session(0).Current.HasEnded);
        harness.Session(2).Leave();
        harness.RunMs(2_000);
        var state = harness.Session(0).Current;
        Assert.True(state.HasEnded);
        Assert.Equal(1, Standings.PlaceOf(state, 0));
    }
}
