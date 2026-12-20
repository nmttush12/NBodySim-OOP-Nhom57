using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Bộ tích phân Velocity Verlet bậc 2 O(h²) có tính chất Symplectic (Phân hệ TV1).
/// Bảo toàn năng lượng dài hạn cho quỹ đạo thiên thể với chi phí 1 lần gọi lực/bước.
/// </summary>
public sealed class VelocityVerletIntegrator : AbstractOdeIntegrator
{
    private Vector3D[]? _cachedAcc;

    public override string Id => "VelocityVerlet";
    public override string Name => "Velocity Verlet O(h²) [Symplectic]";
    public override int ConvergenceOrderP => 2;

    public VelocityVerletIntegrator(IForceCalculator forceCalculator) : base(forceCalculator)
    {
    }

    public override void ResetInternalState()
    {
        _cachedAcc = null;
    }

    protected override void AdvanceCore(SimulationModel model, double dt)
    {
        var bodies = model.Bodies;
        int n = bodies.Count;
        double eps = model.Config.SofteningEps;
        double g = model.Config.GravityG;

        if (_cachedAcc is null || _cachedAcc.Length != n)
            _cachedAcc = _forceCalc.ComputeAccelerations(bodies, eps, g);

        var vHalf = new Vector3D[n];
        double halfDt = 0.5 * dt;

        // Nửa bước vận tốc & trọn bước vị trí
        for (int i = 0; i < n; i++)
        {
            var b = bodies[i];
            vHalf[i] = b.Velocity + _cachedAcc[i] * halfDt;
            Vector3D rNext = b.Position + vHalf[i] * dt;
            b.UpdateKinematics(rNext, vHalf[i]);
        }

        // Tính gia tốc tại vị trí mới r(t + dt)
        Vector3D[] aNew = _forceCalc.ComputeAccelerations(bodies, eps, g);

        // Hoàn tất nửa bước vận tốc còn lại
        for (int i = 0; i < n; i++)
        {
            var b = bodies[i];
            Vector3D vNext = vHalf[i] + aNew[i] * halfDt;
            b.UpdateKinematics(b.Position, vNext);
        }

        _cachedAcc = aNew;
    }
}
