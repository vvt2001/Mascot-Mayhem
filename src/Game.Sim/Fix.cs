using System;

namespace Game.Sim;

/// <summary>
/// Fixed-point number with 16 fractional bits. Integer-only, so every machine gets the same result.
/// Keep products below 2^31 (positions up to ~20,000 are safe to square).
/// </summary>
public readonly struct Fix : IEquatable<Fix>, IComparable<Fix>
{
    public const int Shift = 16;
    public readonly long Raw;

    private Fix(long raw) => Raw = raw;

    public static readonly Fix Zero = new(0);
    public static readonly Fix One = new(1L << Shift);

    public static Fix FromRaw(long raw) => new(raw);
    public static Fix FromInt(int v) => new((long)v << Shift);
    public static Fix FromMilli(long v) => new((v << Shift) / 1000);

    public static Fix operator +(Fix a, Fix b) => new(a.Raw + b.Raw);
    public static Fix operator -(Fix a, Fix b) => new(a.Raw - b.Raw);
    public static Fix operator -(Fix a) => new(-a.Raw);
    // Division, not >>, so rounding is toward zero and movement is symmetric in both directions.
    public static Fix operator *(Fix a, Fix b) => new(checked(a.Raw * b.Raw) / (1L << Shift));
    public static Fix operator /(Fix a, Fix b) => new(checked(a.Raw * (1L << Shift)) / b.Raw);

    public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
    public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
    public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
    public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;
    public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
    public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;

    public static Fix Min(Fix a, Fix b) => a.Raw < b.Raw ? a : b;
    public static Fix Abs(Fix a) => a < Zero ? -a : a;
    public static Fix Max(Fix a, Fix b) => a.Raw > b.Raw ? a : b;

    public static Fix Sqrt(Fix v)
    {
        if (v.Raw < 0) throw new ArgumentOutOfRangeException(nameof(v));
        return new Fix((long)ISqrt(checked((ulong)v.Raw * (1UL << Shift))));
    }

    /// <summary>Largest integer whose square is not above n.</summary>
    public static ulong ISqrt(ulong n)
    {
        ulong result = 0, bit = 1UL << 62;
        while (bit > n) bit >>= 2;
        while (bit != 0)
        {
            if (n >= result + bit) { n -= result + bit; result = (result >> 1) + bit; }
            else result >>= 1;
            bit >>= 2;
        }
        return result;
    }

    public bool Equals(Fix other) => Raw == other.Raw;
    public override bool Equals(object? obj) => obj is Fix f && Equals(f);
    public override int GetHashCode() => (int)(Raw ^ (Raw >> 32));
    public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);

    /// <summary>For logs only. The view layer converts with Raw / 65536f.</summary>
    public override string ToString() => $"{Raw}/65536";
}

public readonly struct FixVec2
{
    public readonly Fix X, Y;
    public FixVec2(Fix x, Fix y) { X = x; Y = y; }

    public static FixVec2 operator +(FixVec2 a, FixVec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static FixVec2 operator -(FixVec2 a, FixVec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static FixVec2 operator *(FixVec2 a, Fix s) => new(a.X * s, a.Y * s);

    /// <summary>Use this for range checks: compare with range * range and skip the square root.</summary>
    public Fix LengthSquared => X * X + Y * Y;
    public Fix Length => Fix.Sqrt(LengthSquared);

    /// <summary>Moves toward target by at most step and never overshoots.</summary>
    public static FixVec2 MoveToward(FixVec2 from, FixVec2 to, Fix step)
    {
        FixVec2 d = to - from;
        Fix len = d.Length;
        if (len <= step) return to;
        return new FixVec2(from.X + d.X * step / len, from.Y + d.Y * step / len);
    }
}
