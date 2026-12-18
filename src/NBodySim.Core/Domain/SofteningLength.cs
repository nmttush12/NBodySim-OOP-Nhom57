using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến biểu diễn tham số làm mềm Plummer ε_soft (đơn vị AU) để tránh kỳ dị chia 0.
/// </summary>
public readonly struct SofteningLength : IEquatable<SofteningLength>
{
    public double ValueAu { get; }

    public SofteningLength(double valueAu)
    {
        if (!double.IsFinite(valueAu) || valueAu < 0.0)
        {
            throw new OutOfDomainParameterException(
                nameof(valueAu),
                $"Tham số làm mềm ε_soft phải hữu hạn và ≥ 0 (nhận {valueAu}).");
        }
        ValueAu = valueAu;
    }

    public double Squared() => ValueAu * ValueAu;

    public bool Equals(SofteningLength other) => ValueAu.Equals(other.ValueAu);
    public override bool Equals(object? obj) => obj is SofteningLength other && Equals(other);
    public override int GetHashCode() => ValueAu.GetHashCode();
    public static bool operator ==(SofteningLength left, SofteningLength right) => left.Equals(right);
    public static bool operator !=(SofteningLength left, SofteningLength right) => !left.Equals(right);
    public override string ToString() => $"{ValueAu:G4} AU";
}
