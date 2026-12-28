using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Forces;

/// <summary>
/// Tính lực hấp dẫn trực tiếp từng cặp O(N²) áp dụng đối xứng Định luật III Newton F_ij = -F_ji (Phân hệ TV2).
/// </summary>
public sealed class DirectSumForceCalculator : IForceCalculator
{
    public string Id => "DirectSum";
    public string Name => "Direct Sum Pairwise";
    public string ComplexityNotation => "O(N²)";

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
        double epsSq = softeningEps * softeningEps;

        for (int i = 0; i < n - 1; i++)
        {
            var bi = bodies[i];
            double mi = bi.Mass.SolarMasses;

            for (int j = i + 1; j < n; j++)
            {
                var bj = bodies[j];
                Vector3D diff = bj.Position - bi.Position;
                double distSq = diff.NormSq();
                double softened = distSq + epsSq;

                if (softened <= 0.0)
                    throw new SingularConfigurationException($"Va chạm kỳ dị r = 0 giữa '{bi.Name}' và '{bj.Name}' khi ε_soft = 0.");

                double invDist3 = gravityG / (softened * Math.Sqrt(softened));
                Vector3D forceOverGM = diff * invDist3;

                acc[i] += forceOverGM * bj.Mass.SolarMasses;
                acc[j] -= forceOverGM * mi;
            }
        }

        return acc;
    }
}
