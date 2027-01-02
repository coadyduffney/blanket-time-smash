using Bts.Rollback;
using Bts.Sim;

namespace Bts.Game;

/// <summary>Chooses the sounds for what happens in a match.</summary>
internal static class MatchSounds
{
    // Launch speeds, in units per tick.
    private const int HeavyPower = 12;
    private const int LaunchPower = 19;

    /// <summary>What the player at this PC has no part in is quieter, so that their own hits stand out.</summary>
    private const float OthersDb = -10;

    public static void Play(MatchEvent matchEvent, MatchState state, int localPlayer)
    {
        var volume = matchEvent.Player == localPlayer || matchEvent.By == localPlayer ? 0 : OthersDb;
        switch (matchEvent.Kind)
        {
            case MatchEventKind.Swing:
                Sounds.Play(state.Fighters[matchEvent.Player].Move switch
                {
                    MoveId.ForwardTilt or MoveId.DashAttack when state.Fighters[matchEvent.Player].Kind == FighterKind.Gnome => "whip",
                    MoveId.DownSmash when state.Fighters[matchEvent.Player].Kind == FighterKind.Gnome => "ice",
                    MoveId.DownSmash when state.Fighters[matchEvent.Player].Kind == FighterKind.Bert => "thunder",
                    MoveId.NeutralSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Spends => "shield_slam",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Guard is not null => "ledge",
                    MoveId.SideSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Recall is not null => "stab",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Counter is { } spell
                        && state.Fighters[matchEvent.Player].RepackTicks <= spell.At => "cast",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Slam is not null => "rush",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Rest is not null => "ledge",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Smack is not null => "bong",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Measure is not null => "tape",
                    MoveId.Grab or MoveId.DashGrab when state.Fighters[matchEvent.Player].Kind == FighterKind.Drill => "tape",
                    MoveId.SideSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Again.Length > 0 => "drill",
                    MoveId.ForwardSmash when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy => "crack",
                    MoveId.DownSmash when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy => "short",
                    MoveId.NeutralSpecial when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy => "flick",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Boost is { } boost
                        && state.Fighters[matchEvent.Player].RepackTicks <= boost.At => "sniff",
                    MoveId.DownSpecial when Moves.Of(state.Fighters[matchEvent.Player]).Boost is not null => "ledge",
                    MoveId.SideSpecial when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy => "toss",
                    MoveId.Grab or MoveId.DashGrab when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy => "toss",
                    MoveId.UpSmash when Moves.Of(state.Fighters[matchEvent.Player]).Again.Length > 0 => "saw",
                    MoveId.NeutralSpecial when state.Fighters[matchEvent.Player].Kind == FighterKind.Drill => "nail",
                    MoveId.UpSpecial when state.Fighters[matchEvent.Player].Kind is FighterKind.Drill or FighterKind.Lollzy => "ladder",
                    MoveId.SideSpecial or MoveId.UpSpecial => "rush",
                    MoveId.NeutralSpecial or MoveId.DownSpecial => "toss",
                    _ => "swing",
                }, volume);
                break;
            case MatchEventKind.Hit:
                var power = state.Fighters[matchEvent.Player].HitPower;
                // The stronger, the deeper.
                Sounds.Play(power >= HeavyPower ? "heavy_hit" : "hit", volume, 1.05f - Math.Min(power, 40) * 0.005f);
                if (power >= LaunchPower)
                    Sounds.Play("launch", volume - 2);
                break;
            case MatchEventKind.Jump:
                Sounds.Play("jump", volume - 2);
                break;
            case MatchEventKind.AirJump:
                Sounds.Play("air_jump", volume - 2);
                break;
            case MatchEventKind.Dash:
                Sounds.Play("dash", volume - 4);
                break;
            case MatchEventKind.Dodge:
                Sounds.Play("dodge", volume);
                break;
            case MatchEventKind.Ledge:
                Sounds.Play("ledge", volume);
                break;
            case MatchEventKind.Land when state.Fighters[matchEvent.Player] is { Kind: FighterKind.Bert, Move: MoveId.UpSpecial }:
                Sounds.Play("leap_slam", volume);
                break;
            case MatchEventKind.Land when Moves.Of(state.Fighters[matchEvent.Player]).Slam is not null:
                Sounds.Play("heavy_hit", volume - 3, 0.7f);
                break;
            case MatchEventKind.Land:
                Sounds.Play("land", volume - 2);
                break;
            case MatchEventKind.Block:
                Sounds.Play("block", volume);
                if (Combat.IsGuarding(state.Fighters[matchEvent.Player]))
                    Sounds.Play("rage", volume);
                break;
            case MatchEventKind.Break:
                Sounds.Play("shield_break", volume / 2);
                break;
            case MatchEventKind.Grab:
                Sounds.Play("grab", volume);
                break;
            case MatchEventKind.Burst when state.Fighters[matchEvent.Player].Kind == FighterKind.Lollzy:
                Sounds.Play("zap", volume);
                break;
            case MatchEventKind.Burst when Shots.HasPuddle(state, matchEvent.Player):
                Sounds.Play("splash", volume);
                break;
            case MatchEventKind.Burst:
                Sounds.Play("alarm", volume / 2);
                break;
            case MatchEventKind.Down:
                Sounds.Play("thud", volume);
                break;
            case MatchEventKind.Tech:
                Sounds.Play("tech", volume);
                break;
            case MatchEventKind.Answer:
                Sounds.Play("vengeance", volume);
                break;
            case MatchEventKind.Cancel:
                Sounds.Play("tech", volume - 6, 1.25f);
                break;
            case MatchEventKind.Fall:
                Sounds.Play("knockout", volume / 2);
                break;
        }
    }
}
