using Bts.Sim;

namespace Bts.Game;

/// <summary>One special ability as shown on the move set page.</summary>
/// <param name="Direction">What to hold while pressing the button for specials.</param>
internal sealed record SpecialInfo(string Slot, string Direction, string Name, string Description);

/// <summary>One attack from the rest of the kit, with damage taken from the move data.</summary>
internal sealed record AbilityInfo(string Slot, string Name, string Damage);

/// <summary>The move set summary for one fighter.</summary>
internal sealed record FighterInfo(
    string Tagline, SpecialInfo[] Specials, string StyleNote, IReadOnlyDictionary<MoveId, string> Names);

/// <summary>Descriptions of each fighter's abilities and feel, shown on the How to play screen.</summary>
internal static class FighterGuide
{
    public static readonly MoveId[] Ground =
    [
        MoveId.Jab, MoveId.DashAttack, MoveId.ForwardTilt, MoveId.UpTilt, MoveId.DownTilt,
        MoveId.ForwardSmash, MoveId.UpSmash, MoveId.DownSmash,
    ];

    public static readonly MoveId[] Aerials =
    [
        MoveId.NeutralAir, MoveId.ForwardAir, MoveId.BackAir, MoveId.UpAir, MoveId.DownAir,
        MoveId.LedgeAttack, MoveId.GetUpAttack,
    ];

    public static readonly MoveId[] Grabs =
    [
        MoveId.Grab, MoveId.DashGrab, MoveId.Pummel,
        MoveId.ForwardThrow, MoveId.BackThrow, MoveId.UpThrow, MoveId.DownThrow,
    ];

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
            "Quick jab, reliable aerials, and straightforward attacks for learning the fundamentals.",
            new Dictionary<MoveId, string>()),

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
            "Heaviest fighter on the roster with slower, devastating smash attacks and strong throws.",
            new Dictionary<MoveId, string>()),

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
            "A light frame that is easy to launch, so use coffee puddles and spacing to hold the floor.",
            new Dictionary<MoveId, string>
            {
                [MoveId.Jab] = "Handbag",
                [MoveId.ForwardTilt] = "Handbag",
                [MoveId.ForwardSmash] = "Tray of Donuts",
                [MoveId.UpSmash] = "Tray of Donuts",
                [MoveId.Grab] = "Pinch",
                [MoveId.DashGrab] = "Pinch",
            }),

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
            "Low gravity and floaty jumps paired with extra-long forward tilt and smash attack reach.",
            new Dictionary<MoveId, string>
            {
                [MoveId.Jab] = "Limp Backhand",
                [MoveId.ForwardSmash] = "Coat Swing",
                [MoveId.UpSmash] = "Ear Clap",
                [MoveId.DownSmash] = "Belly Flop",
                [MoveId.Grab] = "Shoulder Hug",
                [MoveId.DashGrab] = "Shoulder Hug",
            }),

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
            "Extra-long grab reach, a 2-hit jab, and a multi-hit Up Smash that rewards Measure Twice setups.",
            new Dictionary<MoveId, string>
            {
                [MoveId.Jab] = "Hammer Taps",
                [MoveId.ForwardSmash] = "Two-by-Four",
                [MoveId.UpSmash] = "Circular Saw",
                [MoveId.DownSmash] = "Toolbox Slam",
                [MoveId.Grab] = "Tape Measure",
                [MoveId.DashGrab] = "Tape Measure",
            }),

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
            "Small, fast and the lightest of all. Attack while running for his whip, his longest quick poke.",
            new Dictionary<MoveId, string>
            {
                [MoveId.Jab] = "Limp Slap",
                [MoveId.ForwardTilt] = "Abyssal Whip",
                [MoveId.DashAttack] = "Abyssal Whip",
                [MoveId.ForwardSmash] = "Godsword",
                [MoveId.UpSmash] = "Hat Spike",
                [MoveId.DownSmash] = "Ice Barrage",
            }),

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
            "Heavy, with short reach and nothing to throw. His shield glows while he has Rage. Being launched loses it.",
            new Dictionary<MoveId, string>
            {
                [MoveId.ForwardTilt] = "Revenge",
                [MoveId.ForwardSmash] = "Heroic Strike",
                [MoveId.DownSmash] = "Thunder Clap",
            }),

        FighterKind.Lollzy => new(
            "Line technician. Covers the floor in live wires, then rushes in.",
            [
                new("Neutral", "", "Pouch Flick",
                    "Flicks a used pouch that bounces along the ground. Quick and weak (3%)."),
                new("Side", "← / → + ", "Downed Line",
                    "Throws a live cable (6%) that lies sparking for 4 seconds and zaps foes who touch it (3%)."),
                new("Up", "↑ + ", "Extension Ladder",
                    "Rides a ladder up, hitting weakly (4%) until its top touches a wire and zaps foes away (10%)."),
                new("Down", "↓ + ", "Key Bump",
                    "Moves 35% faster for 5 seconds, then 25% slower for 2. Ready again after 10."),
            ],
            "Hit with the tip of his whip, the Forward Smash, for full power. His lasso grab reaches far but is slow.",
            new Dictionary<MoveId, string>
            {
                [MoveId.ForwardSmash] = "Cable Whip",
                [MoveId.UpSmash] = "Hard Hat",
                [MoveId.DownSmash] = "Crossed Wires",
                [MoveId.Grab] = "Cable Lasso",
                [MoveId.DashGrab] = "Running Lasso",
            }),

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown fighter."),
    };

    /// <summary>The named slot, unique move name if it has one, and damage for one attack.</summary>
    public static AbilityInfo Ability(FighterKind kind, MoveId id)
    {
        var names = For(kind).Names;
        return new(SlotOf(id), names.GetValueOrDefault(id, ""), DamageOf(Moves.Get(id, kind)));
    }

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

    private static string SlotOf(MoveId id) => id switch
    {
        MoveId.Jab => "Jab",
        MoveId.DashAttack => "Dash",
        MoveId.ForwardTilt => "F-Tilt",
        MoveId.UpTilt => "U-Tilt",
        MoveId.DownTilt => "D-Tilt",
        MoveId.ForwardSmash => "F-Smash",
        MoveId.UpSmash => "U-Smash",
        MoveId.DownSmash => "D-Smash",
        MoveId.NeutralAir => "N-Air",
        MoveId.ForwardAir => "F-Air",
        MoveId.BackAir => "B-Air",
        MoveId.UpAir => "U-Air",
        MoveId.DownAir => "D-Air",
        MoveId.LedgeAttack => "Ledge",
        MoveId.GetUpAttack => "Get-up",
        MoveId.Grab => "Grab",
        MoveId.DashGrab => "Dash Grab",
        MoveId.Pummel => "Pummel",
        MoveId.ForwardThrow => "F-Throw",
        MoveId.BackThrow => "B-Throw",
        MoveId.UpThrow => "U-Throw",
        MoveId.DownThrow => "D-Throw",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Not a kit slot."),
    };

    /// <summary>Damage from the move data. Hits at the same ticks count once, for smashes that strike both sides.</summary>
    private static string DamageOf(Move move)
    {
        if (move.Throw is { } thrown)
            return $"{thrown.Damage}%";
        if (move.Pummel is { } pummel)
            return $"{pummel.Damage}%";
        if (move.Grab is not null)
            return "";

        // Areas that hit at the same time are one hit, which may depend on where it lands.
        var parts = move.Hits.GroupBy(hit => (hit.From, hit.To))
            .Select(areas => string.Join(" / ", areas.Select(area => area.Damage).Distinct().Select(damage => $"{damage}%")))
            .ToList();
        if (parts.Count > 1 && parts.TrueForAll(part => part == parts[0]))
            return $"{parts[0]} × {parts.Count}";
        return string.Join(" + ", parts);
    }
}
