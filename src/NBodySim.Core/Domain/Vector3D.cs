using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến biểu diễn vector trong không gian 3D (đơn vị AU hoặc AU/yr).
/// Hỗ trợ nạp chồng toán tử toán học chuẩn.
/// </summary>
public readonly struct Vector3D : IEquatable<Vector3D>
{
    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    public static Vector3D Zero => new(0.0, 0.0, 0.0);

    public Vector3D(double x, double y, double z)
    {
        if (double.IsNaN(x) || double.IsInfinity(x) ||
            double.IsNaN(y) || double.IsInfinity(y) ||
            double.IsNaN(z) || double.IsInfinity(z))
        {
            throw new NumericalInstabilityException($"Vector3D chứa giá trị không hữu hạn: ({x}, {y}, {z}).");
        }

        X = x;
        Y = y;
        Z = z;
    }

    public bool IsFinite() =>
        double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public double NormSq() => X * X + Y * Y + Z * Z;

    public double Norm() => Math.Sqrt(NormSq());

    public double Dot(Vector3D other) => X * other.X + Y * other.Y + Z * other.Z;

    public Vector3D Cross(Vector3D other) => new(
        Y * other.Z - Z * other.Y,
        Z * other.X - X * other.Z,
        X * other.Y - Y * other.X);

    public double DistanceSqTo(Vector3D other)
    {
        double dx = X - other.X;
        double dy = Y - other.Y;
        double dz = Z - other.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    public double DistanceTo(Vector3D other) => Math.Sqrt(DistanceSqTo(other));

    public Vector3D Normalized()
    {
        double len = Norm();
        if (len <= 0.0)
            throw new SingularConfigurationException("Không thể chuẩn hóa vector 0.");
        return this / len;
    }

    public bool NearlyEquals(Vector3D other, double epsilon = 1e-9) =>
        Math.Abs(X - other.X) <= epsilon &&
        Math.Abs(Y - other.Y) <= epsilon &&
        Math.Abs(Z - other.Z) <= epsilon;

    public static Vector3D operator +(Vector3D a, Vector3D b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3D operator -(Vector3D a, Vector3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vector3D operator -(Vector3D a) => new(-a.X, -a.Y, -a.Z);
    public static Vector3D operator *(Vector3D a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public static Vector3D operator *(double k, Vector3D a) => new(a.X * k, a.Y * k, a.Z * k);
    public static Vector3D operator /(Vector3D a, double k)
    {
        if (k == 0.0)
            throw new SingularConfigurationException("Chia Vector3D cho 0.");
        return new(a.X / k, a.Y / k, a.Z / k);
    }

    public bool Equals(Vector3D other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
    public override bool Equals(object? obj) => obj is Vector3D other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    public static bool operator ==(Vector3D left, Vector3D right) => left.Equals(right);
    public static bool operator !=(Vector3D left, Vector3D right) => !left.Equals(right);

    public override string ToString() => $"({X:G6}, {Y:G6}, {Z:G6})";
}
