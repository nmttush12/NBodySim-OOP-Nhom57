using System.Diagnostics;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Runner;

/// <summary>
/// Bộ điều phối trung tâm (GoF Context cho Strategy + Subject cho Observer).
/// Chạy hoàn toàn độc lập UI (Headless).
/// </summary>
public sealed class SimulationRunner
{
    private readonly object _syncLock = new();
    private readonly List<ISimulationObserver> _observers = new();
    private IIntegrator _integrator;

    public SimulationModel Model { get; }
    public IIntegrator CurrentIntegrator => _integrator;
    public EnergySnapshot LastSnapshot { get; private set; }
    public IReadOnlyList<CollisionEvent> LastCollisions { get; private set; } = Array.Empty<CollisionEvent>();

    public SimulationRunner(SimulationModel model, IIntegrator integrator)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _integrator = integrator ?? throw new ArgumentNullException(nameof(integrator));
        LastSnapshot = Model.ComputeSnapshot(0.0);
    }

    public void Subscribe(ISimulationObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_syncLock)
        {
            if (!_observers.Contains(observer))
                _observers.Add(observer);
        }
    }

    public void Unsubscribe(ISimulationObserver observer)
    {
        lock (_syncLock)
        {
            _observers.Remove(observer);
        }
    }

    /// <summary>
    /// Hoán đổi cặp Integrator / ForceCalculator ngay tại Runtime mà không cần khởi tạo lại Model.
    /// </summary>
    public void SetIntegrator(IIntegrator newIntegrator)
    {
        ArgumentNullException.ThrowIfNull(newIntegrator);
        lock (_syncLock)
        {
            _integrator = newIntegrator;
            _integrator.ResetInternalState();
        }
    }

    public void AddBody(CelestialBody body)
    {
        lock (_syncLock)
        {
            Model.AddBody(body);
            _integrator.ResetInternalState();
            LastSnapshot = Model.ComputeSnapshot(0.0);
        }
    }

    public void ReverseVelocities()
    {
        lock (_syncLock)
        {
            Model.ReverseVelocities();
            _integrator.ResetInternalState();
            LastCollisions = Array.Empty<CollisionEvent>();
            LastSnapshot = Model.ComputeSnapshot(0.0);
        }
    }

    public void UpdateBodyProperties(string bodyId, Mass newMass, Vector3D newPosition, Vector3D newVelocity)
    {
        lock (_syncLock)
        {
            Model.UpdateBodyProperties(bodyId, newMass, newPosition, newVelocity);
            _integrator.ResetInternalState();
            LastCollisions = Array.Empty<CollisionEvent>();
            LastSnapshot = Model.ComputeSnapshot(0.0);
        }
    }

    public bool RemoveBody(string bodyId)
    {
        lock (_syncLock)
        {
            bool removed = Model.RemoveBody(bodyId);
            if (removed)
            {
                _integrator.ResetInternalState();
                LastCollisions = Array.Empty<CollisionEvent>();
                LastSnapshot = Model.ComputeSnapshot(0.0);
            }
            return removed;
        }
    }

    /// <summary>
    /// Thực thi đúng 1 bước mô phỏng (Step-by-step) với đo thời gian thực thi bằng Stopwatch.
    /// </summary>
    public EnergySnapshot StepOnce()
    {
        EnergySnapshot snap;
        ISimulationObserver[] snapshotObservers;

        lock (_syncLock)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                _integrator.Step(Model, Model.Config.StepSizeDt);
                if (Model.Config.EnableCollisions)
                {
                    var collisions = Model.ResolveCollisions();
                    LastCollisions = collisions;
                    if (collisions.Count > 0)
                        _integrator.ResetInternalState();
                }
                else
                {
                    LastCollisions = Array.Empty<CollisionEvent>();
                }
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                snap = Model.ComputeSnapshot(ms);
                LastSnapshot = snap;
                snapshotObservers = _observers.ToArray();
            }
            catch (NBodySimulationException ex)
            {
                sw.Stop();
                NotifyFaultUnsafe(ex);
                throw;
            }
        }

        for (int i = 0; i < snapshotObservers.Length; i++)
            snapshotObservers[i].OnStepCompleted(Model, snap);

        return snap;
    }

    public Task RunAsync(int maxSteps, int stepDelayMs = 0, CancellationToken cancellationToken = default)
        => RunAsync(maxSteps, () => stepDelayMs, null, cancellationToken);

    public async Task RunAsync(
        int maxSteps,
        Func<int> getStepDelayMs,
        Func<int>? getStepsPerBatch = null,
        CancellationToken cancellationToken = default)
    {
        if (maxSteps < 1)
            throw new OutOfDomainParameterException(nameof(maxSteps), "maxSteps phải ≥ 1.");
        ArgumentNullException.ThrowIfNull(getStepDelayMs);

        while (Model.StepCount < maxSteps && !cancellationToken.IsCancellationRequested)
        {
            int batch = Math.Max(1, getStepsPerBatch?.Invoke() ?? 1);
            for (int b = 0; b < batch && Model.StepCount < maxSteps && !cancellationToken.IsCancellationRequested; b++)
            {
                StepOnce();
            }

            int delayMs = Math.Max(0, getStepDelayMs());
            if (delayMs > 0)
                await Task.Delay(delayMs, cancellationToken);
            else
                await Task.Yield();
        }
    }

    public void Reset()
    {
        ISimulationObserver[] snapshotObservers;
        lock (_syncLock)
        {
            Model.ResetToInitial();
            _integrator.ResetInternalState();
            LastSnapshot = Model.ComputeSnapshot(0.0);
            snapshotObservers = _observers.ToArray();
        }

        for (int i = 0; i < snapshotObservers.Length; i++)
            snapshotObservers[i].OnReset(Model);
    }

    private void NotifyFaultUnsafe(NBodySimulationException ex)
    {
        var obs = _observers.ToArray();
        for (int i = 0; i < obs.Length; i++)
            obs[i].OnFault(ex);
    }
}
