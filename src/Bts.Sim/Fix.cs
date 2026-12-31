namespace Bts.Sim;

/// <summary>
/// Fixed-point number: a long with 16 fractional bits. Integer maths only, so every PC gets identical results.
/// Multiplication rounds down; division rounds toward zero. The intermediate value must fit in a long.
/// </summary>
public readonly struct Fix : IEquatable<Fix>
{
    private const int FractionBits = 16;

    public long Raw { get; }

    private Fix(long raw) => Raw = raw;

    public static Fix FromRaw(long raw) => new(raw);
    public static Fix FromInt(int value) => new((long)value << FractionBits);
    public static Fix Ratio(int num, int den) => new(((long)num << FractionBits) / den);

    public int ToIntFloor() => (int)(Raw >> FractionBits);

    public static Fix operator +(Fix a, Fix b) => new(a.Raw + b.Raw);
    public static Fix operator -(Fix a, Fix b) => new(a.Raw - b.Raw);
    public static Fix operator -(Fix a) => new(-a.Raw);
    public static Fix operator *(Fix a, Fix b) => new((a.Raw * b.Raw) >> FractionBits);
    public static Fix operator /(Fix a, Fix b) => new((a.Raw << FractionBits) / b.Raw);

    public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
    public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;
    public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
    public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
    public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
    public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;

    public static Fix Abs(Fix value) => value.Raw < 0 ? -value : value;
    public static Fix Min(Fix a, Fix b) => a < b ? a : b;
    public static Fix Max(Fix a, Fix b) => a > b ? a : b;
    public static Fix Clamp(Fix value, Fix min, Fix max) => Min(Max(value, min), max);

    public bool Equals(Fix other) => Raw == other.Raw;
    public override bool Equals(object? obj) => obj is Fix other && Equals(other);
    public override int GetHashCode() => Raw.GetHashCode();
    public override string ToString() => $"Fix(raw {Raw})";
}
