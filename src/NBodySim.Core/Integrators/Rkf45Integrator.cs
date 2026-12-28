using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Bộ tích phân Runge-Kutta-Fehlberg bậc 4(5) với bước thời gian thích nghi tự động (Phân hệ TV1 — OCP).
/// Tự co nhỏ bước con khi thiên thể tiến sát tâm hấp dẫn và giãn bước khi ra xa.
/// </summary>
public sealed class Rkf45Integrator : AbstractOdeIntegrator
{
    private const double A21 = 1.0 / 4.0;
    private const double A31 = 3.0 / 32.0, A32 = 9.0 / 32.0;
    private const double A41 = 1932.0 / 2197.0, A42 = -7200.0 / 2197.0, A43 = 7296.0 / 2197.0;
    private const double A51 = 439.0 / 216.0, A52 = -8.0, A53 = 3680.0 / 513.0, A54 = -845.0 / 4104.0;
    private const double A61 = -8.0 / 27.0, A62 = 2.0, A63 = -3544.0 / 2565.0, A64 = 1859.0 / 4104.0, A65 = -11.0 / 40.0;

    private const double B4_1 = 25.0 / 216.0, B4_3 = 1408.0 / 2565.0, B4_4 = 2197.0 / 4104.0, B4_5 = -1.0 / 5.0;
    private const double B5_1 = 16.0 / 135.0, B5_3 = 6656.0 / 12825.0, B5_4 = 28561.0 / 56430.0, B5_5 = -9.0 / 50.0, B5_6 = 2.0 / 55.0;

    public double Tolerance { get; }
    public int LastSubStepCount { get; private set; }
    public double LastMinSubStep { get; private set; }

    public override string Id => "RKF45";
    public override string Name => "RKF45 Adaptive O(h⁴/⁵)";
    public override int ConvergenceOrderP => 4;

    public Rkf45Integrator(IForceCalculator forceCalculator, double tolerance = 1e-8) : base(forceCalculator)
    {
        Tolerance = tolerance > 0.0 ? tolerance : 1e-8;
    }

    protected override void AdvanceCore(SimulationModel model, double dt)
    {
        var bodies = model.Bodies;
        int n = bodies.Count;
        double eps = model.Config.SofteningEps;
        double g = model.Config.GravityG;

        var probes = new List<CelestialBody>(n);
        var r0 = new Vector3D[n];
        var v0 = new Vector3D[n];
        var r4 = new Vector3D[n];
        var v4 = new Vector3D[n];
        var r5 = new Vector3D[n];
        var v5 = new Vector3D[n];
        var k2r = new Vector3D[n];
        var k3r = new Vector3D[n];
        var k4r = new Vector3D[n];
        var k5r = new Vector3D[n];
        var k6r = new Vector3D[n];

        for (int i = 0; i < n; i++)
            probes.Add(bodies[i].DeepClone());

        double remaining = dt;
        double minH = dt / 1024.0;
        double h = dt;
        int subSteps = 0;
        const int maxSubSteps = 256;
        double minAcceptedH = dt;

        while (remaining > 1e-15 && subSteps < maxSubSteps)
        {
            if (h > remaining) h = remaining;

            for (int i = 0; i < n; i++)
            {
                r0[i] = bodies[i].Position;
                v0[i] = bodies[i].Velocity;
                probes[i].UpdateKinematics(r0[i], v0[i]);
            }

            Vector3D[] k1r = v0;
            Vector3D[] k1v = _forceCalc.ComputeAccelerations(probes, eps, g);

            for (int i = 0; i < n; i++)
            {
                k2r[i] = v0[i] + k1v[i] * (h * A21);
                probes[i].UpdateKinematics(r0[i] + k1r[i] * (h * A21), k2r[i]);
            }
            Vector3D[] k2v = _forceCalc.ComputeAccelerations(probes, eps, g);

            for (int i = 0; i < n; i++)
            {
                k3r[i] = v0[i] + (k1v[i] * A31 + k2v[i] * A32) * h;
                probes[i].UpdateKinematics(r0[i] + (k1r[i] * A31 + k2r[i] * A32) * h, k3r[i]);
            }
            Vector3D[] k3v = _forceCalc.ComputeAccelerations(probes, eps, g);

            for (int i = 0; i < n; i++)
            {
                k4r[i] = v0[i] + (k1v[i] * A41 + k2v[i] * A42 + k3v[i] * A43) * h;
                probes[i].UpdateKinematics(r0[i] + (k1r[i] * A41 + k2r[i] * A42 + k3r[i] * A43) * h, k4r[i]);
            }
            Vector3D[] k4v = _forceCalc.ComputeAccelerations(probes, eps, g);

            for (int i = 0; i < n; i++)
            {
                k5r[i] = v0[i] + (k1v[i] * A51 + k2v[i] * A52 + k3v[i] * A53 + k4v[i] * A54) * h;
                probes[i].UpdateKinematics(r0[i] + (k1r[i] * A51 + k2r[i] * A52 + k3r[i] * A53 + k4r[i] * A54) * h, k5r[i]);
            }
            Vector3D[] k5v = _forceCalc.ComputeAccelerations(probes, eps, g);

            for (int i = 0; i < n; i++)
            {
                k6r[i] = v0[i] + (k1v[i] * A61 + k2v[i] * A62 + k3v[i] * A63 + k4v[i] * A64 + k5v[i] * A65) * h;
                probes[i].UpdateKinematics(r0[i] + (k1r[i] * A61 + k2r[i] * A62 + k3r[i] * A63 + k4r[i] * A64 + k5r[i] * A65) * h, k6r[i]);
            }
            Vector3D[] k6v = _forceCalc.ComputeAccelerations(probes, eps, g);

            double err = 0.0;
            for (int i = 0; i < n; i++)
            {
                r4[i] = r0[i] + (k1r[i] * B4_1 + k3r[i] * B4_3 + k4r[i] * B4_4 + k5r[i] * B4_5) * h;
                v4[i] = v0[i] + (k1v[i] * B4_1 + k3v[i] * B4_3 + k4v[i] * B4_4 + k5v[i] * B4_5) * h;

                r5[i] = r0[i] + (k1r[i] * B5_1 + k3r[i] * B5_3 + k4r[i] * B5_4 + k5r[i] * B5_5 + k6r[i] * B5_6) * h;
                v5[i] = v0[i] + (k1v[i] * B5_1 + k3v[i] * B5_3 + k4v[i] * B5_4 + k5v[i] * B5_5 + k6v[i] * B5_6) * h;

                double er = (r5[i] - r4[i]).Norm() / (1.0 + r5[i].Norm());
                double ev = (v5[i] - v4[i]).Norm() / (1.0 + v5[i].Norm());
                double ei = Math.Max(er, ev);
                if (ei > err) err = ei;
            }

            if (err <= Tolerance || h <= minH || subSteps == maxSubSteps - 1)
            {
                for (int i = 0; i < n; i++)
                    bodies[i].UpdateKinematics(r5[i], v5[i]);

                if (h < minAcceptedH) minAcceptedH = h;
                remaining -= h;
                subSteps++;
            }

            double scale = err > 1e-16 ? 0.84 * Math.Pow(Tolerance / err, 0.2) : 2.5;
            scale = Math.Clamp(scale, 0.25, 2.5);
            h = Math.Clamp(h * scale, minH, Math.Max(minH, remaining));
        }

        LastSubStepCount = subSteps;
        LastMinSubStep = minAcceptedH;
    }
}
