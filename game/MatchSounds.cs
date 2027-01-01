using Bts.Rollback;
using Bts.Sim;

namespace Bts.Game;

/// <summary>Chooses the sounds for what happens in a match.</summary>
internal static class MatchSounds
{
    private const int HeavyDamage = 50;
    private const int LaunchDamage = 80;

    /// <summary>What the player at this PC has no part in is quieter, so that their own hits stand out.</summary>
    private const float OthersDb = -10;

    public static void Play(MatchEvent matchEvent, MatchState state, int localPlayer)
    {
        var volume = matchEvent.Player == localPlayer || matchEvent.By == localPlayer ? 0 : OthersDb;
        switch (matchEvent.Kind)
        {
            case MatchEventKind.Swing:
                Sounds.Play("swing", volume);
                break;
            case MatchEventKind.Hit:
                var damage = state.Fighters[matchEvent.Player].Damage;
                // The more damage, the deeper.
                Sounds.Play(damage >= HeavyDamage ? "heavy_hit" : "hit", volume, 1.05f - Math.Min(damage, 200) * 0.001f);
                if (damage >= LaunchDamage)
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
            case MatchEventKind.Land:
                Sounds.Play("land", volume - 2);
                break;
            case MatchEventKind.Fall:
                Sounds.Play("knockout", volume / 2);
                break;
        }
    }
}
