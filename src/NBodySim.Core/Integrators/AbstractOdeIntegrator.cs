using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Integrators;

/// <summary>
/// Lớp trừu tượng áp dụng Template Method Pattern cho các bộ tích phân ODE (Phân hệ TV1).
/// Định nghĩa khung chuẩn: Kiểm tra dt > 0 → AdvanceCore() → Kiểm tra NaN/Inf → AdvanceTime().
/// </summary>
public abstract class AbstractOdeIntegrator : IIntegrator
{
    protected readonly IForceCalculator _forceCalc;

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract int ConvergenceOrderP { get; }
    public IForceCalculator ForceCalculator => _forceCalc;

    protected AbstractOdeIntegrator(IForceCalculator forceCalculator)
    {
        _forceCalc = forceCalculator ?? throw new ArgumentNullException(nameof(forceCalculator));
    }

    public void Step(SimulationModel model, double dt)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!double.IsFinite(dt) || dt <= 0.0)
            throw new OutOfDomainParameterException(nameof(dt), $"Bước thời gian dt phải > 0 (nhận {dt}).");

        AdvanceCore(model, dt);
        model.ValidateFiniteState();
        model.AdvanceTime(dt);
    }

    public virtual void ResetInternalState()
    {
    }

    protected abstract void AdvanceCore(SimulationModel model, double dt);
}
