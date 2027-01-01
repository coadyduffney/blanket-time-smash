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
public sealed record ShotData(
    int At, int X, int Y, int Speed, int Up, int Gravity, int Width, int Height, int Life, int Damage, int Angle,
    int Knockback, int Growth, Burst? Burst);

/// <summary>What bursts lies where it lands, and hits everyone in this area when its time is up or it is touched.</summary>
public sealed record Burst(int Ticks, int Width, int Height);

/// <param name="Ticks">How long the move lasts.</param>
/// <param name="ChargeAt">The tick at which holding the button charges the move, or 0 if it cannot be charged.</param>
/// <param name="Landing">How long landing in the middle of the move takes.</param>
/// <param name="Hits">If several reach someone at once, the first in the list counts.</param>
public sealed record Move(
    int Ticks, int ChargeAt, int Landing, Push? Push, HitArea[] Hits, GrabArea? Grab, Pummel? Pummel, Throw? Throw)
{
    public Rush[] Rushes { get; init; } = [];
    public ShotData? Shot { get; init; }

    /// <summary>Whoever is in the air at the end can do nothing but drift until they land.</summary>
    public bool IsHelpless { get; init; }
}

/// <summary>Reads and checks move data.</summary>
public static class Moves
{
    private const int MaxLength = 1000;

    /// <summary>The shared moveset that every character starts from.</summary>
    public static readonly Move[] Base = LoadBase();

    public static Move Get(MoveId id) => Base[(int)id];

    /// <summary>What a move is called in data files.</summary>
    public static string NameOf(MoveId id)
    {
        string name = id.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static Move[] LoadBase()
    {
        using Stream stream = typeof(Moves).Assembly.GetManifestResourceStream("base-moves.json")!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), "base-moves.json");
    }

    /// <summary>Reads every move, indexed by <see cref="MoveId"/>. Any mistake throws, naming where it is.</summary>
    public static Move[] Parse(string json, string file)
    {
        using JsonDocument document = ParseJson(json, file);
        JsonElement root = document.RootElement;
        MoveId[] ids = Enum.GetValues<MoveId>();
        CheckNames(root, file, ids.Where(id => id != MoveId.None).Select(NameOf).ToArray(), []);

        var moves = new Move[ids.Length];
        moves[0] = new Move(0, 0, 0, null, [], null, null, null);
        foreach (MoveId id in ids)
        {
            if (id != MoveId.None) moves[(int)id] = ReadMove(id, root.GetProperty(NameOf(id)), $"{file}: {NameOf(id)}");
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

        CheckNames(data, place, ["ticks", effect], effect == "hits" ? ["chargeAt", "landing", "push"] : ["push"]);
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
        return new Move(ticks, chargeAt, landing, push, hits, null, null, null);
    }

    /// <summary>A special is made of any of the pieces: hit areas, rushes, and something thrown or dropped.</summary>
    private static Move ReadSpecial(JsonElement data, string place)
    {
        CheckNames(data, place, ["ticks"], ["landing", "helpless", "hits", "rush", "shot"]);
        int ticks = Number(data, place, "ticks", 1, MaxLength);
        int landing = data.TryGetProperty("landing", out _) ? Number(data, place, "landing", 1, MaxLength) : 0;
        HitArea[] hits = data.TryGetProperty("hits", out _) ? ReadList(data, place, "hits", ticks, ReadHit) : [];
        Rush[] rushes = data.TryGetProperty("rush", out _) ? ReadList(data, place, "rush", ticks, ReadRush) : [];
        ShotData? shot = data.TryGetProperty("shot", out JsonElement shotData)
            ? ReadShot(shotData, $"{place}: shot", ticks)
            : null;
        if (hits.Length == 0 && shot is null) throw new FormatException($"{place}: it needs hits or a shot.");
        return new Move(ticks, 0, landing, null, hits, null, null, null)
        {
            Rushes = rushes,
            Shot = shot,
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

    private static Rush ReadRush(JsonElement data, string place, int ticks)
    {
        CheckNames(data, place, ["from", "to", "x", "y"], []);
        int from = Number(data, place, "from", 1, ticks);
        return new Rush(
            from, Number(data, place, "to", from, ticks), Number(data, place, "x", -50, 50),
            Number(data, place, "y", -50, 50));
    }

    private static ShotData ReadShot(JsonElement data, string place, int ticks)
    {
        CheckNames(
            data, place,
            ["at", "x", "y", "speed", "up", "gravity", "width", "height", "life", "damage", "angle", "knockback", "growth"],
            ["burst"]);
        Burst? burst = null;
        if (data.TryGetProperty("burst", out JsonElement burstData))
        {
            string burstPlace = $"{place}: burst";
            CheckNames(burstData, burstPlace, ["ticks", "width", "height"], []);
            burst = new Burst(
                Number(burstData, burstPlace, "ticks", 1, 60), Number(burstData, burstPlace, "width", 1, MaxLength),
                Number(burstData, burstPlace, "height", 1, MaxLength));
        }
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
            burst);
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

    private static int Number(JsonElement data, string place, string name, int min, int max)
    {
        JsonElement value = data.GetProperty(name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number) || number < min || number > max)
            throw new FormatException($"{place}: {name} has to be a whole number from {min} to {max}, not {value}.");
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
