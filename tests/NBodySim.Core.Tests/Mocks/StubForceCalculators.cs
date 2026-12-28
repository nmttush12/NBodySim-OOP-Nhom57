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

/// <summary>
/// Stub bộ tích phân IIntegrator (phân hệ TV1) để kiểm thử cô lập Barnes-Hut, DirectSum và CsvExporter (TV2).
/// </summary>
public sealed class StubRecordingIntegrator : IIntegrator
{
    public string Id => "StubIntegrator";
    public string Name => "Stub Recording Integrator";
    public int ConvergenceOrderP => 1;
    public IForceCalculator ForceCalculator { get; }

    public int StepCalls { get; private set; }
    public int ResetCalls { get; private set; }
    public Vector3D[]? LastAccelerations { get; private set; }

    public StubRecordingIntegrator(IForceCalculator forceCalculator)
    {
        ForceCalculator = forceCalculator ?? throw new ArgumentNullException(nameof(forceCalculator));
    }

    public void Step(SimulationModel model, double dt)
    {
        ArgumentNullException.ThrowIfNull(model);
        LastAccelerations = ForceCalculator.ComputeAccelerations(
            model.Bodies,
            model.Config.SofteningEps,
            model.Config.GravityG);
        StepCalls++;
        model.AdvanceTime(dt);
    }

    public void ResetInternalState()
    {
        ResetCalls++;
    }
}

/// <summary>
/// Stub bộ sinh số ngẫu nhiên IRng tất định theo dãy mẫu để kiểm thử PlummerClusterGenerator không phụ thuộc RNG thật.
/// </summary>
public sealed class StubSequenceRng : IRng
{
    private static readonly double[] DefaultSequence =
        [0.23, 0.71, 0.41, 0.87, 0.13, 0.59, 0.37, 0.83, 0.29, 0.67];

    private int _index;

    public int Seed { get; }
    public int NextDoubleCalls { get; private set; }

    public StubSequenceRng(int seed = 42)
    {
        Seed = seed;
    }

    public double NextDouble()
    {
        double value = DefaultSequence[_index % DefaultSequence.Length];
        _index++;
        NextDoubleCalls++;
        return value;
    }

    public double NextDouble(double minInclusive, double maxExclusive)
    {
        return minInclusive + (maxExclusive - minInclusive) * NextDouble();
    }
}
