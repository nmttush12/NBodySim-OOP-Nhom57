using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến biểu diễn khối lượng thiên thể (đơn vị M☉ - Khối lượng Mặt Trời).
/// Bảo toàn bất biến khối lượng dương (Value &gt; 0).
/// </summary>
public readonly struct Mass : IEquatable<Mass>, IComparable<Mass>
{
    public const double SolarMassKg = 1.98847e30;

    public double SolarMasses { get; }

    public Mass(double solarMasses)
    {
        if (!double.IsFinite(solarMasses) || solarMasses <= 0.0)
        {
            throw new OutOfDomainParameterException(
                nameof(solarMasses),
                $"Khối lượng thiên thể phải hữu hạn và > 0 (nhận {solarMasses}).");
        }
        SolarMasses = solarMasses;
    }

    public double ToKilograms() => SolarMasses * SolarMassKg;

    public static Mass operator +(Mass a, Mass b) => new(a.SolarMasses + b.SolarMasses);
    public static bool operator >(Mass a, Mass b) => a.SolarMasses > b.SolarMasses;
    public static bool operator <(Mass a, Mass b) => a.SolarMasses < b.SolarMasses;
    public static bool operator ==(Mass a, Mass b) => a.SolarMasses.Equals(b.SolarMasses);
    public static bool operator !=(Mass a, Mass b) => !a.SolarMasses.Equals(b.SolarMasses);

    public bool Equals(Mass other) => SolarMasses.Equals(other.SolarMasses);
    public override bool Equals(object? obj) => obj is Mass other && Equals(other);
    public override int GetHashCode() => SolarMasses.GetHashCode();
    public int CompareTo(Mass other) => SolarMasses.CompareTo(other.SolarMasses);
    public override string ToString() => $"{SolarMasses:G6} M☉";
}
