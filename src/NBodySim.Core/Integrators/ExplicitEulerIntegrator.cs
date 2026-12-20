using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Bộ tích phân Euler hiện bậc 1 O(h) (Phân hệ TV1). Dùng làm mốc đối chứng hiện tượng trôi cơ năng.
/// </summary>
public sealed class ExplicitEulerIntegrator : AbstractOdeIntegrator
{
    public override string Id => "ExplicitEuler";
    public override string Name => "Explicit Euler O(h)";
    public override int ConvergenceOrderP => 1;

    public ExplicitEulerIntegrator(IForceCalculator forceCalculator) : base(forceCalculator)
    {
    }

    protected override void AdvanceCore(SimulationModel model, double dt)
    {
        var bodies = model.Bodies;
        int n = bodies.Count;

        Vector3D[] acc = _forceCalc.ComputeAccelerations(bodies, model.Config.SofteningEps, model.Config.GravityG);

        for (int i = 0; i < n; i++)
        {
            var b = bodies[i];
            Vector3D rNext = b.Position + b.Velocity * dt;
            Vector3D vNext = b.Velocity + acc[i] * dt;
            b.UpdateKinematics(rNext, vNext);
        }
    }
}
