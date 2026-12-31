namespace Bts.Sim;

/// <summary>A 2D fixed-point vector. Y points up.</summary>
public readonly record struct FixVec2(Fix X, Fix Y)
{
    public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new(a.X - b.X, a.Y - b.Y);
}
