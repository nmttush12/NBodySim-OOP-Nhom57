using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Tests.Mocks;

/// <summary>
/// Stub trường gia tốc hằng a = (ax, ay, az) để kiểm chứng độc lập TV1 tách khỏi thuật toán TV2.
/// </summary>
public sealed class StubConstantForceCalculator : IForceCalculator
{
    private readonly Vector3D _constantAccel;

    public string Id => "StubConst";
    public string Name => "Stub Constant Accel";
    public string ComplexityNotation => "O(N)";

    public StubConstantForceCalculator(Vector3D constantAccel)
    {
        _constantAccel = constantAccel;
    }

    public Vector3D[] ComputeAccelerations(IReadOnlyList<CelestialBody> bodies, double softeningEps, double gravityG)
    {
        var acc = new Vector3D[bodies.Count];
        for (int i = 0; i < acc.Length; i++)
            acc[i] = _constantAccel;
        return acc;
    }
}

/// <summary>
/// Stub dao động điều hòa a = -ω² r có nghiệm giải tích x(t) = x0*cos(ωt) để đo sai số Euler/Verlet/RK4.
/// </summary>
public sealed class StubHarmonicForceCalculator : IForceCalculator
{
    private readonly double _omegaSq;

    public string Id => "StubHarmonic";
    public string Name => "Stub Harmonic";
    public string ComplexityNotation => "O(N)";

    public StubHarmonicForceCalculator(double omega = 1.0)
    {
        _omegaSq = omega * omega;
    }

    public Vector3D[] ComputeAccelerations(IReadOnlyList<CelestialBody> bodies, double softeningEps, double gravityG)
    {
        var acc = new Vector3D[bodies.Count];
        for (int i = 0; i < bodies.Count; i++)
            acc[i] = bodies[i].Position * (-_omegaSq);
        return acc;
    }
}

/// <summary>
/// Spy Observer ghi nhận các sự kiện OnStepCompleted, OnReset, OnFault mà không cần mở giao diện WPF.
/// </summary>
public sealed class SpySimulationObserver : ISimulationObserver
{
    public int StepCompletedCount { get; private set; }
    public int ResetCount { get; private set; }
    public int FaultCount { get; private set; }
    public EnergySnapshot? LastSnapshot { get; private set; }
    public NBodySimulationException? LastFault { get; private set; }

    public void OnStepCompleted(SimulationModel model, EnergySnapshot snapshot)
    {
        StepCompletedCount++;
        LastSnapshot = snapshot;
    }

    public void OnReset(SimulationModel model)
    {
        ResetCount++;
    }

    public void OnFault(NBodySimulationException exception)
    {
        FaultCount++;
        LastFault = exception;
    }
}
