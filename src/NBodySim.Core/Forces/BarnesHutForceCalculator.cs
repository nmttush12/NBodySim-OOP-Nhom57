using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Forces;

/// <summary>
/// Tính lực hấp dẫn phân cấp bằng cây 8 nhánh Octree 3D theo thuật toán Barnes-Hut O(N log N) (Phân hệ TV2).
/// </summary>
public sealed class BarnesHutForceCalculator : IForceCalculator
{
    public double Theta { get; }
    public IReadOnlyList<BoundingBox3D> LastOctreeBoxes { get; private set; } = Array.Empty<BoundingBox3D>();

    public string Id => "BarnesHut";
    public string Name => $"Barnes-Hut Octree (θ={Theta:0.##})";
    public string ComplexityNotation => "O(N log N)";

    public BarnesHutForceCalculator(double theta = 0.50)
    {
        if (!double.IsFinite(theta) || theta < 0.0 || theta > 1.2)
            throw new OutOfDomainParameterException(nameof(theta), $"Góc mở θ phải thuộc [0.0, 1.2] (nhận {theta}).");
        Theta = theta;
    }

    public Vector3D[] ComputeAccelerations(
        IReadOnlyList<CelestialBody> bodies,
        double softeningEps,
        double gravityG)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        if (!double.IsFinite(softeningEps) || softeningEps < 0.0)
            throw new OutOfDomainParameterException(nameof(softeningEps), "ε_soft phải ≥ 0.");
        if (!double.IsFinite(gravityG) || gravityG <= 0.0)
            throw new OutOfDomainParameterException(nameof(gravityG), "G phải > 0.");

        int n = bodies.Count;
        var acc = new Vector3D[n];
        if (n == 0)
        {
            LastOctreeBoxes = Array.Empty<BoundingBox3D>();
            return acc;
        }

        BoundingBox3D rootBox = BoundingBox3D.FromPositions(bodies.Select(b => b.Position));
        var root = new OctreeNode(rootBox);
        for (int i = 0; i < n; i++)
            root.Insert(bodies[i]);

        double epsSq = softeningEps * softeningEps;
        for (int i = 0; i < n; i++)
            acc[i] = root.EvaluateAcceleration(bodies[i], Theta, epsSq, gravityG);

        var boxes = new List<BoundingBox3D>();
        root.CollectBoxes(boxes, maxNodes: 350);
        LastOctreeBoxes = boxes;

        return acc;
    }
}
