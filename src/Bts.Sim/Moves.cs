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
}

/// <summary>
/// An area that hits during some ticks of a move. X and Y are its lower left corner as seen from the feet of a
/// fighter who faces right. An angle of 0 launches forward, 90 up and 180 backward.
/// </summary>
/// <param name="Knockback">The launch speed at no damage, in units per tick.</param>
/// <param name="Growth">How much speed every 100% of damage adds.</param>
public sealed record HitArea(
    int From, int To, int X, int Y, int Width, int Height, int Damage, int Angle, int Knockback, int Growth);

/// <summary>Ticks during which a move on the ground carries the fighter forward.</summary>
public sealed record Push(int From, int To, int Speed);

/// <param name="Ticks">How long the move lasts.</param>
/// <param name="ChargeAt">The tick at which holding the button charges the move, or 0 if it cannot be charged.</param>
/// <param name="Landing">How long landing in the middle of the move takes.</param>
/// <param name="Hits">If several reach someone at once, the first in the list counts.</param>
public sealed record Move(int Ticks, int ChargeAt, int Landing, Push? Push, HitArea[] Hits);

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
        moves[0] = new Move(0, 0, 0, null, []);
        foreach (MoveId id in ids)
        {
            if (id != MoveId.None) moves[(int)id] = ReadMove(root.GetProperty(NameOf(id)), $"{file}: {NameOf(id)}");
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

    private static Move ReadMove(JsonElement data, string place)
    {
        CheckNames(data, place, ["ticks", "hits"], ["chargeAt", "landing", "push"]);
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

        JsonElement hitData = data.GetProperty("hits");
        if (hitData.ValueKind != JsonValueKind.Array || hitData.GetArrayLength() == 0)
            throw new FormatException($"{place}: hits has to be a list with at least one hit area.");
        HitArea[] hits = hitData.EnumerateArray()
            .Select((hit, i) => ReadHit(hit, $"{place}: hits[{i}]", ticks)).ToArray();

        int chargeAt = data.TryGetProperty("chargeAt", out _)
            ? Number(data, place, "chargeAt", 1, hits.Min(hit => hit.From) - 1)
            : 0;
        int landing = data.TryGetProperty("landing", out _) ? Number(data, place, "landing", 1, MaxLength) : 0;
        return new Move(ticks, chargeAt, landing, push, hits);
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
