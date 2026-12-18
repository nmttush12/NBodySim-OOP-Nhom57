using NBodySim.Core.Domain;

namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng Factory Method khởi tạo động cặp Integrator (TV1) và ForceCalculator (TV2) từ cấu hình.
/// </summary>
public interface ISolverFactory
{
    IReadOnlyCollection<string> AvailableIntegrators { get; }
    IReadOnlyCollection<string> AvailableForceCalculators { get; }

    IForceCalculator CreateForceCalculator(SimulationConfig config);
    IIntegrator CreateIntegrator(SimulationConfig config, IForceCalculator? customForceCalculator = null);
}
