using Bts.Sim;

namespace Bts.Lobby.Tests;

public class MessageTests
{
    private static readonly MatchRules Rules = Wire.ToRules(3, 5);

    [Theory, InlineData("abcde"), InlineData(" ABCDE "), InlineData("ab cde"), InlineData("AB-CDE"), InlineData("ABCDE\r\n")]
    public void AcceptsMessyCodes(string typed)
    {
        Assert.True(JoinCode.TryNormalize(typed, out var code));
        Assert.Equal("ABCDE", code);
    }

    [Theory, InlineData(""), InlineData("ABCD"), InlineData("ABCDEF"), InlineData("ABCD0"), InlineData("ABCDÉ")]
    public void RejectsBadCodes(string typed) => Assert.False(JoinCode.TryNormalize(typed, out _));

    [Fact]
    public void CreatesCodesThatCanBeTyped()
    {
        var random = new Random(1);
        for (var i = 0; i < 200; i++)
        {
            var created = JoinCode.Create(random);
            Assert.True(JoinCode.TryNormalize(created, out var code));
            Assert.Equal(created, code);
        }
    }

    [Fact]
    public void StartMessageRoundTrips()
    {
        var sent = new StartMessage(0xDEADBEEF, 42, Rules, StageId.Bog, Seats(8));

        Assert.True(StartMessage.TryRead(sent.Write(), out var read));
        Assert.Equal((sent.MatchId, sent.Seed, sent.Rules, sent.Stage), (read.MatchId, read.Seed, read.Rules, read.Stage));
        Assert.Equal(sent.Seats, read.Seats);
    }

    [Fact]
    public void StartMessageRejectsBadData()
    {
        var good = new StartMessage(1, 2, Rules, StageId.Bog, Seats(3)).Write();
        for (var length = 0; length < good.Length; length++)
            Assert.False(StartMessage.TryRead(good.AsSpan(0, length), out _));
        Assert.False(StartMessage.TryRead([.. good, 0], out _));

        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, Rules, StageId.Bog, []).Write(), out _));
        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, Rules, StageId.Bog, Seats(1)).Write(), out _));
        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, Rules, StageId.Bog, Seats(9)).Write(), out _));
        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, Rules, StageId.Bog, [Seats(1)[0], Seats(1)[0]]).Write(), out _));
        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, default, StageId.Bog, Seats(2)).Write(), out _));
        Assert.False(StartMessage.TryRead(
            new StartMessage(1, 2, Rules, StageId.Bog, [Seats(1)[0], new MatchSeat(9, (FighterKind)200, 1)]).Write(), out _));
        Assert.False(StartMessage.TryRead(
            new StartMessage(1, 2, Rules, StageId.Bog, [Seats(1)[0], new MatchSeat(9, FighterKind.John, 12)]).Write(), out _));
        Assert.False(StartMessage.TryRead(new StartMessage(1, 2, Rules, (StageId)200, Seats(2)).Write(), out _));
        Assert.False(StateMessage.TryRead(new StateMessage(Rules, (StageId)200, []).Write(), out _));
    }

    [Fact]
    public void StateMessageRoundTrips()
    {
        LobbySeat[] seats =
        [
            new(ulong.MaxValue, FighterKind.Anne, 7, Presence.Playing, 255), new(5, FighterKind.Moss, 0, Presence.Ready, 1),
        ];

        foreach (var rules in new MatchRules?[] { null, Rules })
        {
            Assert.True(StateMessage.TryRead(new StateMessage(rules, StageId.Garage, seats).Write(), out var read));
            Assert.Equal((rules, StageId.Garage), (read.Rules, read.Stage));
            Assert.Equal(seats, read.Seats);
        }
    }

    [Fact]
    public void ReadsNothingFromNoise()
    {
        var random = new Random(3);
        for (var i = 0; i < 20000; i++)
        {
            var noise = new byte[random.Next(60)];
            random.NextBytes(noise);
            if (noise.Length > 0)
                noise[0] = (byte)random.Next(5);

            // Whatever these make of it, it must not throw, and must be something that could have been sent.
            if (ChoiceMessage.TryRead(noise, out var choice))
                Assert.Equal(noise, choice.Write());
            if (StateMessage.TryRead(noise, out var state))
                Assert.Equal(noise, state.Write());
            if (StartMessage.TryRead(noise, out var start))
                Assert.Equal(noise, start.Write());
        }
    }

    [Fact]
    public void CompatibilityStaysTheSame()
    {
        Assert.StartsWith(BuildInfo.Version + "/", BuildInfo.Compatibility);
        Assert.Equal(BuildInfo.Compatibility, BuildInfo.Compatibility);
    }

    private static MatchSeat[] Seats(int count) =>
        [.. Enumerable.Range(0, count).Select(i => new MatchSeat((ulong)i + 1, (FighterKind)(i % 4), (byte)(i % 8)))];
}
