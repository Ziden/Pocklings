namespace Pocklings.GameLogic.Core;

using System;

public readonly struct FixedPoint : IEquatable<FixedPoint>, IComparable<FixedPoint>
{
    private readonly long _rawValue;
    public const long Scale = 65536L; // Q16.16
    
    private FixedPoint(long rawValue)
    {
        _rawValue = rawValue;
    }

    public static FixedPoint FromInt(int value) => new FixedPoint((long)value * Scale);
    public static FixedPoint FromRaw(long raw) => new FixedPoint(raw);
    public static FixedPoint ConstantsOne => new FixedPoint(Scale);
    public static FixedPoint ConstantsZero => new FixedPoint(0);

    public static FixedPoint operator +(FixedPoint a, FixedPoint b) => new FixedPoint(a._rawValue + b._rawValue);
    public static FixedPoint operator -(FixedPoint a, FixedPoint b) => new FixedPoint(a._rawValue - b._rawValue);
    public static FixedPoint operator *(FixedPoint a, FixedPoint b) => new FixedPoint((a._rawValue * b._rawValue) / Scale);
    public static FixedPoint operator /(FixedPoint a, FixedPoint b) => new FixedPoint((a._rawValue * Scale) / b._rawValue);

    // explicit conversion to/from float just for godot UI if needed
    public static explicit operator float(FixedPoint fp) => (float)fp._rawValue / Scale;
    public static explicit operator double(FixedPoint fp) => (double)fp._rawValue / Scale;
    public static explicit operator FixedPoint(float f) => new FixedPoint((long)(f * Scale));
    public static explicit operator FixedPoint(double d) => new FixedPoint((long)(d * Scale));

    // Implicit from int
    public static implicit operator FixedPoint(int value) => FromInt(value);
    
    // Explicit to int
    public static explicit operator int(FixedPoint fp) => (int)(fp._rawValue / Scale);

    public int ToInt() => (int)(_rawValue / Scale);

    public bool Equals(FixedPoint other) => _rawValue == other._rawValue;
    public override bool Equals(object? obj) => obj is FixedPoint other && Equals(other);
    public override int GetHashCode() => _rawValue.GetHashCode();

    public int CompareTo(FixedPoint other) => _rawValue.CompareTo(other._rawValue);

    public static bool operator ==(FixedPoint a, FixedPoint b) => a._rawValue == b._rawValue;
    public static bool operator !=(FixedPoint a, FixedPoint b) => a._rawValue != b._rawValue;
    public static bool operator >(FixedPoint a, FixedPoint b) => a._rawValue > b._rawValue;
    public static bool operator <(FixedPoint a, FixedPoint b) => a._rawValue < b._rawValue;
    public static bool operator >=(FixedPoint a, FixedPoint b) => a._rawValue >= b._rawValue;
    public static bool operator <=(FixedPoint a, FixedPoint b) => a._rawValue <= b._rawValue;

    public override string ToString() => ((decimal)_rawValue / Scale).ToString("G");
}
