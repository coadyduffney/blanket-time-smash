using System.Text.Json;

namespace Bts.Sim;

/// <summary>The attacks that every fighter has. Their data is in Content, under the same names in camel case.</summary>
public enum MoveId : byte
{
    None,
    Jab,
    DashAttack,
    ForwardTilt,
    UpTilt,
    DownTilt,
    ForwardSmash,
    UpSmash,
    DownSmash,
    NeutralAir,
    ForwardAir,
    BackAir,
    UpAir,
    DownAir,
    Grab,
    DashGrab,
    Pummel,
    ForwardThrow,
    BackThrow,
    UpThrow,
    DownThrow,
    NeutralSpecial,
    SideSpecial,
    UpSpecial,
    DownSpecial,
    LedgeAttack,
    GetUpAttack,
}

/// <summary>
/// An area that hits during some ticks of a move. X and Y are its lower left corner as seen from the feet of a
/// fighter who faces right. An angle of 0 launches forward, 90 up and 180 backward.
/// </summary>
/// <param name="Knockback">The launch speed at no damage, in units per tick.</param>
/// <param name="Growth">How much speed every 100% of damage adds.</param>
public sealed record HitArea(
    int From, int To, int X, int Y, int Width, int Height, int Damage, int Angle, int Knockback, int Growth);

/// <summary>An area that catches someone during some ticks of a move, placed like a <see cref="HitArea"/>.</summary>
public sealed record GrabArea(int From, int To, int X, int Y, int Width, int Height);

/// <summary>A hit on someone who is held. It does not launch them.</summary>
public sealed record Pummel(int At, int Damage);

/// <summary>Lets go at a tick of the move, with the victim at X and Y from the feet of the thrower.</summary>
public sealed record Throw(int At, int X, int Y, int Damage, int Angle, int Knockback, int Growth);

/// <summary>Ticks during which a move on the ground carries the fighter forward.</summary>
public sealed record Push(int From, int To, int Speed);

/// <summary>Ticks during which a special sets the speed of the fighter. X is forward.</summary>
public sealed record Rush(int From, int To, int X, int Y);

/// <summary>
/// Something that leaves the fighter at a tick of the move. X and Y are where it starts, from their feet.
/// It hits whoever it touches and is gone, unless it bursts.
/// </summary>
/// <param name="Gravity">What it loses in speed upwards, in hundredths of a unit per tick.</param>
/// <param name="Life">Ticks until it vanishes or bursts.</param>
/// <param name="Bounce">Its speed upwards after touching the ground, or 0 if that is the end of it.</param>
public sealed record ShotData(
    int At, int X, int Y, int Speed, int Up, int Gravity, int Width, int Height, int Life, int Damage, int Angle,
    int Knockback, int Growth, int Bounce, Burst? Burst, Puddle? Puddle)
{
    /// <summary>
    /// The tick at which it turns round and heads for its owner, or 0 if it does not. It flies through people and
    /// surfaces, and can hit everyone once on each way.
    /// </summary>
    public int Return { get; init; }
}

/// <summary>What bursts lies where it lands, and hits everyone in this area when its time is up or it is touched.</summary>
public sealed record Burst(int Ticks, int Width, int Height);

/// <summary>
/// What is left on the ground where something spills. It burns or slows everyone who stands in it, apart from its owner.
/// </summary>
/// <param name="Every">Ticks until it can burn the same fighter again.</param>
/// <param name="Damage">Of each burn, or 0 if it does not burn.</param>
/// <param name="Hop">The speed at which a burn makes them jump.</param>
/// <param name="Slow">How much of their speed on the ground it takes away, in percent.</param>
public sealed record Puddle(int Life, int Width, int Every, int Damage, int Hop, int Slow);

/// <summary>
/// A run that cannot be stopped. On the ground, the move waits at the tick From until it hits someone, and then goes
/// on at the tick Stop. Past an edge or in the air it just goes on.
/// </summary>
/// <param name="Ends">The move does not wait, so the run ends by itself. A hit still takes it to the tick Stop.</param>
public sealed record Charge(int From, int Stop, bool Ends);

/// <summary>
/// Ticks of a move during which hits and thrown things do nothing to the fighter. The first one takes the move to the
/// tick Done, protects them until it is over, and makes their next attack stronger, like a <see cref="Measure"/>.
/// Grabs and puddles get past it.
/// </summary>
public sealed record Guard(int From, int To, int Done, int Bonus);

/// <summary>The move waits at the tick From while the button is held, and heals 1% every so many ticks.</summary>
public sealed record Rest(int From, int Every);

/// <summary>Heals at a tick of the move, unless it did so too recently.</summary>
public sealed record Smack(int At, int Heal, int Cooldown);

/// <summary>
/// Changes how fast the fighter walks, dashes and runs from a tick of the move on, unless it did so too recently. First
/// they are faster, and then slower for a while. Jumps and attacks stay as they are.
/// </summary>
/// <param name="Lasts">For how many ticks they are faster.</param>
/// <param name="Percent">How much faster, in percent.</param>
/// <param name="Crash">For how many ticks they are slower after that.</param>
/// <param name="Slow">How much slower, in percent.</param>
/// <param name="Cooldown">How many ticks after the first one it can work again.</param>
public sealed record Boost(int At, int Lasts, int Percent, int Crash, int Slow, int Cooldown);

/// <summary>
/// Prepares the next smash attack at a tick of the move. That smash does more damage and launches faster, and uses it up
/// even if it misses. Being launched loses it.
/// </summary>
/// <param name="Bonus">How much stronger the smash is, in percent.</param>
public sealed record Measure(int At, int Bonus);

/// <summary>Puts the fighter back where the move started, at a tick of it.</summary>
public sealed record Recall(int At);

/// <summary>
/// A spell that is cast at a tick of the move, unless it was cast too recently. While it lasts, the next hit on the
/// fighter also hits whoever landed or threw it, however far away they are. That uses it up. Blocked hits, grabs and
/// puddles do not set it off, and neither does what was given back.
/// </summary>
/// <param name="Lasts">For how many ticks the spell waits for a hit.</param>
/// <param name="Cooldown">How many ticks after casting it can be cast again.</param>
/// <param name="Percent">How much of the damage goes back, in percent.</param>
public sealed record Counter(int At, int Lasts, int Cooldown, int Percent, int Angle, int Knockback, int Growth);

/// <summary>
/// Takes hold of the ledge ahead if it is within reach during some ticks of the move, and pulls a fighter who is in
/// the air outside the stage to it. Anywhere else, it takes hold of a platform that it reaches, unless it hit someone,
/// and pulls them up there.
/// </summary>
/// <param name="Reach">How far beside the edge they can be.</param>
/// <param name="Up">How far below it they can be.</param>
/// <param name="Pull">The tick at which the move waits while it pulls them.</param>
/// <param name="X">Where it starts, from the feet, and ahead.</param>
/// <param name="TipX">Where it ends once it is fully out.</param>
public sealed record Vine(int From, int To, int Reach, int Up, int Speed, int Pull, int X, int Y, int TipX, int TipY)
{
    /// <summary>How long it takes to come out.</summary>
    public const int GrowTicks = 3;
}

/// <summary>
/// A drop that lasts as long as it has to. The move waits at the tick From, falling, and goes on at the tick Land
/// once there is ground.
/// </summary>
/// <param name="Speed">How fast, or 0 to fall as usual. Then the fighter can drift, and take hold of the ledge.</param>
/// <param name="Air">The tick at which the move starts if the fighter is in the air already.</param>
public sealed record Slam(int From, int Speed, int Land, int Air);

/// <param name="Ticks">How long the move lasts.</param>
/// <param name="ChargeAt">The tick at which holding the button charges the move, or 0 if it cannot be charged.</param>
/// <param name="Landing">How long landing in the middle of the move takes.</param>
/// <param name="Hits">If several reach someone at once, the first in the list counts.</param>
public sealed record Move(
    int Ticks, int ChargeAt, int Landing, Push? Push, HitArea[] Hits, GrabArea? Grab, Pummel? Pummel, Throw? Throw)
{
    public Rush[] Rushes { get; init; } = [];

    /// <summary>The ticks from which the move can hit those again whom it has already hit.</summary>
    public int[] Again { get; init; } = [];
    public ShotData? Shot { get; init; }
    public Slam? Slam { get; init; }
    public Charge? Charge { get; init; }

    /// <summary>A move with this only works on the ground.</summary>
    public Rest? Rest { get; init; }
    public Smack? Smack { get; init; }
    public Boost? Boost { get; init; }
    public Vine? Vine { get; init; }
    public Measure? Measure { get; init; }
    public Recall? Recall { get; init; }
    public Counter? Counter { get; init; }
    public Guard? Guard { get; init; }

    /// <summary>Whether this special uses up what makes the next attack stronger, in place of the fighter's smashes.</summary>
    public bool Spends { get; init; }

    /// <summary>Whoever is in the air at the end can do nothing but drift until they land.</summary>
    public bool IsHelpless { get; init; }
}

/// <summary>Reads and checks move data.</summary>
public static class Moves
{
    private const int MaxLength = 1000;

    /// <summary>The shared moveset that every character starts from.</summary>
    public static readonly Move[] Base = Load("base-moves.json", null);

    /// <summary>The moves of every character, in the order of <see cref="FighterKind"/>.</summary>
    private static readonly Move[][] All =
    [
        Base, Load("meatball-moves.json", Base), Load("anne-moves.json", Base), Load("moss-moves.json", Base),
        Load("drill-moves.json", Base), Load("gnome-moves.json", Base), Load("bert-moves.json", Base),
        Load("lollzy-moves.json", Base),
    ];

    public static Move Get(MoveId id, FighterKind kind = FighterKind.John) => All[(int)kind][(int)id];

    /// <summary>Whether a special of theirs <see cref="Move.Spends"/>, so that their smashes do not.</summary>
    internal static bool HasSpender(FighterKind kind) => Spenders[(int)kind];

    /// <summary>What can change the speed of this kind of fighter, if anything does.</summary>
    internal static Boost? BoostOf(FighterKind kind) => Boosts[(int)kind];

    private static readonly Boost?[] Boosts =
        [.. All.Select(moves => moves.Select(move => move.Boost).FirstOrDefault(boost => boost is not null))];

    private static readonly bool[] Spenders = [.. All.Select(moves => moves.Any(move => move.Spends))];

    /// <summary>The move that a fighter is in the middle of.</summary>
    public static Move Of(in BoxFighter fighter) => Get(fighter.Move, fighter.Kind);

    /// <summary>What was thrown or dropped.</summary>
    public static ShotData Of(in Shot shot) => Get(shot.Move, shot.Kind).Shot!;

    /// <summary>What a move is called in data files.</summary>
    public static string NameOf(MoveId id)
    {
        string name = id.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static Move[] Load(string file, Move[]? basis)
    {
        using Stream stream = typeof(Moves).Assembly.GetManifestResourceStream(file)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), file, basis);
    }

    /// <summary>Reads every move, indexed by <see cref="MoveId"/>. Any mistake throws, naming where it is.</summary>
    /// <param name="basis">Where moves that the file leaves out come from. Without it, every move has to be there.</param>
    public static Move[] Parse(string json, string file, Move[]? basis = null)
    {
        using JsonDocument document = ParseJson(json, file);
        JsonElement root = document.RootElement;
        MoveId[] ids = Enum.GetValues<MoveId>();
        string[] names = ids.Where(id => id != MoveId.None).Select(NameOf).ToArray();
        CheckNames(root, file, basis is null ? names : [], names);

        var moves = new Move[ids.Length];
        moves[0] = new Move(0, 0, 0, null, [], null, null, null);
        foreach (MoveId id in ids)
        {
            if (id == MoveId.None) continue;
            moves[(int)id] = root.TryGetProperty(NameOf(id), out JsonElement data)
                ? ReadMove(id, data, $"{file}: {NameOf(id)}")
                : basis![(int)id];
        }
        return moves;
    }

    private static JsonDocument ParseJson(string json, string file)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            throw new FormatException($"{file}: {e.Message}", e);
        }
    }

    /// <summary>The field that says what a move does. Each kind of move has its own.</summary>
    private static string EffectOf(MoveId id) => id switch
    {
        MoveId.Grab or MoveId.DashGrab => "grab",
        MoveId.Pummel => "pummel",
        MoveId.ForwardThrow or MoveId.BackThrow or MoveId.UpThrow or MoveId.DownThrow => "throw",
        MoveId.NeutralSpecial or MoveId.SideSpecial or MoveId.UpSpecial or MoveId.DownSpecial => "special",
        _ => "hits",
    };

    private static Move ReadMove(MoveId id, JsonElement data, string place)
    {
        string effect = EffectOf(id);
        if (effect == "special") return ReadSpecial(data, place);

        CheckNames(data, place, ["ticks", effect], effect == "hits" ? ["chargeAt", "landing", "push", "again"] : ["push"]);
        int ticks = Number(data, place, "ticks", 1, MaxLength);

        Push? push = null;
        if (data.TryGetProperty("push", out JsonElement pushData))
        {
            string pushPlace = $"{place}: push";
            CheckNames(pushData, pushPlace, ["from", "to", "speed"], []);
            int from = Number(pushData, pushPlace, "from", 1, ticks);
            push = new Push(
                from, Number(pushData, pushPlace, "to", from, ticks), Number(pushData, pushPlace, "speed", -50, 50));
        }

        if (effect != "hits")
        {
            JsonElement effectData = data.GetProperty(effect);
            string effectPlace = $"{place}: {effect}";
            return new Move(
                ticks, 0, 0, push, [],
                effect == "grab" ? ReadGrab(effectData, effectPlace, ticks) : null,
                effect == "pummel" ? ReadPummel(effectData, effectPlace, ticks) : null,
                effect == "throw" ? ReadThrow(effectData, effectPlace, ticks) : null);
        }

        JsonElement hitData = data.GetProperty("hits");
        if (hitData.ValueKind != JsonValueKind.Array || hitData.GetArrayLength() == 0)
            throw new FormatException($"{place}: hits has to be a list with at least one hit area.");
        HitArea[] hits = hitData.EnumerateArray()
            .Select((hit, i) => ReadHit(hit, $"{place}: hits[{i}]", ticks)).ToArray();

        int chargeAt = data.TryGetProperty("chargeAt", out _)
            ? Number(data, place, "chargeAt", 1, hits.Min(hit => hit.From) - 1)
            : 0;
        int landing = data.TryGetProperty("landing", out _) ? Number(data, place, "landing", 1, MaxLength) : 0;
        return new Move(ticks, chargeAt, landing, push, hits, null, null, null) { Again = ReadAgain(data, place, ticks) };
    }

    /// <summary>A special is made of any of the pieces that a <see cref="Move"/> can have, apart from grabs.</summary>
    private static Move ReadSpecial(JsonElement data, string place)
    {
        CheckNames(data, place, ["ticks"], ["landing", "helpless", "hits", "rush", "shot", "slam", "charge", "rest", "smack", "boost", "vine", "measure", "recall", "counter", "guard", "spends", "again"]);
        int ticks = Number(data, place, "ticks", 1, MaxLength);
        int landing = data.TryGetProperty("landing", out _) ? Number(data, place, "landing", 1, MaxLength) : 0;
        HitArea[] hits = data.TryGetProperty("hits", out _) ? ReadList(data, place, "hits", ticks, ReadHit) : [];
        Rush[] rushes = data.TryGetProperty("rush", out _) ? ReadList(data, place, "rush", ticks, ReadRush) : [];
        ShotData? shot = data.TryGetProperty("shot", out JsonElement shotData)
            ? ReadShot(shotData, $"{place}: shot", ticks)
            : null;
        Rest? rest = data.TryGetProperty("rest", out JsonElement restData) ? ReadRest(restData, $"{place}: rest", ticks) : null;
        Measure? measure = data.TryGetProperty("measure", out JsonElement measureData)
            ? ReadMeasure(measureData, $"{place}: measure", ticks)
            : null;
        Counter? counter = data.TryGetProperty("counter", out JsonElement counterData)
            ? ReadCounter(counterData, $"{place}: counter", ticks)
            : null;
        Guard? guard = data.TryGetProperty("guard", out JsonElement guardData)
            ? ReadGuard(guardData, $"{place}: guard", ticks)
            : null;
        Boost? boost = data.TryGetProperty("boost", out JsonElement boostData)
            ? ReadBoost(boostData, $"{place}: boost", ticks)
            : null;
        if (hits.Length == 0 && shot is null && rest is null && measure is null && counter is null && guard is null
            && boost is null)
            throw new FormatException($"{place}: it needs hits, a shot, a rest, a measure, a counter, a guard or a boost.");
        return new Move(ticks, 0, landing, null, hits, null, null, null)
        {
            Rushes = rushes,
            Again = ReadAgain(data, place, ticks),
            Shot = shot,
            Measure = measure,
            Counter = counter,
            Guard = guard,
            Boost = boost,
            Spends = data.TryGetProperty("spends", out _) && Number(data, place, "spends", 0, 1) == 1,
            Recall = data.TryGetProperty("recall", out JsonElement recallData)
                ? ReadRecall(recallData, $"{place}: recall", ticks)
                : null,
            Slam = data.TryGetProperty("slam", out JsonElement slamData) ? ReadSlam(slamData, $"{place}: slam", ticks) : null,
            Charge = data.TryGetProperty("charge", out JsonElement chargeData)
                ? ReadCharge(chargeData, $"{place}: charge", ticks)
                : null,
            Rest = rest,
            Smack = data.TryGetProperty("smack", out JsonElement smackData)
                ? ReadSmack(smackData, $"{place}: smack", ticks)
                : null,
            Vine = data.TryGetProperty("vine", out JsonElement vineData) ? ReadVine(vineData, $"{place}: vine", ticks) : null,
            IsHelpless = data.TryGetProperty("helpless", out _) && Number(data, place, "helpless", 0, 1) == 1,
        };
    }

    private static T[] ReadList<T>(
        JsonElement data, string place, string name, int ticks, Func<JsonElement, string, int, T> read)
    {
        JsonElement list = data.GetProperty(name);
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            throw new FormatException($"{place}: {name} has to be a list with at least one entry.");
        return list.EnumerateArray().Select((entry, i) => read(entry, $"{place}: {name}[{i}]", ticks)).ToArray();
    }

    private static int[] ReadAgain(JsonElement data, string place, int ticks) =>
        data.TryGetProperty("again", out _)
            ? ReadList(data, place, "again", ticks, (entry, entryPlace, last) => Number(entry, entryPlace, 1, last))
            : [];

    private static Measure ReadMeasure(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "bonus"], []);
        return new Measure(Number(data, place, "at", 1, ticks), Number(data, place, "bonus", 1, 100));
    }

    private static Recall ReadRecall(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at"], []);
        return new Recall(Number(data, place, "at", 2, ticks));
    }

    private static Counter ReadCounter(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "lasts", "cooldown", "percent", "angle", "knockback", "growth"], []);
        int lasts = Number(data, place, "lasts", 1, 1200);
        return new Counter(
            Number(data, place, "at", 1, ticks), lasts, Number(data, place, "cooldown", lasts, 3600),
            Number(data, place, "percent", 1, 500), Number(data, place, "angle", -180, 180),
            Number(data, place, "knockback", 0, 50), Number(data, place, "growth", 0, 50));
    }

    private static Guard ReadGuard(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "to", "done", "bonus"], []);
        int from = Number(data, place, "from", 1, ticks);
        int to = Number(data, place, "to", from, ticks);
        return new Guard(from, to, Number(data, place, "done", to, ticks), Number(data, place, "bonus", 1, 100));
    }

    private static Rush ReadRush(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "to", "x", "y"], []);
        int from = Number(data, place, "from", 1, ticks);
        return new Rush(
            from, Number(data, place, "to", from, ticks), Number(data, place, "x", -50, 50),
            Number(data, place, "y", -50, 50));
    }

    private static Slam ReadSlam(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "speed", "land", "air"], []);
        int from = Number(data, place, "from", 1, ticks - 1);
        return new Slam(
            from, Number(data, place, "speed", 0, 50), Number(data, place, "land", from + 1, ticks),
            Number(data, place, "air", 1, from));
    }

    private static Charge ReadCharge(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "stop"], ["ends"]);
        int from = Number(data, place, "from", 1, ticks - 1);
        bool ends = data.TryGetProperty("ends", out _) && Number(data, place, "ends", 0, 1) == 1;
        return new Charge(from, Number(data, place, "stop", from + 1, ticks), ends);
    }

    private static Rest ReadRest(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "every"], []);
        return new Rest(Number(data, place, "from", 1, ticks), Number(data, place, "every", 1, MaxLength));
    }

    private static Smack ReadSmack(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "heal", "cooldown"], []);
        return new Smack(
            Number(data, place, "at", 1, ticks), Number(data, place, "heal", 1, 100),
            Number(data, place, "cooldown", 0, 3600));
    }

    private static Boost ReadBoost(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "lasts", "percent", "crash", "slow", "cooldown"], []);
        int lasts = Number(data, place, "lasts", 1, 1200);
        int crash = Number(data, place, "crash", 0, 1200);
        return new Boost(
            Number(data, place, "at", 1, ticks), lasts, Number(data, place, "percent", 1, 100), crash,
            Number(data, place, "slow", 0, 99), Number(data, place, "cooldown", lasts + crash, 3600));
    }

    private static Vine ReadVine(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "to", "reach", "up", "speed", "pull", "x", "y", "tipX", "tipY"], []);
        int from = Number(data, place, "from", 1, ticks);
        int y = Number(data, place, "y", 0, MaxLength);
        return new Vine(
            from, Number(data, place, "to", from, ticks), Number(data, place, "reach", 1, MaxLength),
            Number(data, place, "up", 1, MaxLength), Number(data, place, "speed", 1, 50),
            Number(data, place, "pull", 1, ticks), Number(data, place, "x", 0, MaxLength), y,
            Number(data, place, "tipX", 0, MaxLength), Number(data, place, "tipY", y + 1, MaxLength));
    }

    private static Puddle ReadPuddle(JsonElement data, string place)
    {
        CheckNames(data, place, ["life", "width"], ["every", "damage", "hop", "slow"]);
        bool burns = data.TryGetProperty("damage", out _);
        if (burns) CheckNames(data, place, ["life", "width", "every", "damage", "hop"], ["slow"]);
        else CheckNames(data, place, ["life", "width", "slow"], []);
        return new Puddle(
            Number(data, place, "life", 1, MaxLength),
            Number(data, place, "width", 1, 2 * Stage.NarrowestHalfWidth),
            burns ? Number(data, place, "every", 1, MaxLength) : 1,
            burns ? Number(data, place, "damage", 1, 100) : 0,
            burns ? Number(data, place, "hop", 1, 50) : 0,
            data.TryGetProperty("slow", out _) ? Number(data, place, "slow", 1, 99) : 0);
    }

    private static ShotData ReadShot(JsonElement data, string place, int ticks)
    {
        CheckNames(
            data, place,
            ["at", "x", "y", "speed", "up", "gravity", "width", "height", "life", "damage", "angle", "knockback", "growth"],
            ["burst", "bounce", "puddle", "return"]);
        int bounce = data.TryGetProperty("bounce", out _) ? Number(data, place, "bounce", 1, 50) : 0;
        Burst? burst = null;
        if (data.TryGetProperty("burst", out JsonElement burstData))
        {
            if (bounce > 0) throw new FormatException($"{place}: what bursts cannot bounce.");
            string burstPlace = $"{place}: burst";
            CheckNames(burstData, burstPlace, ["ticks", "width", "height"], []);
            burst = new Burst(
                Number(burstData, burstPlace, "ticks", 1, 60), Number(burstData, burstPlace, "width", 1, MaxLength),
                Number(burstData, burstPlace, "height", 1, MaxLength));
        }
        Puddle? puddle = null;
        if (data.TryGetProperty("puddle", out JsonElement puddleData))
        {
            if (bounce > 0 || burst is not null)
                throw new FormatException($"{place}: what spills cannot bounce or burst.");
            puddle = ReadPuddle(puddleData, $"{place}: puddle");
        }
        int turn = data.TryGetProperty("return", out _)
            ? Number(data, place, "return", 1, Number(data, place, "life", 1, MaxLength))
            : 0;
        if (turn > 0 && (bounce > 0 || burst is not null || puddle is not null))
            throw new FormatException($"{place}: what returns cannot bounce, burst or spill.");
        return new ShotData(
            Number(data, place, "at", 1, ticks),
            Number(data, place, "x", -MaxLength, MaxLength),
            Number(data, place, "y", 0, MaxLength), // Below the feet would be inside the floor.
            Number(data, place, "speed", -50, 50),
            Number(data, place, "up", -50, 50),
            Number(data, place, "gravity", 0, 500),
            Number(data, place, "width", 1, MaxLength),
            Number(data, place, "height", 1, MaxLength),
            Number(data, place, "life", 1, MaxLength),
            Number(data, place, "damage", 1, 100),
            Number(data, place, "angle", -180, 180),
            Number(data, place, "knockback", 0, 50),
            Number(data, place, "growth", 0, 50),
            bounce,
            burst,
            puddle)
        {
            Return = turn,
        };
    }

    private static GrabArea ReadGrab(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "to", "x", "y", "width", "height"], []);
        int from = Number(data, place, "from", 1, ticks);
        return new GrabArea(
            from,
            Number(data, place, "to", from, ticks),
            Number(data, place, "x", -MaxLength, MaxLength),
            Number(data, place, "y", -MaxLength, MaxLength),
            Number(data, place, "width", 1, MaxLength),
            Number(data, place, "height", 1, MaxLength));
    }

    private static Pummel ReadPummel(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "damage"], []);
        return new Pummel(Number(data, place, "at", 1, ticks), Number(data, place, "damage", 1, 100));
    }

    private static Throw ReadThrow(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["at", "x", "y", "damage", "angle", "knockback", "growth"], []);
        return new Throw(
            Number(data, place, "at", 1, ticks),
            Number(data, place, "x", -MaxLength, MaxLength),
            Number(data, place, "y", 0, MaxLength), // Below the feet would be inside the floor.
            Number(data, place, "damage", 1, 100),
            Number(data, place, "angle", 0, 180),
            Number(data, place, "knockback", 0, 50),
            Number(data, place, "growth", 0, 50));
    }

    private static HitArea ReadHit(JsonElement data, string place, int ticks)
    {
        CheckNames(
            data, place,
            ["from", "to", "x", "y", "width", "height", "damage", "angle", "knockback", "growth"], []);
        int from = Number(data, place, "from", 1, ticks);
        return new HitArea(
            from,
            Number(data, place, "to", from, ticks),
            Number(data, place, "x", -MaxLength, MaxLength),
            Number(data, place, "y", -MaxLength, MaxLength),
            Number(data, place, "width", 1, MaxLength),
            Number(data, place, "height", 1, MaxLength),
            Number(data, place, "damage", 1, 100),
            Number(data, place, "angle", -180, 180),
            Number(data, place, "knockback", 0, 50),
            Number(data, place, "growth", 0, 50));
    }

    private static int Number(JsonElement data, string place, string name, int min, int max) =>
        Number(data.GetProperty(name), $"{place}: {name}", min, max);

    private static int Number(JsonElement value, string place, int min, int max)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number) || number < min || number > max)
            throw new FormatException($"{place} has to be a whole number from {min} to {max}, not {value}.");
        return number;
    }

    private static void CheckNames(JsonElement data, string place, string[] required, string[] optional)
    {
        if (data.ValueKind != JsonValueKind.Object) throw new FormatException($"{place}: expected fields in braces.");
        string[] names = data.EnumerateObject().Select(field => field.Name).ToArray();
        foreach (string name in required)
        {
            if (!names.Contains(name)) throw new FormatException($"{place}: {name} is missing.");
        }
        foreach (string name in names)
        {
            if (!required.Contains(name) && !optional.Contains(name))
                throw new FormatException($"{place}: {name} is not a known field.");
        }
    }
}
