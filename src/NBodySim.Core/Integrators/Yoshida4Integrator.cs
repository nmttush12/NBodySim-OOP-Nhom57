using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Bộ tích phân Yoshida bậc 4 O(h⁴) có tính chất Symplectic (Phân hệ TV1 — Mở rộng theo OCP).
/// Sử dụng sơ đồ chia tách 4 lần trôi (Drift) – 3 lần đẩy (Kick) bảo toàn cấu trúc Hamilton dài hạn.
/// </summary>
public sealed class Yoshida4Integrator : AbstractOdeIntegrator
{
    private static readonly double Cbrt2 = Math.Cbrt(2.0);
    private static readonly double W1 = 1.0 / (2.0 - Cbrt2);
    private static readonly double W0 = -Cbrt2 * W1;

    private static readonly double C1 = 0.5 * W1;
    private static readonly double C2 = 0.5 * (W0 + W1);
    private static readonly double C3 = C2;
    private static readonly double C4 = C1;

    private static readonly double D1 = W1;
    private static readonly double D2 = W0;
    private static readonly double D3 = W1;

    public override string Id => "Yoshida4";
    public override string Name => "Yoshida 4th-Order O(h⁴) [Symplectic]";
    public override int ConvergenceOrderP => 4;

    public Yoshida4Integrator(IForceCalculator forceCalculator) : base(forceCalculator)
    {
    }

    protected override void AdvanceCore(SimulationModel model, double dt)
    {
        var bodies = model.Bodies;
        int n = bodies.Count;
        double eps = model.Config.SofteningEps;
        double g = model.Config.GravityG;

        DriftAll(bodies, n, C1 * dt);
        KickAll(bodies, n, eps, g, D1 * dt);

        DriftAll(bodies, n, C2 * dt);
        KickAll(bodies, n, eps, g, D2 * dt);

        DriftAll(bodies, n, C3 * dt);
        KickAll(bodies, n, eps, g, D3 * dt);

        DriftAll(bodies, n, C4 * dt);
    }

    private static void DriftAll(IReadOnlyList<CelestialBody> bodies, int n, double stepDt)
    {
        for (int i = 0; i < n; i++)
        {
            var b = bodies[i];
            b.UpdateKinematics(b.Position + b.Velocity * stepDt, b.Velocity);
        }
    }

    private void KickAll(IReadOnlyList<CelestialBody> bodies, int n, double eps, double g, double stepDt)
    {
        Vector3D[] acc = _forceCalc.ComputeAccelerations(bodies, eps, g);
        for (int i = 0; i < n; i++)
        {
            var b = bodies[i];
            b.UpdateKinematics(b.Position, b.Velocity + acc[i] * stepDt);
        }
    }
}
