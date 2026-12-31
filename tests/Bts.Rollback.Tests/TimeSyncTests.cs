using Bts.Rollback;

namespace Bts.Rollback.Tests;

public class TimeSyncTests
{
    [Theory]
    [InlineData(10, 6, 0, true)]
    [InlineData(10, 7, 0, false)]
    [InlineData(10, 10, -4, true)]
    [InlineData(10, 6, 4, false)] // Both see the other behind: that is network delay, not a lead.
    [InlineData(6, 10, 0, false)]
    [InlineData(0, int.MaxValue, 127, false)]
    public void SkipsAtALeadOfTwo(int localTick, int remoteTick, int remoteAdvantage, bool skips)
    {
        var sync = new TimeSync(playerCount: 2);
        sync.Record(1, localTick, remoteTick, (sbyte)remoteAdvantage);

        Assert.Equal(skips, sync.ShouldSkip(localTick));
    }

    [Fact]
    public void SkipsAtMostOncePerTenTicks()
    {
        var sync = new TimeSync(playerCount: 2);
        sync.Record(1, localTick: 50, remoteTick: 40, 0);

        var skippedAt = Enumerable.Range(50, 25).Where(sync.ShouldSkip);
        Assert.Equal(new[] { 50, 60, 70 }, skippedAt);
    }

    [Theory, InlineData(1), InlineData(2)]
    public void TheLargestLeadCounts(int slowPeer)
    {
        var sync = new TimeSync(playerCount: 4);
        sync.Record(1, localTick: 20, remoteTick: slowPeer == 1 ? 10 : 30, 0);
        sync.Record(2, localTick: 20, remoteTick: slowPeer == 2 ? 10 : 30, 0);

        Assert.True(sync.ShouldSkip(20));
    }

    [Fact]
    public void PeersNeverHeardFromDoNotCount()
    {
        var sync = new TimeSync(playerCount: 3);
        Assert.False(sync.ShouldSkip(500));

        sync.Record(1, localTick: 500, remoteTick: 500, 0);
        Assert.False(sync.ShouldSkip(500));
    }

    [Fact]
    public void OnlyOlderPacketsAreIgnored()
    {
        var sync = new TimeSync(playerCount: 2);
        sync.Record(1, localTick: 20, remoteTick: 20, 0);
        sync.Record(1, localTick: 20, remoteTick: 10, 0);
        Assert.False(sync.ShouldSkip(20));

        // A waiting peer sends the same tick again and again.
        sync.Record(1, localTick: 24, remoteTick: 20, 0);
        Assert.True(sync.ShouldSkip(24));
    }

    [Fact]
    public void AdvantageIsClampedAndZeroBeforeContact()
    {
        var sync = new TimeSync(playerCount: 2);
        Assert.Equal(0, sync.AdvantageOver(1, localTick: 500));

        sync.Record(1, localTick: 500, remoteTick: 497, 0);
        Assert.Equal(3, sync.AdvantageOver(1, localTick: 500));
        Assert.Equal(127, sync.AdvantageOver(1, localTick: 900));
        Assert.Equal(-128, sync.AdvantageOver(1, localTick: 0));
    }

    [Fact]
    public void ForgottenPeersDoNotCount()
    {
        var sync = new TimeSync(playerCount: 2);
        sync.Record(1, localTick: 50, remoteTick: 40, 0);
        sync.Forget(1);

        Assert.False(sync.ShouldSkip(50));
        Assert.Equal(0, sync.AdvantageOver(1, localTick: 50));
    }

    [Theory, InlineData(2), InlineData(4), InlineData(8)]
    public void RunsAtFullSpeed(int players)
    {
        var harness = new SessionHarness(players, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 14);
        harness.RunMs(3_000);
        var before = Enumerable.Range(0, players).Select(peer => harness.Session(peer).Current.Tick).ToArray();
        harness.RunMs(30_000);

        for (var peer = 0; peer < players; peer++)
            Assert.InRange(harness.Session(peer).Current.Tick - before[peer], 1_800 * 98 / 100, 1_810);
    }

    [Fact]
    public void FastPlayerSlowsDown()
    {
        var harness = new SessionHarness(players: 2, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 10);
        harness.SetSpeed(0, 102);
        harness.RunMs(3_000);

        var largestLead = 0;
        harness.RunMs(60_000, () =>
        {
            var lead = harness.Session(0).Current.Tick - harness.Session(1).Current.Tick;
            largestLead = Math.Max(largestLead, Math.Abs(lead));
        });

        Assert.InRange(largestLead, 0, 3);
        harness.AssertInSync();
    }

    [Fact]
    public void TwoSecondFreezeRecovers()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 11);
        harness.RunMs(5_000);
        harness.Pause(3);
        harness.RunMs(2_000);
        Assert.Equal(StepResult.Waiting, harness.LastResult(0));

        harness.Resume(3);
        harness.RunMs(15_000);
        harness.AssertMatchesPlainSimulation();
        for (var peer = 0; peer < 3; peer++)
        {
            var lead = harness.Session(peer).Current.Tick - harness.Session(3).Current.Tick;
            Assert.InRange(lead, -3, 3);
        }
    }

    [Fact]
    public void WaitsForSlowLoader()
    {
        var harness = new SessionHarness(players: 4, oneWayMs: 50, jitterMs: 10, loss: 2, seed: 12);
        harness.Pause(2);
        harness.RunMs(8_000);
        Assert.Equal(StepResult.Waiting, harness.LastResult(0));

        harness.Resume(2);
        harness.RunMs(15_000);
        harness.AssertMatchesPlainSimulation();
    }
}
