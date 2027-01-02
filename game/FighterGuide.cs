using Bts.Sim;

namespace Bts.Game;

/// <summary>One special ability as shown on the move set page.</summary>
/// <param name="Direction">What to hold while pressing the button for specials.</param>
internal sealed record SpecialInfo(string Slot, string Direction, string Name, string Description);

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
                new("Neutral", "", "Pillow Toss",
                    "Throws a pillow in a gentle arc to poke from a distance (6%)."),
                new("Side", "← / → + ", "Blanket Tackle",
                    "Winds back briefly, then lunges forward into a heavy shoulder tackle (9%)."),
                new("Up", "↑ + ", "Blanket Leap",
                    "Leaps high upward with a rising hit to recover back to the stage (9% / 5%)."),
                new("Down", "↓ + ", "Alarm Clock",
                    "Drops a ticking alarm clock that explodes on contact or when time runs out (13%)."),
            ],
            "Quick 3-tick jab, reliable aerials, and straightforward attacks for learning the fundamentals."),

        FighterKind.Meatball => new(
            "Heavyweight bruiser. Hard to launch and hits like a truck.",
            [
                new("Neutral", "", "Mini Meatball",
                    "Tosses a small bouncing meatball that hops across the stage (7%)."),
                new("Side", "← / → + ", "Binoclard Bash",
                    "Winds up, then charges forward glasses-first for massive knockback (15%)."),
                new("Up", "↑ + ", "Spring Launch",
                    "Springs high into the air, launching foes caught on the way up (12% / 6%)."),
                new("Down", "↓ + ", "Belly Slam",
                    "Hops up and crashes straight down, sending shockwaves to both sides (14% drop / 11% wave)."),
            ],
            "Heaviest fighter on the roster with slower, devastating smash attacks and strong throws."),

        FighterKind.Anne => new(
            "Light and slow, controls the stage with hot coffee.",
            [
                new("Neutral", "", "Double-Double",
                    "Tosses hot coffee (7%) that spills into a burning puddle on the ground (3% per burn)."),
                new("Side", "← / → + ", "Walker Charge",
                    "Charges straight ahead on the ground until hitting someone or reaching an edge (12%)."),
                new("Up", "↑ + ", "Lid's Not On",
                    "Rides a rising geyser of hot coffee to recover back onto the stage (9% / 5%)."),
                new("Down", "↓ + ", "Smoke Break",
                    "Ground only. Hold Special to sit down and steadily heal damage (1% every 0.3s)."),
            ],
            "A light frame that is easy to launch, so use coffee puddles and spacing to hold the floor."),

        FighterKind.Moss => new(
            "Floaty fighter with long reach and stage control.",
            [
                new("Neutral", "", "Spore Puff",
                    "Lobs a spore cloud (4%) that coats the ground in moss, slowing foes by 55%."),
                new("Side", "← / → + ", "Caffeine Kick",
                    "Winds up, then blasts forward in a fast dash before crashing to a stop (11%)."),
                new("Up", "↑ + ", "Vine Swing",
                    "Lashes a vine upward: pulls Moss Guy to ledges or platforms, or yanks foes in (7%)."),
                new("Down", "↓ + ", "Quick Smack",
                    "Takes a quick rip that heals 8% damage (10s cooldown) and puffs nearby foes away (2%)."),
            ],
            "Low gravity and floaty jumps paired with extra-long forward tilt and smash attack reach."),

        FighterKind.Drill => new(
            "Heavy hitter with long reach and setup power.",
            [
                new("Neutral", "", "Nail Gun",
                    "Fires a fast, straight nail with no gravity drop to interrupt opponents (4%)."),
                new("Side", "← / → + ", "Drill Bit",
                    "Lunges forward with a spinning drill that hits repeatedly before launching (3% multi + 6%)."),
                new("Up", "↑ + ", "Extension Ladder",
                    "Launches straight upward on an extending ladder to recover and juggle foes (9% / 5%)."),
                new("Down", "↓ + ", "Measure Twice",
                    "Powers up your next smash attack by +40% damage and launch (lost if launched or used)."),
            ],
            "Extra-long grab reach, a 2-hit jab, and a multi-hit Up Smash that rewards Measure Twice setups."),

        FighterKind.Gnome => new(
            "Looks like level 1, fights like level 126.",
            [
                new("Neutral", "", "Gnomeball",
                    "Throws a ball that flies through foes and comes back, hitting both ways (5% each)."),
                new("Side", "← / → + ", "Dragon Dagger Spec",
                    "Dashes through foes with two stabs (5% + 7%), then lags back to the start."),
                new("Up", "↑ + ", "Gnome Glider",
                    "Swoops up and forward on a glider to recover, hitting foes on the way (8%)."),
                new("Down", "↓ + ", "Vengeance",
                    "For 4 seconds, the next hit he takes also hits whoever dealt it. Ready again after 10."),
            ],
            "Small, fast and the lightest of all. Attack while running for his whip, his longest quick poke."),

        FighterKind.Bert => new(
            "Dwarf tank. Blocks, gets angry, and slams you with his shield.",
            [
                new("Neutral", "", "Shield Slam",
                    "A short, hard shove with the shield (10%). With Rage it is much stronger (18%)."),
                new("Side", "← / → + ", "Charge",
                    "Rushes ahead and stops at the first foe he hits (7%), ready to follow up."),
                new("Up", "↑ + ", "Heroic Leap",
                    "Leaps high (10% / 6%) and slams down, hitting foes on both sides (13%). Steer it as he falls."),
                new("Down", "↓ + ", "Shield Block",
                    "Braces for half a second. A blocked hit does nothing and gives Rage. Grabs beat it."),
            ],
            "Heavy, with short reach and nothing to throw. His shield glows while he has Rage. Being launched loses it."),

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
