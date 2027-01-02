using Bts.Sim;

namespace Bts.Lobby;

/// <summary>
/// What happens in an open lobby: everyone chooses a fighter and gets ready, and the host sets the rules and
/// the stage, and starts. Players tell the host what they want, and the host tells everyone how things are. Both repeat
/// themselves, so a lost message or a new host only costs a moment.
/// </summary>
public sealed class LobbyRoom(ILobbyService service, FighterKind kind, int color)
{
    public const int MinPlayers = 2;
    public const int MaxLives = 9;
    public const int MaxMinutes = 20;

    /// <summary>How many colours there are: more than a full lobby has players. Keep in step with <c>Seating.Colors</c>.</summary>
    public const int Colors = 12;

    private const int RepeatMs = 500;
    private const int StartRepeatMs = 250;
    private const int StartRepeatForMs = 5000;

    /// <summary>In the order in which they joined. Everyone keeps this, in case they become the host.</summary>
    private readonly List<LobbySeat> _seats = [];

    private ChoiceMessage _mine = new(kind, (byte)color, Presence.Choosing, 0);
    private MatchRules? _rules;
    private ulong _knownOwner;
    private bool? _toldPlaying;

    private long _nowMs;
    private long _sentMs = long.MinValue / 2;
    private bool _hasNews = true;

    private uint _lastMatchId;
    private long _startedMs;
    private long _startSentMs;

    /// <summary>The match this player is in, until <see cref="Return"/>.</summary>
    public StartMessage? Match { get; private set; }

    public bool IsHost => service.Owner == service.LocalId;

    public ulong HostId => service.Owner;

    /// <summary>Everyone who has said what they want, in the order in which they joined.</summary>
    public IReadOnlyList<LobbySeat> Seats => _seats;

    /// <summary>What this player wants, even before the host knows.</summary>
    public LobbySeat Mine => new(service.LocalId, _mine.Kind, _mine.Color, _mine.Presence, _mine.Revision);

    public MatchRules Rules => _rules ?? MatchRules.Standard(Math.Max(MinPlayers, _seats.Count));

    /// <summary>Where the next match takes place.</summary>
    public StageId Stage { get; private set; }

    public int Lives => Rules.Lives;
    public int Minutes => Wire.MinutesOf(Rules);

    /// <summary>Whether someone else has the colour.</summary>
    public bool IsTaken(int color) => _seats.Exists(seat => seat.Color == color && seat.Id != service.LocalId);

    /// <summary>Whether everyone has chosen, the host too, and there is someone to fight.</summary>
    public bool IsEveryoneReady =>
        Match is null && _seats.Count >= MinPlayers && _seats.Count == service.Members.Count
        && _seats.TrueForAll(seat => seat.Presence == Presence.Ready);

    public bool CanStart => IsHost && IsEveryoneReady;

    /// <summary>Chooses a fighter and a colour. Someone who is ready stays ready.</summary>
    public void Choose(FighterKind kind, int color)
    {
        if (_mine.Presence != Presence.Playing && !IsTaken(color))
            Change(_mine with { Kind = kind, Color = (byte)color });
    }

    public void SetReady(bool isReady)
    {
        if (Match is null)
            Change(_mine with { Presence = isReady ? Presence.Ready : Presence.Choosing });
    }

    /// <summary>Changes the rules, within limits. Only for the host.</summary>
    public void SetRules(int lives, int minutes)
    {
        if (!IsHost)
            return;

        _rules = Wire.ToRules(Math.Clamp(lives, 1, MaxLives), Math.Clamp(minutes, 1, MaxMinutes));
        _hasNews = true;
    }

    /// <summary>Changes where the next match takes place. Only for the host.</summary>
    public void SetStage(StageId stage)
    {
        if (!IsHost || stage == Stage)
            return;

        Stage = stage;
        _hasNews = true;
    }

    /// <summary>Starts a match for everyone in the lobby, if <see cref="CanStart"/>.</summary>
    public void Start(Random random)
    {
        if (!CanStart)
            return;

        uint matchId;
        do
            matchId = (uint)random.NextInt64(1, uint.MaxValue);
        while (matchId == _lastMatchId);

        _startedMs = _nowMs;
        Enter(new StartMessage(
            matchId, (uint)random.NextInt64(uint.MaxValue), Rules, Stage,
            [.. _seats.Select(seat => new MatchSeat(seat.Id, seat.Kind, seat.Color))]));
        SendStart();
    }

    /// <summary>Back from the match to the lobby, where the others may still be playing.</summary>
    public void Return()
    {
        Match = null;
        Change(_mine with { Presence = Presence.Choosing });
    }

    /// <summary>Call this once per tick while the lobby is open, also during a match.</summary>
    public void Update(long nowMs)
    {
        _nowMs = nowMs;
        if (service.Owner != _knownOwner)
        {
            _knownOwner = service.Owner;
            _toldPlaying = null;
            _hasNews = true;
        }

        var left = _seats.RemoveAll(seat => !service.Members.Contains(seat.Id));
        _hasNews |= left > 0 && IsHost;

        ReadMessages();
        if (IsHost)
            Accept(service.LocalId, _mine);

        // Without a match, what still comes in belongs to one that is over, or to one we hear of in a moment.
        while (Match is null && service.TryReceive(Channel.Match, out _, out _))
        {
        }

        if (_hasNews || nowMs - _sentMs >= RepeatMs)
            SendNews();
        if (IsHost && Match is not null && nowMs - _startedMs < StartRepeatForMs && nowMs - _startSentMs >= StartRepeatMs)
            SendStart();
        if (IsHost && _toldPlaying != Match is not null)
        {
            _toldPlaying = Match is not null;
            service.SetPlaying(Match is not null);
        }
    }

    private void Change(ChoiceMessage choice)
    {
        if (choice == _mine)
            return;

        _mine = choice with { Revision = unchecked((byte)(_mine.Revision + 1)) };
        _hasNews = true;
    }

    private void ReadMessages()
    {
        while (service.TryReceive(Channel.Lobby, out var member, out var data))
        {
            if (IsHost)
            {
                if (ChoiceMessage.TryRead(data, out var choice))
                    Accept(member, choice);
            }
            else if (member != service.Owner)
            {
                continue;
            }
            else if (StateMessage.TryRead(data, out var state))
            {
                Follow(state);
            }
            else if (StartMessage.TryRead(data, out var start) && Match is null && start.MatchId != _lastMatchId
                && Array.Exists(start.Seats, seat => seat.Id == service.LocalId))
            {
                Enter(start);
            }
        }
    }

    private void Enter(StartMessage start)
    {
        Match = start;
        _lastMatchId = start.MatchId;
        Change(_mine with { Presence = Presence.Playing });
    }

    /// <summary>As the host, gives a player what they want. Only a colour can be refused.</summary>
    private void Accept(ulong member, ChoiceMessage choice)
    {
        var index = _seats.FindIndex(seat => seat.Id == member);
        if (index < 0 && _seats.Count == BoxRules.MaxPlayers)
            return;

        var color = choice.Color;
        if (_seats.Exists(seat => seat.Color == color && seat.Id != member))
            color = index >= 0 ? _seats[index].Color : FirstFreeColor();

        var seat = new LobbySeat(member, choice.Kind, color, choice.Presence, choice.Revision);
        if (index < 0)
            _seats.Add(seat);
        else if (_seats[index] == seat)
            return;
        else
            _seats[index] = seat;

        if (member == service.LocalId)
            _mine = _mine with { Color = color };
        _hasNews = true;
    }

    private byte FirstFreeColor()
    {
        byte color = 0;
        while (_seats.Exists(seat => seat.Color == color))
            color++;
        return color;
    }

    private void Follow(StateMessage state)
    {
        _rules = state.Rules;
        Stage = state.Stage;
        _seats.Clear();
        _seats.AddRange(state.Seats.Where(seat => service.Members.Contains(seat.Id)));
        foreach (var seat in _seats)
        {
            // An answer to an earlier wish must not undo the latest one.
            if (seat.Id == service.LocalId && seat.Revision == _mine.Revision)
                _mine = _mine with { Color = seat.Color };
        }
    }

    private void SendNews()
    {
        _hasNews = false;
        _sentMs = _nowMs;
        if (IsHost)
            SendToOthers(new StateMessage(_rules, Stage, [.. _seats]).Write());
        else
            service.Send(service.Owner, Channel.Lobby, _mine.Write(), reliable: true);
    }

    private void SendStart()
    {
        _startSentMs = _nowMs;
        SendToOthers(Match!.Write());
    }

    private void SendToOthers(byte[] data)
    {
        foreach (var member in service.Members)
        {
            if (member != service.LocalId)
                service.Send(member, Channel.Lobby, data, reliable: true);
        }
    }
}
