using Bts.Sim;

namespace Bts.Game;

/// <summary>One special ability as shown on the move set page.</summary>
internal sealed record SpecialInfo(string Slot, string Keyboard, string Controller, string Name, string Description);

/// <summary>The move set summary for one fighter.</summary>
internal sealed record FighterInfo(string Tagline, SpecialInfo[] Specials, string StyleNote);

/// <summary>Descriptions of each fighter's abilities and feel, shown on the How to play screen.</summary>
internal static class FighterGuide
{
    public static FighterInfo For(FighterKind kind) => kind switch
    {
        FighterKind.John => new(
            "The all-rounder. Balanced speed, weight, and recovery.",
            [
                new("Neutral", "U", "B", "Pillow Toss",
                    "Throws a pillow in a gentle arc to poke from a distance (6%)."),
                new("Side", "← / → + U", "← / → + B", "Blanket Tackle",
                    "Winds back briefly, then lunges forward into a heavy shoulder tackle (9%)."),
                new("Up", "↑ + U", "↑ + B", "Blanket Leap",
                    "Leaps high upward with a rising hit to recover back to the stage (9% / 5%)."),
                new("Down", "↓ + U", "↓ + B", "Alarm Clock",
                    "Drops a ticking alarm clock that explodes on contact or when time runs out (13%)."),
            ],
            "Quick 3-tick jab, reliable aerials, and straightforward attacks for learning the fundamentals."),

        FighterKind.Meatball => new(
            "Heavyweight bruiser. Hard to launch and hits like a truck.",
            [
                new("Neutral", "U", "B", "Mini Meatball",
                    "Tosses a small bouncing meatball that hops across the stage (7%)."),
                new("Side", "← / → + U", "← / → + B", "Binoclard Bash",
                    "Winds up, then charges forward glasses-first for massive knockback (15%)."),
                new("Up", "↑ + U", "↑ + B", "Spring Launch",
                    "Springs high into the air, launching foes caught on the way up (12% / 6%)."),
                new("Down", "↓ + U", "↓ + B", "Belly Slam",
                    "Hops up and crashes straight down, sending shockwaves to both sides (14% drop / 11% wave)."),
            ],
            "Heaviest fighter on the roster with slower, devastating smash attacks and strong throws."),

        FighterKind.Anne => new(
            "Light and slow, controls the stage with hot coffee.",
            [
                new("Neutral", "U", "B", "Double-Double",
                    "Tosses hot coffee (7%) that spills into a burning puddle on the ground (3% per burn)."),
                new("Side", "← / → + U", "← / → + B", "Walker Charge",
                    "Charges straight ahead on the ground until hitting someone or reaching an edge (12%)."),
                new("Up", "↑ + U", "↑ + B", "Lid's Not On",
                    "Rides a rising geyser of hot coffee to recover back onto the stage (9% / 5%)."),
                new("Down", "↓ + U", "↓ + B", "Smoke Break",
                    "Ground only. Hold Special to sit down and steadily heal damage (1% every 0.3s)."),
            ],
            "Lightest frame on the roster — easy to launch, so use coffee puddles and spacing to hold the floor."),

        FighterKind.Moss => new(
            "Floaty fighter with long reach and stage control.",
            [
                new("Neutral", "U", "B", "Spore Puff",
                    "Lobs a spore cloud (4%) that coats the ground in moss, slowing foes by 55%."),
                new("Side", "← / → + U", "← / → + B", "Caffeine Kick",
                    "Winds up, then blasts forward in a fast dash before crashing to a stop (11%)."),
                new("Up", "↑ + U", "↑ + B", "Vine Swing",
                    "Lashes a vine upward: pulls Moss Guy to ledges or platforms, or yanks foes in (7%)."),
                new("Down", "↓ + U", "↓ + B", "Quick Smack",
                    "Takes a quick rip that heals 8% damage (10s cooldown) and puffs nearby foes away (2%)."),
            ],
            "Low gravity and floaty jumps paired with extra-long forward tilt and smash attack reach."),

        FighterKind.Drill => new(
            "Heavy hitter with long reach and setup power.",
            [
                new("Neutral", "U", "B", "Nail Gun",
                    "Fires a fast, straight nail with no gravity drop to interrupt opponents (4%)."),
                new("Side", "← / → + U", "← / → + B", "Drill Bit",
                    "Lunges forward with a spinning drill that hits repeatedly before launching (3% multi + 6%)."),
                new("Up", "↑ + U", "↑ + B", "Extension Ladder",
                    "Launches straight upward on an extending ladder to recover and juggle foes (9% / 5%)."),
                new("Down", "↓ + U", "↓ + B", "Measure Twice",
                    "Powers up your next smash attack by +40% damage and launch (lost if launched or used)."),
            ],
            "Extra-long grab reach, a 2-hit jab, and a multi-hit Up Smash that rewards Measure Twice setups."),

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown fighter."),
    };

    /// <summary>Short weight, speed and fall labels derived from the simulation body.</summary>
    public static (string Weight, string Speed, string Fall) StatsOf(FighterKind kind)
    {
        var body = Bodies.Get(kind);
        var weight = body.Weight switch
        {
            <= 85 => $"Light ({body.Weight})",
            >= 115 => $"Heavy ({body.Weight})",
            _ => $"Medium ({body.Weight})",
        };
        var speed = body.RunSpeed <= Fix.FromInt(5) ? "Slow"
            : body.RunSpeed >= Fix.FromInt(7) ? "Fast"
            : "Balanced";
        var fall = body.FallSpeed switch
        {
            <= 9 => "Floaty",
            >= 13 => "Fast faller",
            _ => "Medium",
        };
        return (weight, speed, fall);
    }
}
