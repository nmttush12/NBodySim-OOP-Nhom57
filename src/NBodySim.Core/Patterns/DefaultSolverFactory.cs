using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Forces;
using NBodySim.Core.Integrators;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Patterns;

/// <summary>
/// Factory Method + Registry cho phép đăng ký mở rộng thuật toán mới theo nguyên lý Đóng-Mở (OCP).
/// </summary>
public sealed class DefaultSolverFactory : ISolverFactory
{
    private readonly Dictionary<string, Func<IForceCalculator, IIntegrator>> _integrators =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Func<SimulationConfig, IForceCalculator>> _forceCalculators =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> AvailableIntegrators => _integrators.Keys;
    public IReadOnlyCollection<string> AvailableForceCalculators => _forceCalculators.Keys;

    public DefaultSolverFactory()
    {
        RegisterIntegrator("ExplicitEuler", fc => new ExplicitEulerIntegrator(fc));
        RegisterIntegrator("VelocityVerlet", fc => new VelocityVerletIntegrator(fc));
        RegisterIntegrator("Yoshida4", fc => new Yoshida4Integrator(fc));
        RegisterIntegrator("RK4", fc => new Rk4Integrator(fc));
        RegisterIntegrator("RKF45", fc => new Rkf45Integrator(fc));

        RegisterForceCalculator("DirectSum", _ => new DirectSumForceCalculator());
        RegisterForceCalculator("BarnesHut", cfg => new BarnesHutForceCalculator(cfg.BarnesHutTheta));
    }

    public void RegisterIntegrator(string id, Func<IForceCalculator, IIntegrator> creator)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new OutOfDomainParameterException(nameof(id), "Id bộ tích phân không được rỗng.");
        _integrators[id] = creator ?? throw new ArgumentNullException(nameof(creator));
    }

    public void RegisterForceCalculator(string id, Func<SimulationConfig, IForceCalculator> creator)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new OutOfDomainParameterException(nameof(id), "Id bộ tính lực không được rỗng.");
        _forceCalculators[id] = creator ?? throw new ArgumentNullException(nameof(creator));
    }

    public IForceCalculator CreateForceCalculator(SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        if (!_forceCalculators.TryGetValue(config.ForceCalcId, out var creator))
            throw new OutOfDomainParameterException(nameof(config.ForceCalcId), $"Không tìm thấy bộ tính lực '{config.ForceCalcId}'.");

        return creator(config);
    }

    public IIntegrator CreateIntegrator(SimulationConfig config, IForceCalculator? customForceCalculator = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        if (!_integrators.TryGetValue(config.IntegratorId, out var creator))
            throw new OutOfDomainParameterException(nameof(config.IntegratorId), $"Không tìm thấy bộ tích phân '{config.IntegratorId}'.");

        IForceCalculator fc = customForceCalculator ?? CreateForceCalculator(config);
        return creator(fc);
    }
}
