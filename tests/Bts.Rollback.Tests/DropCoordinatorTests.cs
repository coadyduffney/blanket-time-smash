using Bts.Rollback;

namespace Bts.Rollback.Tests;

/// <summary>The drop protocol on its own, as seen by one player.</summary>
public class DropCoordinatorTests
{
    private const uint MatchId = 9;
    private const int TimeoutMs = 3000;

    private readonly long?[] _silentSince = new long?[5];
    private readonly int[] _lastTicks = [100, 101, 102, 103, 104];
    private long _nowMs;

    private DropCoordinator Create(int localPlayer) => new(MatchId, playerCount: 5, localPlayer, TimeoutMs);

    /// <summary>Makes a player one who was last heard just too long ago.</summary>
    private void Silence(int player) => _silentSince[player] = _nowMs - TimeoutMs;

    /// <summary>Lets time pass and returns the drop messages sent, leaving out repeats.</summary>
    private List<(int To, Packet Packet)> Run(DropCoordinator drops, int ms = 0, Action? beforeEach = null)
    {
        var sent = new List<(int To, Packet Packet)>();
        for (var end = _nowMs + ms; ; _nowMs += 10)
        {
            beforeEach?.Invoke();
            Assert.True(drops.Update(_nowMs, _silentSince, _lastTicks));
            foreach (var message in drops.ToSend)
            {
                if (!sent.Contains(message))
                    sent.Add(message);
            }

            if (_nowMs >= end)
                return sent;
        }
    }

    private static DropPrepare Prepare(byte target) => new(MatchId, target);
    private static DropAck Ack(byte target, int lastTick) => new(MatchId, target, lastTick);
    private static DropCommit Commit(byte target, int dropTick) => new(MatchId, target, dropTick);
    private static DropRequest Request(byte target) => new(MatchId, target);

    [Fact]
    public void ArbiterCommitsTheLowestTickOnceEveryoneHasAnswered()
    {
        var drops = Create(0);
        Silence(4);
        Assert.Equal(new (int, Packet)[] { (1, Prepare(4)), (2, Prepare(4)), (3, Prepare(4)) }, Run(drops));
        Assert.False(drops.AcceptsInputsFrom(4));

        drops.Receive(1, Ack(4, 90));
        drops.Receive(2, Ack(4, 80));
        Run(drops, 500);
        Assert.True(drops.IsActive(4));

        drops.Receive(3, Ack(4, 95));
        var sent = Run(drops);
        Assert.Equal(new (int, Packet)[] { (1, Commit(4, 81)), (2, Commit(4, 81)), (3, Commit(4, 81)), (4, Commit(4, 81)) }, sent);
        Assert.Equal(new[] { (4, 81) }, drops.ToApply);
        Assert.Equal(81, drops.DropTickOf(4));
    }

    [Fact]
    public void ArbitersOwnTickCounts()
    {
        var drops = Create(0);
        _lastTicks[4] = 70;
        Silence(4);
        Run(drops);
        for (var peer = 1; peer < 4; peer++)
            drops.Receive(peer, Ack(4, 90));
        Run(drops);

        Assert.Equal(71, drops.DropTickOf(4));
    }

    [Fact]
    public void PreparesAreRepeatedOnlyToThoseWhoHaveNotAnswered()
    {
        var drops = Create(0);
        Silence(4);
        Run(drops);
        drops.Receive(1, Ack(4, 90));
        _nowMs += 10;

        Assert.Equal(new (int, Packet)[] { (2, Prepare(4)), (3, Prepare(4)) }, Run(drops, 300));
    }

    [Fact]
    public void QuietPlayersAreNotWaitedForAndGoNext()
    {
        var drops = Create(0);
        Silence(4);
        Run(drops);
        drops.Receive(1, Ack(4, 90));
        drops.Receive(2, Ack(4, 90));
        Silence(3);
        var sent = Run(drops);

        Assert.False(drops.IsActive(4));
        Assert.Contains((1, Prepare(3)), sent);
        Assert.True(drops.IsActive(3));
    }

    [Fact]
    public void RequestsForAPlayerTheArbiterHearsMustContinue()
    {
        var drops = Create(0);
        Assert.Empty(Run(drops, 2_990, () => drops.Receive(2, Request(3))));

        // A second's pause is allowed, but no more.
        _nowMs += 1_001;
        Assert.Empty(Run(drops, 2_900, () => drops.Receive(2, Request(3))));
        _nowMs += 1_000;
        Assert.Contains((1, Prepare(3)), Run(drops, 0, () => drops.Receive(2, Request(3))));
    }

    [Theory] // Players 1 and 3 blame 2 and 4. Where the blame is mutual, the higher one goes.
    [InlineData(2, 3, false, 3)]
    [InlineData(2, 3, true, 3)]
    [InlineData(3, 2, false, 2)]
    [InlineData(3, 2, true, 3)]
    public void MutualBlameDropsTheHigherPlayer(int requester, int target, bool mutual, int dropped)
    {
        var drops = Create(0);
        var sent = Run(drops, 3_000, () =>
        {
            drops.Receive(requester, Request((byte)target));
            if (mutual)
                drops.Receive(target, Request((byte)requester));
        });

        Assert.Equal((1, Prepare((byte)dropped)), sent[0]);
    }

    [Fact]
    public void OfTwoBlamedPlayersTheHigherGoesFirst()
    {
        var drops = Create(0);
        var sent = Run(drops, 3_000, () =>
        {
            drops.Receive(1, Request(4));
            drops.Receive(3, Request(2));
        });

        Assert.Equal((1, Prepare(4)), sent[0]);
    }

    [Fact]
    public void DroppedPlayersAreIgnored()
    {
        var drops = Create(2);
        drops.Receive(0, Prepare(4));
        drops.Receive(0, Commit(4, 60));
        drops.Receive(4, Commit(2, 60));

        Assert.True(drops.Update(0, _silentSince, _lastTicks));
    }

    [Fact]
    public void RequestsGoToTheLowestPlayerStillHeard()
    {
        var drops = Create(3);
        Silence(0);
        Silence(4);
        Assert.Equal(new (int, Packet)[] { (1, Request(0)), (1, Request(4)) }, Run(drops));

        Silence(1);
        _nowMs += 250;
        Assert.Equal(new (int, Packet)[] { (2, Request(0)), (2, Request(1)), (2, Request(4)) }, Run(drops));
    }

    [Fact]
    public void OthersIgnoreRequests()
    {
        var drops = Create(1);
        Assert.Empty(Run(drops, 4_000, () => drops.Receive(2, Request(3))));

        // Nor do those requests count once player 1 becomes the arbiter and has dropped player 0.
        Silence(0);
        var sent = Run(drops, 1_000, () =>
        {
            drops.Receive(2, Request(3));
            for (var peer = 2; peer < 5; peer++)
                drops.Receive(peer, Ack(0, 90));
        });
        Assert.False(drops.IsActive(0));
        Assert.DoesNotContain((2, Prepare(3)), sent);
    }

    [Fact]
    public void OnlyTheArbitersPrepareIsAccepted()
    {
        var drops = Create(3);
        drops.Receive(1, Prepare(4));
        Assert.Empty(Run(drops));
        Assert.True(drops.AcceptsInputsFrom(4));

        drops.Receive(0, Prepare(4));
        Assert.Equal(new (int, Packet)[] { (0, Ack(4, 104)) }, Run(drops)[..1]);
        Assert.False(drops.AcceptsInputsFrom(4));
    }

    [Fact]
    public void OnlyTheAgreedArbitersCommitIsAccepted()
    {
        var drops = Create(3);
        drops.Receive(0, Commit(4, 50));
        Run(drops);
        Assert.True(drops.IsActive(4));

        drops.Receive(0, Prepare(4));
        drops.Receive(1, Commit(4, 50));
        Run(drops);
        Assert.True(drops.IsActive(4));

        drops.Receive(0, Commit(4, 60));
        Assert.Equal(new (int, Packet)[] { (4, Commit(4, 60)) }, Run(drops)); // The arbiter may not reach them.
        Assert.Equal(new[] { (4, 60) }, drops.ToApply);

        drops.Receive(0, Commit(4, 60));
        Run(drops);
        Assert.Empty(drops.ToApply);
    }

    [Fact]
    public void AnyActivePlayerCanSayThatWeAreOut()
    {
        var drops = Create(0);
        drops.Receive(3, Commit(0, 50));

        Assert.False(drops.Update(0, _silentSince, _lastTicks));
    }

    [Fact]
    public void AnswersForAPlayerAlreadyDroppedNameTheSameTick()
    {
        var drops = Create(2);
        drops.Receive(0, Prepare(4));
        drops.Receive(0, Commit(4, 60));
        Run(drops);

        Silence(0);
        drops.Receive(1, Prepare(4));
        Assert.Contains((1, Ack(4, 59)), Run(drops));
    }

    [Fact]
    public void NextArbiterRepeatsTheLastDropBeforeStartingAnother()
    {
        var drops = Create(1);
        drops.Receive(0, Prepare(4));
        drops.Receive(0, Commit(4, 60));
        Run(drops);

        Silence(0);
        Assert.Equal(new (int, Packet)[] { (2, Prepare(4)), (3, Prepare(4)) }, Run(drops));
        drops.Receive(2, Ack(4, 80));
        drops.Receive(3, Ack(4, 59));
        var sent = Run(drops);
        Assert.InRange(sent.IndexOf((2, Commit(4, 60))), 0, sent.IndexOf((2, Prepare(0))) - 1);
        Assert.Empty(drops.ToApply);
    }

    [Fact]
    public void NextArbiterFinishesAnAgreedDropBeforeStartingAnother()
    {
        // Player 0 may have told others to go ahead, so there is no way back even though 3 is still heard.
        var drops = Create(1);
        drops.Receive(0, Prepare(3));
        Run(drops);

        Silence(0);
        Assert.Contains((2, Prepare(3)), Run(drops));
    }

    [Fact]
    public void ArbiterRepeatsADropForSomeoneWhoMissedIt()
    {
        var drops = Create(0);
        Silence(4);
        Run(drops);
        for (var peer = 1; peer < 4; peer++)
            drops.Receive(peer, Ack(4, 90));
        Run(drops);

        drops.Receive(2, Request(4));
        Assert.Contains((2, Prepare(4)), Run(drops));
        for (var peer = 1; peer < 4; peer++)
            drops.Receive(peer, Ack(4, 90));
        Assert.Contains((2, Commit(4, 91)), Run(drops));
        Assert.Empty(drops.ToApply);
    }

    [Fact]
    public void PlayerBeingDroppedCannotBeTheArbiter()
    {
        var drops = Create(3);
        Silence(0);
        drops.Receive(1, Prepare(0));
        Run(drops);

        // Player 0 is back, but 1 is already dropping them.
        _silentSince[0] = null;
        drops.Receive(0, Prepare(4));
        Run(drops);
        Assert.True(drops.AcceptsInputsFrom(4));
    }

    [Fact]
    public void PlayerIsToldWhenTheirDropStalls()
    {
        // Player 0 came back just after 1 gave up on them, and before 2 and 3 did.
        var drops = Create(1);
        Silence(0);
        Run(drops);
        _silentSince[0] = null;

        Assert.DoesNotContain(Run(drops, 990), message => message.To == 0);
        Assert.Contains(Run(drops, 300), message => message is (0, DropCommit { Target: 0 }));
    }

    [Theory]
    [InlineData(new[] { 0, 1, 3, 4 }, new int[0], false)]
    [InlineData(new[] { 0, 1, 3 }, new[] { 4 }, false)]
    [InlineData(new[] { 0 }, new[] { 1, 3, 4 }, true)]
    [InlineData(new int[0], new[] { 0, 1, 3, 4 }, true)]
    public void LosingSeveralPlayersAtOnceMeansWeAreCutOff(int[] silent, int[] left, bool playsOn)
    {
        var drops = Create(2);
        foreach (var peer in silent)
            Silence(peer);
        foreach (var peer in left)
            drops.Receive(peer, new Leave(MatchId));

        Assert.Equal(playsOn, drops.Update(0, _silentSince, _lastTicks));
        if (playsOn)
            Assert.Equal(4, drops.ToApply.Count);
    }

    [Fact]
    public void GivesUpWhenNobodyDropsASilentPlayer()
    {
        // Player 1 still hears 0, and so ignores our requests.
        var drops = Create(2);
        Silence(0);
        Run(drops, 9_000);

        _nowMs = 9_001;
        Assert.False(drops.Update(_nowMs, _silentSince, _lastTicks));
    }

    [Fact]
    public void DoesNotGiveUpWhileDropsAreUnderWay()
    {
        var drops = Create(2);
        Silence(3);
        Silence(4);
        Run(drops, 6_000);
        drops.Receive(0, Prepare(4));
        Run(drops, 11_000);
        drops.Receive(0, Commit(4, 60));
        Run(drops, 1);
        drops.Receive(0, Prepare(3));
        Run(drops, 15_000);

        _nowMs += 1;
        Assert.False(drops.Update(_nowMs, _silentSince, _lastTicks));
    }

    [Theory, InlineData(false, 9_000), InlineData(true, 15_000)]
    public void ArbiterWaitsLongerIfAnyoneAnswers(bool isAnswered, int waitsMs)
    {
        var drops = Create(0);
        Silence(4);
        if (isAnswered)
        {
            Run(drops);
            drops.Receive(1, Ack(4, 90));
        }

        Run(drops, waitsMs);
        _nowMs += 1;
        Assert.False(drops.Update(_nowMs, _silentSince, _lastTicks));
    }

    [Fact]
    public void RepeatedPreparesDoNotKeepUsWaitingForever()
    {
        var drops = Create(2);
        Silence(4);
        Run(drops, 15_000, () => drops.Receive(0, Prepare(4)));

        _nowMs += 1;
        Assert.False(drops.Update(_nowMs, _silentSince, _lastTicks));
    }

    [Fact]
    public void SilenceThatEndsIsForgiven()
    {
        var drops = Create(2);
        Silence(0);
        Run(drops, 8_000);
        _silentSince[0] = null;
        Run(drops, 8_000);
        Silence(0);
        Run(drops, 8_000);
    }

    [Fact]
    public void NonsenseIsIgnored()
    {
        var drops = Create(0);
        Packet[] nonsense =
        [
            Request(0), Request(2), Request(5), Prepare(0), Prepare(2), Prepare(5), Ack(5, 1), Ack(3, 1), Commit(5, 1), Commit(3, 1),
        ];

        Assert.Empty(Run(drops, 4_000, () =>
        {
            foreach (var packet in nonsense)
                drops.Receive(2, packet);
        }));
        Assert.Empty(drops.ToApply);
    }
}
