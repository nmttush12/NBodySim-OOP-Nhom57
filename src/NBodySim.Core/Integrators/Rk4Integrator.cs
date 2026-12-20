using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Bộ tích phân Runge-Kutta cổ điển bậc 4 O(h⁴) (Phân hệ TV1).
/// Đạt độ chính xác cục bộ rất cao (4 lần gọi trường lực mỗi bước).
/// </summary>
public sealed class Rk4Integrator : AbstractOdeIntegrator
{
    public override string Id => "RK4";
    public override string Name => "Runge-Kutta RK4 O(h⁴)";
    public override int ConvergenceOrderP => 4;

    public Rk4Integrator(IForceCalculator forceCalculator) : base(forceCalculator)
    {
    }

    protected override void AdvanceCore(SimulationModel model, double dt)
    {
        var bodies = model.Bodies;
        int n = bodies.Count;
        double eps = model.Config.SofteningEps;
        double g = model.Config.GravityG;

        var r0 = new Vector3D[n];
        var v0 = new Vector3D[n];
        var probes = new List<CelestialBody>(n);

        for (int i = 0; i < n; i++)
        {
            r0[i] = bodies[i].Position;
            v0[i] = bodies[i].Velocity;
            probes.Add(bodies[i].DeepClone());
        }

        // Giai đoạn k1
        Vector3D[] k1r = v0;
        Vector3D[] k1v = _forceCalc.ComputeAccelerations(probes, eps, g);

        // Giai đoạn k2 tại t + dt/2
        double halfDt = 0.5 * dt;
        var k2r = new Vector3D[n];
        for (int i = 0; i < n; i++)
        {
            k2r[i] = v0[i] + k1v[i] * halfDt;
            probes[i].UpdateKinematics(r0[i] + k1r[i] * halfDt, k2r[i]);
        }
        Vector3D[] k2v = _forceCalc.ComputeAccelerations(probes, eps, g);

        // Giai đoạn k3 tại t + dt/2
        var k3r = new Vector3D[n];
        for (int i = 0; i < n; i++)
        {
            k3r[i] = v0[i] + k2v[i] * halfDt;
            probes[i].UpdateKinematics(r0[i] + k2r[i] * halfDt, k3r[i]);
        }
        Vector3D[] k3v = _forceCalc.ComputeAccelerations(probes, eps, g);

        // Giai đoạn k4 tại t + dt
        var k4r = new Vector3D[n];
        for (int i = 0; i < n; i++)
        {
            k4r[i] = v0[i] + k3v[i] * dt;
            probes[i].UpdateKinematics(r0[i] + k3r[i] * dt, k4r[i]);
        }
        Vector3D[] k4v = _forceCalc.ComputeAccelerations(probes, eps, g);

        // Tổ hợp trọng số RK4: (k1 + 2*k2 + 2*k3 + k4) / 6
        double dt6 = dt / 6.0;
        for (int i = 0; i < n; i++)
        {
            Vector3D rNext = r0[i] + (k1r[i] + k2r[i] * 2.0 + k3r[i] * 2.0 + k4r[i]) * dt6;
            Vector3D vNext = v0[i] + (k1v[i] + k2v[i] * 2.0 + k3v[i] * 2.0 + k4v[i]) * dt6;
            bodies[i].UpdateKinematics(rNext, vNext);
        }
    }
}
