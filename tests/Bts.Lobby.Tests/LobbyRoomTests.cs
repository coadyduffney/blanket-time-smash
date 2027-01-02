using Bts.Rollback;
using Bts.Sim;

namespace Bts.Lobby.Tests;

public class LobbyRoomTests
{
    private readonly FakeLobby _lobby = new();
    private readonly List<(FakeLobby.Member Service, LobbyRoom Room)> _players = [];
    private readonly Random _random = new(1);
    private long _nowMs;

    [Fact]
    public void EveryoneSeesTheSameLobby()
    {
        Join(1, FighterKind.Anne, 3);
        Join(2, FighterKind.Moss, 5);
        Join(3, FighterKind.Meatball, 0);
        Run();

        Assert.Equal([(1, FighterKind.Anne, 3), (2, FighterKind.Moss, 5), (3, FighterKind.Meatball, 0)],
            Room(1).Seats.Select(seat => ((int)seat.Id, seat.Kind, (int)seat.Color)));
        AssertAllAgree();
        Assert.True(Room(1).IsHost);
        Assert.False(Room(2).IsHost);
    }

    [Fact]
    public void EveryoneGetsTheirOwnColor()
    {
        for (ulong id = 1; id <= 8; id++)
            Join(id, FighterKind.John, 2);
        Run();

        Assert.Equal(8, Room(1).Seats.Select(seat => seat.Color).Distinct().Count());
        Assert.Equal(2, Room(1).Mine.Color);
        AssertAllAgree();
    }

    [Fact]
    public void ChoicesReachEveryone()
    {
        JoinTwo();
        Room(2).Choose(FighterKind.Moss, 6);
        Assert.Equal((FighterKind.Moss, 6), (Room(2).Mine.Kind, Room(2).Mine.Color)); // At once.
        Run();

        Assert.Equal((FighterKind.Moss, 6), (Room(1).Seats[1].Kind, Room(1).Seats[1].Color));
        AssertAllAgree();
    }

    [Fact]
    public void TwoWhoWantTheSameColorAtOnceDoNotBothGetIt()
    {
        JoinTwo();
        Join(3, FighterKind.John, 3);
        Run();
        Room(2).Choose(FighterKind.John, 7);
        Room(3).Choose(FighterKind.John, 7);
        Run();

        Assert.Single(Room(1).Seats, seat => seat.Color == 7);
        AssertAllAgree();
    }

    [Fact]
    public void CannotTakeSomeoneElsesColor()
    {
        JoinTwo();
        Assert.True(Room(2).IsTaken(Room(1).Mine.Color));
        Room(2).Choose(FighterKind.Anne, Room(1).Mine.Color);
        Assert.Equal(FighterKind.John, Room(2).Mine.Kind);
    }

    [Fact]
    public void ThoseWhoChangeWhileReadyStayReady()
    {
        JoinTwo();
        Room(2).SetReady(true);
        Room(2).Choose(FighterKind.Moss, 6);
        Run();

        var seat = Room(1).Seats[1];
        Assert.Equal((FighterKind.Moss, 6, Presence.Ready), (seat.Kind, (int)seat.Color, seat.Presence));
        AssertAllAgree();
    }

    [Fact]
    public void NobodyChangesDuringAMatch()
    {
        JoinTwo();
        StartMatch();
        Room(2).Choose(FighterKind.Moss, 6);
        Assert.Equal(FighterKind.John, Room(2).Mine.Kind);
    }

    [Fact]
    public void OnlyTheHostSetsTheRules()
    {
        JoinTwo();
        Assert.Equal((4, 8), (Room(2).Lives, Room(2).Minutes));

        Room(2).SetRules(1, 1);
        Run();
        Assert.Equal((4, 8), (Room(1).Lives, Room(1).Minutes));

        Room(1).SetRules(99, 0);
        Run();
        Assert.Equal((LobbyRoom.MaxLives, 1), (Room(2).Lives, Room(2).Minutes));
    }

    [Fact]
    public void OnlyTheHostChoosesTheStage()
    {
        JoinTwo();
        Room(2).SetStage(StageId.Garage);
        Run();
        Assert.Equal((StageId.Fort, StageId.Fort), (Room(1).Stage, Room(2).Stage));

        Room(1).SetStage(StageId.Sauce);
        Run();
        Assert.Equal(StageId.Sauce, Room(2).Stage);
    }

    [Fact]
    public void RulesFollowTheNumberOfPlayersUntilTheHostChangesThem()
    {
        for (ulong id = 1; id <= 5; id++)
            Join(id, FighterKind.John, 0);
        Run();
        Assert.Equal(2, Room(5).Lives);
    }

    [Fact]
    public void StartsOnlyOnceEveryoneIsReady()
    {
        Join(1, FighterKind.John, 0);
        Run();
        Assert.False(Room(1).CanStart); // Nobody to fight.

        Join(2, FighterKind.Anne, 1);
        Assert.False(Room(1).CanStart);
        Run();
        Assert.False(Room(1).CanStart);

        Room(2).SetReady(true);
        Run();
        Assert.False(Room(1).CanStart); // The host has to choose too.

        Room(1).SetReady(true);
        Run();
        Assert.True(Room(1).CanStart);
        Assert.False(Room(2).CanStart);
        Assert.True(Room(2).IsEveryoneReady); // So everyone can see it.

        Join(3, FighterKind.Moss, 2);
        Assert.False(Room(1).CanStart); // Not even before anything is known of the third.
        Assert.False(Room(2).IsEveryoneReady);
    }

    [Fact]
    public void EveryoneStartsTheSameMatch()
    {
        JoinTwo();
        Room(1).SetRules(3, 5);
        Room(1).SetStage(StageId.Bog);
        StartMatch();

        var host = Room(1).Match!;
        var guest = Room(2).Match!;
        Assert.Equal((host.MatchId, host.Seed, host.Rules), (guest.MatchId, guest.Seed, guest.Rules));
        Assert.Equal(host.Seats, guest.Seats);
        Assert.Equal(new MatchRules(3, 5 * 3600, MatchRules.StartCountdown), guest.Rules);
        Assert.Equal((StageId.Bog, StageId.Bog), (host.Stage, guest.Stage));
        Assert.True(_lobby.IsPlaying);
        Assert.All(Room(1).Seats, seat => Assert.Equal(Presence.Playing, seat.Presence));
    }

    [Fact]
    public void AStartThatGotLostIsRepeated()
    {
        JoinTwo();
        Room(1).SetReady(true);
        Room(2).SetReady(true);
        Run();
        _lobby.IsDeaf = true;
        Room(1).Start(_random);
        Run(ticks: 30);
        Assert.Null(Room(2).Match);

        _lobby.IsDeaf = false;
        Run();
        Assert.NotNull(Room(2).Match);
    }

    [Fact]
    public void ThoseWhoReturnEarlyAreNotPulledBackIn()
    {
        JoinTwo();
        StartMatch();
        Room(2).Return();
        Run(ticks: 600);

        Assert.Null(Room(2).Match);
        Assert.False(Room(1).CanStart);
    }

    [Fact]
    public void ASecondMatchStartsFromTheSameLobby()
    {
        JoinTwo();
        StartMatch();
        var first = Room(1).Match!.MatchId;

        Room(1).Return();
        Run();
        Assert.False(_lobby.IsPlaying);
        Assert.False(Room(1).CanStart); // The other still looks at the results.

        Room(2).Return();
        Run();
        StartMatch();
        Assert.Equal(Room(1).Match!.MatchId, Room(2).Match!.MatchId);
        Assert.NotEqual(first, Room(2).Match!.MatchId);
    }

    [Fact]
    public void SomeoneElseCanHostAfterTheHostLeaves()
    {
        JoinTwo();
        Join(3, FighterKind.Moss, 4);
        Room(1).SetRules(7, 3);
        Room(1).SetStage(StageId.Garage);
        Run();
        Leave(1);
        Run();

        Assert.True(Room(2).IsHost);
        Assert.Equal([2ul, 3ul], Room(3).Seats.Select(seat => seat.Id));
        Assert.Equal((7, 3, StageId.Garage), (Room(3).Lives, Room(3).Minutes, Room(3).Stage));
        Room(2).SetReady(true);
        Room(3).SetReady(true);
        Run();
        Room(2).Start(_random);
        Run();
        Assert.Equal([2ul, 3ul], Room(3).Match!.Seats.Select(seat => seat.Id));
    }

    [Fact]
    public void TheLobbyOpensAgainWhenTheHostLeftDuringTheMatch()
    {
        JoinTwo();
        Join(3, FighterKind.Moss, 4);
        Run();
        StartMatch();
        Leave(1);
        Run();
        Assert.True(_lobby.IsPlaying);

        Room(2).Return();
        Run();
        Assert.False(_lobby.IsPlaying);
    }

    [Fact]
    public void OnlyTheHostIsBelieved()
    {
        JoinTwo();
        Join(3, FighterKind.Moss, 4);
        Run();
        var fake = new StartMessage(9, 9, Wire.ToRules(1, 1), StageId.Fort, [new(2, FighterKind.John, 0), new(3, FighterKind.John, 1)]);
        _players[2].Service.Send(2, Channel.Lobby, fake.Write(), reliable: true);
        _players[2].Service.Send(2, Channel.Lobby, new StateMessage(null, StageId.Fort, []).Write(), reliable: true);
        Room(2).Update(_nowMs);

        Assert.Null(Room(2).Match);
        Assert.Equal(3, Room(2).Seats.Count);
    }

    /// <summary>The whole way from a lobby to a match that ends the same for all, with real sessions.</summary>
    [Fact]
    public void PlaysAMatchOverTheLobby()
    {
        JoinTwo();
        Join(3, FighterKind.Moss, 4);
        Run();
        Room(1).SetRules(1, 1);
        StartMatch();
        var sessions = _players.Select(player =>
        {
            var match = player.Room.Match!;
            var ids = match.Seats.Select(seat => seat.Id).ToArray();
            var config = new SessionConfig(ids.Length, Array.IndexOf(ids, player.Service.LocalId), match.MatchId, match.Seed)
            {
                Rules = match.Rules, Kinds = [.. match.Seats.Select(seat => seat.Kind)],
            };
            return new RollbackSession(config, new MatchTransport(player.Service, ids));
        }).ToArray();

        for (var tick = 0; tick < 3700 + MatchRules.StartCountdown; tick++)
        {
            _nowMs += tick % 3 == 0 ? 16 : 17;
            for (var i = 0; i < sessions.Length; i++)
            {
                _players[i].Room.Update(_nowMs);
                var stick = (sbyte)((tick / 40 + i) % 3 * 60 - 60);
                sessions[i].Update(new InputFrame(stick, 0, tick % 25 < 3 ? Buttons.Attack : Buttons.None), _nowMs);
            }
        }

        Assert.All(sessions, session =>
        {
            Assert.Equal(EndReason.None, session.EndReason);
            Assert.True(session.Current.HasEnded);
            Assert.Equal(sessions[0].Current.EndTick, session.Current.EndTick);
            Assert.Equal(FighterKind.Moss, session.Current.Fighters[2].Kind);
        });
    }

    private LobbyRoom Room(ulong id) => _players.Find(player => player.Service.LocalId == id).Room;

    private void Join(ulong id, FighterKind kind, int color)
    {
        var service = _lobby.Add(id);
        _players.Add((service, new LobbyRoom(service, kind, color)));
    }

    private void JoinTwo()
    {
        Join(1, FighterKind.John, 0);
        Join(2, FighterKind.John, 1);
        Run();
    }

    private void Leave(ulong id)
    {
        var player = _players.Find(player => player.Service.LocalId == id);
        _lobby.Remove(player.Service);
        _players.Remove(player);
    }

    private void StartMatch()
    {
        foreach (var (_, room) in _players)
            room.SetReady(true);
        Run();
        Room(_players[0].Service.Owner).Start(_random);
        Run();
    }

    private void Run(int ticks = 60)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            _nowMs += 17;
            foreach (var (_, room) in _players)
                room.Update(_nowMs);
        }
    }

    private void AssertAllAgree()
    {
        foreach (var (service, room) in _players)
        {
            Assert.Equal(Room(1).Seats, room.Seats);
            Assert.Equal(room.Mine, room.Seats.Single(seat => seat.Id == service.LocalId));
        }
    }
}
