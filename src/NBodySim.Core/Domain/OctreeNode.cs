using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Nút cây không gian 8 nhánh 3D (Octree) dùng cho thuật toán Barnes-Hut O(N log N) (Phân hệ TV2).
/// </summary>
public sealed class OctreeNode
{
    public const int MaxDepth = 24;

    private OctreeNode?[]? _children;
    private CelestialBody? _singleBody;
    private List<CelestialBody>? _coincidentFallback;
    private bool _isInternal;
    private double _comX;
    private double _comY;
    private double _comZ;
    private readonly double _widthSq;

    public BoundingBox3D Bounds { get; }
    public double TotalMass { get; private set; }
    public Vector3D CenterOfMass => new(_comX, _comY, _comZ);

    public OctreeNode(BoundingBox3D bounds)
    {
        Bounds = bounds;
        double w = bounds.Width;
        _widthSq = w * w;
    }

    public void Insert(CelestialBody body, int depth = 0)
    {
        Vector3D pos = body.Position;
        if (!Bounds.Contains(pos))
            return;

        double m = body.Mass.SolarMasses;

        // Cập nhật tâm khối tổng hợp bằng biến vô hướng (tránh cấp phát Vector3D lặp lại)
        double oldM = TotalMass;
        double newTotalMass = oldM + m;
        if (oldM == 0.0)
        {
            _comX = pos.X;
            _comY = pos.Y;
            _comZ = pos.Z;
        }
        else
        {
            double invM = 1.0 / newTotalMass;
            _comX = (_comX * oldM + pos.X * m) * invM;
            _comY = (_comY * oldM + pos.Y * m) * invM;
            _comZ = (_comZ * oldM + pos.Z * m) * invM;
        }
        TotalMass = newTotalMass;

        if (!_isInternal && _singleBody is null && _coincidentFallback is null)
        {
            _singleBody = body;
            return;
        }

        // Tránh đệ quy vô hạn nếu hai thiên thể quá sát hoặc trùng nhau ở độ sâu MaxDepth
        if (depth >= MaxDepth)
        {
            _isInternal = false;
            _coincidentFallback ??= new List<CelestialBody>();
            if (_singleBody is not null)
            {
                _coincidentFallback.Add(_singleBody);
                _singleBody = null;
            }
            _coincidentFallback.Add(body);
            return;
        }

        if (!_isInternal)
        {
            _isInternal = true;
            var existing = _singleBody!;
            _singleBody = null;
            InsertIntoChild(existing, depth + 1);
        }

        InsertIntoChild(body, depth + 1);
    }

    private void InsertIntoChild(CelestialBody body, int nextDepth)
    {
        int octant = Bounds.GetOctantIndex(body.Position);
        _children ??= new OctreeNode?[8];
        _children[octant] ??= new OctreeNode(Bounds.SubOctant(octant));
        _children[octant]!.Insert(body, nextDepth);
    }

    /// <summary>
    /// Tính gia tốc hấp dẫn tác dụng lên thiên thể target theo tiêu chuẩn Barnes-Hut (s / d &lt; θ).
    /// </summary>
    public Vector3D EvaluateAcceleration(CelestialBody target, double theta, double epsSq, double gravityG)
    {
        Vector3D tp = target.Position;
        double ax = 0.0, ay = 0.0, az = 0.0;
        EvaluateCore(tp.X, tp.Y, tp.Z, target, theta * theta, epsSq, gravityG, ref ax, ref ay, ref az);
        return new Vector3D(ax, ay, az);
    }

    private void EvaluateCore(
        double tx, double ty, double tz,
        CelestialBody target,
        double thetaSq,
        double epsSq,
        double gravityG,
        ref double ax, ref double ay, ref double az)
    {
        if (TotalMass <= 0.0)
            return;

        // Trường hợp nút lá đơn
        if (!_isInternal && _singleBody is not null && _coincidentFallback is null)
        {
            if (ReferenceEquals(_singleBody, target))
                return;

            AccumulatePairwise(tx, ty, tz, _singleBody.Position, _singleBody.Mass.SolarMasses, epsSq, gravityG, ref ax, ref ay, ref az);
            return;
        }

        // Trường hợp nhiều thiên thể gần trùng nhau ở MaxDepth
        if (_coincidentFallback is not null)
        {
            for (int i = 0; i < _coincidentFallback.Count; i++)
            {
                var b = _coincidentFallback[i];
                if (!ReferenceEquals(b, target))
                    AccumulatePairwise(tx, ty, tz, b.Position, b.Mass.SolarMasses, epsSq, gravityG, ref ax, ref ay, ref az);
            }
            return;
        }

        double dx = _comX - tx;
        double dy = _comY - ty;
        double dz = _comZ - tz;
        double distSq = dx * dx + dy * dy + dz * dz;

        // Tiêu chuẩn Barnes-Hut bình phương: s^2 < θ^2 * d^2 (tránh Sqrt và khởi tạo Vector3D)
        if (distSq > 0.0 && _widthSq < thetaSq * distSq)
        {
            double softened = distSq + epsSq;
            double factor = TotalMass * gravityG / (softened * Math.Sqrt(softened));
            ax += dx * factor;
            ay += dy * factor;
            az += dz * factor;
            return;
        }

        var children = _children;
        if (children is not null)
        {
            for (int i = 0; i < 8; i++)
            {
                var child = children[i];
                if (child is not null)
                    child.EvaluateCore(tx, ty, tz, target, thetaSq, epsSq, gravityG, ref ax, ref ay, ref az);
            }
        }
    }

    public void CollectBoxes(List<BoundingBox3D> targetList, int maxNodes = 400)
    {
        if (targetList.Count >= maxNodes)
            return;

        targetList.Add(Bounds);
        if (_children is not null)
        {
            for (int i = 0; i < 8; i++)
            {
                _children[i]?.CollectBoxes(targetList, maxNodes);
            }
        }
    }

    private static void AccumulatePairwise(
        double tx, double ty, double tz,
        Vector3D sourcePos, double sourceMass,
        double epsSq, double gravityG,
        ref double ax, ref double ay, ref double az)
    {
        double dx = sourcePos.X - tx;
        double dy = sourcePos.Y - ty;
        double dz = sourcePos.Z - tz;
        double softened = dx * dx + dy * dy + dz * dz + epsSq;
        if (softened <= 0.0)
            throw new SingularConfigurationException("Khoảng cách r = 0 giữa hai thiên thể khi ε_soft = 0.");

        double factor = sourceMass * gravityG / (softened * Math.Sqrt(softened));
        ax += dx * factor;
        ay += dy * factor;
        az += dz * factor;
    }
}
