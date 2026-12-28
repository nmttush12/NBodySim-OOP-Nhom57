using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.IO;

/// <summary>
/// Bộ sinh cụm thiên thể 3D theo phân bố cầu Plummer tái lập 100% qua IRng (Seed cố định).
/// Hỗ trợ sinh cụm N lớn (50..2000) cho Benchmark và Stress Test.
/// </summary>
public static class PlummerClusterGenerator
{
    public static SimulationModel GenerateCluster(int bodyCount, SimulationConfig config, IRng? customRng = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        if (bodyCount < 2)
            throw new OutOfDomainParameterException(nameof(bodyCount), $"Số thiên thể N phải ≥ 2 (nhận {bodyCount}).");

        IRng rng = customRng ?? new DeterministicRng(config.RandomSeed);

        double totalMass = 10.0; // M☉
        double scaleRadius = 2.5; // AU
        double mEach = totalMass / bodyCount;
        double g = config.GravityG;

        var positions = new Vector3D[bodyCount];
        var velocities = new Vector3D[bodyCount];
        var masses = new double[bodyCount];

        // Tạo một ngôi sao nặng ở tâm + các thiên thể/sao xung quanh để quỹ đạo xoay rõ rệt và đẹp mắt
        masses[0] = 3.0;
        positions[0] = Vector3D.Zero;
        velocities[0] = Vector3D.Zero;

        double remMass = (totalMass - masses[0]) / (bodyCount - 1);
        Vector3D comPos = Vector3D.Zero;
        Vector3D comMom = Vector3D.Zero;

        for (int i = 1; i < bodyCount; i++)
        {
            masses[i] = remMass * rng.NextDouble(0.7, 1.3);

            // Bán kính Plummer r = a / sqrt(u^(-2/3) - 1) giới hạn tránh quá xa
            double u = Math.Clamp(rng.NextDouble(), 0.02, 0.94);
            double r = scaleRadius / Math.Sqrt(Math.Pow(u, -2.0 / 3.0) - 1.0);
            r = Math.Clamp(r, 0.45, 14.0);

            double phi = rng.NextDouble(0.0, 2.0 * Math.PI);
            double z = rng.NextDouble(-0.22, 0.22) * r; // Hơi dẹt dạng đĩa thiên hà 3D
            double rPlane = Math.Sqrt(Math.Max(0.01, r * r - z * z));

            var pos = new Vector3D(rPlane * Math.Cos(phi), rPlane * Math.Sin(phi), z);

            // Vận tốc tiếp tuyến gần quỹ đạo tròn quanh tâm để cụm ổn định lâu dài
            double vCirc = Math.Sqrt(g * (masses[0] + totalMass * 0.25) / Math.Sqrt(r * r + 0.3));
            double vScale = rng.NextDouble(0.82, 1.08);
            var tangent = new Vector3D(-Math.Sin(phi), Math.Cos(phi), rng.NextDouble(-0.08, 0.08));
            var vel = tangent * (vCirc * vScale);

            positions[i] = pos;
            velocities[i] = vel;
            comPos += pos * masses[i];
            comMom += vel * masses[i];
        }

        double sumM = masses.Sum();
        Vector3D vShift = comMom / sumM;
        Vector3D rShift = comPos / sumM;

        string[] palette = ["#93C5FD", "#BAE6FD", "#FDE68A", "#FDBA74", "#C4B5FD", "#FCA5A5"];
        var bodies = new List<CelestialBody>(bodyCount);

        for (int i = 0; i < bodyCount; i++)
        {
            Vector3D p = positions[i] - rShift;
            Vector3D v = velocities[i] - vShift;

            if (i == 0)
            {
                bodies.Add(new Star("core_star", "Ngôi sao Trung tâm", new Mass(masses[0]), p, v, 2.5, "#FDB813", 0.34));
            }
            else
            {
                string color = palette[i % palette.Length];
                bodies.Add(new Planet($"body_{i}", $"Star-{i}", new Mass(masses[i]), p, v, 1e-4, false, "cluster", color, 0.07));
            }
        }

        return new SimulationModel(bodies, config);
    }
}
