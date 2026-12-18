using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến biểu diễn hình lập phương không gian 3D cho cây Barnes-Hut Octree.
/// </summary>
public readonly struct BoundingBox3D : IEquatable<BoundingBox3D>
{
    public Vector3D Center { get; }
    public double HalfSize { get; }

    public double Width => HalfSize * 2.0;

    public BoundingBox3D(Vector3D center, double halfSize)
    {
        if (!double.IsFinite(halfSize) || halfSize <= 0.0)
            throw new OutOfDomainParameterException(nameof(halfSize), $"HalfSize của BoundingBox3D phải > 0 (nhận {halfSize}).");

        Center = center;
        HalfSize = halfSize;
    }

    public bool Contains(Vector3D p) =>
        p.X >= Center.X - HalfSize && p.X <= Center.X + HalfSize &&
        p.Y >= Center.Y - HalfSize && p.Y <= Center.Y + HalfSize &&
        p.Z >= Center.Z - HalfSize && p.Z <= Center.Z + HalfSize;

    /// <summary>
    /// Xác định chỉ số Octant 0..7 của điểm p so với tâm hộp.
    /// </summary>
    public int GetOctantIndex(Vector3D p)
    {
        int idx = 0;
        if (p.X >= Center.X) idx |= 1;
        if (p.Y >= Center.Y) idx |= 2;
        if (p.Z >= Center.Z) idx |= 4;
        return idx;
    }

    /// <summary>
    /// Tạo BoundingBox3D con cho một trong 8 góc phần tám (0..7).
    /// </summary>
    public BoundingBox3D SubOctant(int octantIndex)
    {
        if (octantIndex < 0 || octantIndex > 7)
            throw new OutOfDomainParameterException(nameof(octantIndex), $"Chỉ số Octant phải trong [0, 7] (nhận {octantIndex}).");

        double q = HalfSize * 0.5;
        double cx = Center.X + ((octantIndex & 1) != 0 ? q : -q);
        double cy = Center.Y + ((octantIndex & 2) != 0 ? q : -q);
        double cz = Center.Z + ((octantIndex & 4) != 0 ? q : -q);
        return new BoundingBox3D(new Vector3D(cx, cy, cz), q);
    }

    public static BoundingBox3D FromPositions(IEnumerable<Vector3D> positions)
    {
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
        bool any = false;

        foreach (var p in positions)
        {
            any = true;
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Z < minZ) minZ = p.Z;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
            if (p.Z > maxZ) maxZ = p.Z;
        }

        if (!any)
            return new BoundingBox3D(Vector3D.Zero, 1.0);

        var center = new Vector3D(0.5 * (minX + maxX), 0.5 * (minY + maxY), 0.5 * (minZ + maxZ));
        double span = Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ));
        double half = Math.Max(span * 0.5 * 1.05, 1e-3);
        return new BoundingBox3D(center, half);
    }

    public bool Equals(BoundingBox3D other) => Center.Equals(other.Center) && HalfSize.Equals(other.HalfSize);
    public override bool Equals(object? obj) => obj is BoundingBox3D other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Center, HalfSize);
    public static bool operator ==(BoundingBox3D left, BoundingBox3D right) => left.Equals(right);
    public static bool operator !=(BoundingBox3D left, BoundingBox3D right) => !left.Equals(right);
}
