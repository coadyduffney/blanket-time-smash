using Bts.Sim;

namespace Bts.Rollback;

public enum MatchEventKind { Swing, Hit, Jump, AirJump, Dash, Dodge, Ledge, Land, Fall, Block, Break, Grab, Burst, Down, Tech, Cancel, Answer }

/// <param name="Player">Whom it happened to.</param>
/// <param name="By">Who landed a hit, blocked or not. For anything else, the player.</param>
public readonly record struct MatchEvent(MatchEventKind Kind, int Player, int By, int Tick);

/// <summary>
/// Turns the states a player sees into events for sounds and effects, each of them once. Rollback can move an
/// event by a few ticks or take it back, and neither may repeat it. Something only found to have happened
/// afterwards is still reported, unless it is too long ago to react to.
/// </summary>
public sealed class EventFeed
{
    /// <summary>An event that moves does so by no more than a rollback does.</summary>
    private const int MaxShift = 8;
    private const int MaxAge = 12;

    private static readonly int KindCount = Enum.GetValues<MatchEventKind>().Length;

    private readonly MatchEvent?[,] _last = new MatchEvent?[BoxRules.MaxPlayers, KindCount];
    private readonly List<MatchEvent> _new = [];

    /// <summary>What is new in this state. The list is only valid until the next call.</summary>
    public IReadOnlyList<MatchEvent> Read(MatchState state)
    {
        _new.Clear();
        for (var player = 0; player < state.PlayerCount; player++)
        {
            ref readonly var fighter = ref state.Fighters[player];
            Consider(new(MatchEventKind.Swing, player, player, fighter.SwingTick), state.Tick);
            Consider(new(MatchEventKind.Hit, player, fighter.HitBy, fighter.HitTick), state.Tick);
            Consider(new(MatchEventKind.Jump, player, player, fighter.JumpTick), state.Tick);
            Consider(new(MatchEventKind.AirJump, player, player, fighter.AirJumpTick), state.Tick);
            Consider(new(MatchEventKind.Dash, player, player, fighter.DashTick), state.Tick);
            Consider(new(MatchEventKind.Dodge, player, player, fighter.DodgeTick), state.Tick);
            Consider(new(MatchEventKind.Ledge, player, player, fighter.LedgeTick), state.Tick);
            Consider(new(MatchEventKind.Land, player, player, fighter.LandTick), state.Tick);
            Consider(new(MatchEventKind.Fall, player, player, fighter.FallTick), state.Tick);
            Consider(new(MatchEventKind.Block, player, fighter.BlockBy, fighter.BlockTick), state.Tick);
            Consider(new(MatchEventKind.Break, player, player, fighter.BreakTick), state.Tick);
            Consider(new(MatchEventKind.Grab, player, player, fighter.GrabTick), state.Tick);
            Consider(new(MatchEventKind.Burst, player, player, fighter.BurstTick), state.Tick);
            Consider(new(MatchEventKind.Down, player, player, fighter.DownTick), state.Tick);
            Consider(new(MatchEventKind.Tech, player, player, fighter.TechTick), state.Tick);
            Consider(new(MatchEventKind.Cancel, player, player, fighter.CancelTick), state.Tick);
            Consider(new(MatchEventKind.Answer, player, player, fighter.AnswerTick), state.Tick);
        }

        return _new;
    }

    private void Consider(MatchEvent candidate, int now)
    {
        if (candidate.Tick == BoxRules.Never || now - candidate.Tick > MaxAge)
            return;

        ref var last = ref _last[candidate.Player, (int)candidate.Kind];
        if (last is { } reported)
        {
            // An older one shows up again when a newer one is taken back.
            var isOld = candidate.Tick <= reported.Tick;
            var isSameButMoved = candidate.By == reported.By && candidate.Tick - reported.Tick <= MaxShift;
            if (isOld || isSameButMoved)
                return;
        }

        last = candidate;
        _new.Add(candidate);
    }
}
