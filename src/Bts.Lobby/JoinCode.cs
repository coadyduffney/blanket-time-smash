namespace Bts.Lobby;

/// <summary>The short code that a host reads out to their friends.</summary>
public static class JoinCode
{
    public const int Length = 5;

    /// <summary>Leaves out what is easily confused: I, L and 1, O and 0.</summary>
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Create(Random random) => new(random.GetItems<char>(Alphabet, Length));

    /// <summary>Accepts a code however it was typed or pasted: in any case, and with spaces or dashes.</summary>
    public static bool TryNormalize(string typed, out string code)
    {
        code = string.Concat(typed.Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();
        if (code.Length == Length && code.All(Alphabet.Contains))
            return true;

        code = "";
        return false;
    }
}
