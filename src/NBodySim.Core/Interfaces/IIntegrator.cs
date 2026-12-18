using NBodySim.Core.Domain;

namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng Strategy cho các bộ tích phân ODE (Phân hệ TV1).
/// </summary>
public interface IIntegrator
{
    string Id { get; }
    string Name { get; }
    int ConvergenceOrderP { get; }
    IForceCalculator ForceCalculator { get; }

    void Step(SimulationModel model, double dt);
    void ResetInternalState();
}
