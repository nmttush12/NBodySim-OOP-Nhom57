using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng Observer tách tầng Core Headless khỏi UI (WebView2/ScottPlot) và tầng xuất CSV.
/// </summary>
public interface ISimulationObserver
{
    void OnStepCompleted(SimulationModel model, EnergySnapshot snapshot);
    void OnReset(SimulationModel model);
    void OnFault(NBodySimulationException exception);
}
