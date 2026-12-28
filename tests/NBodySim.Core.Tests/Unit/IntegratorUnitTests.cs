using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Integrators;
using NBodySim.Core.Runner;
using NBodySim.Core.Tests.Mocks;

namespace NBodySim.Core.Tests.Unit;

public sealed class IntegratorUnitTests
{
    private static SimulationModel CreateSingleMoverModel(Vector3D r0, Vector3D v0, double dt = 0.01)
    {
        var cfg = new SimulationConfig { StepSizeDt = dt, SofteningEps = 0.0 };
        var bodies = new CelestialBody[]
        {
            new Planet("p1", "Probe", new Mass(1.0), r0, v0),
            new Star("ref", "Ref", new Mass(1.0), new Vector3D(10, 0, 0), Vector3D.Zero),
        };
        return new SimulationModel(bodies, cfg);
    }

    [Fact]
    public void ExplicitEuler_ConstantAcceleration_MatchesFirstOrderFormula()
    {
        // Arrange (dùng Stub TV2)
        var stubForce = new StubConstantForceCalculator(new Vector3D(2.0, -1.0, 0.0));
        var euler = new ExplicitEulerIntegrator(stubForce);
        var model = CreateSingleMoverModel(new Vector3D(1.0, 0.0, 0.0), new Vector3D(0.0, 3.0, 0.0), dt: 0.5);

        // Act
        euler.Step(model, 0.5);

        // Assert: r1 = (1,0,0) + (0,3,0)*0.5 = (1, 1.5, 0); v1 = (0,3,0) + (2,-1,0)*0.5 = (1, 2.5, 0)
        Assert.True(model.Bodies[0].Position.NearlyEquals(new Vector3D(1.0, 1.5, 0.0), 1e-12));
        Assert.True(model.Bodies[0].Velocity.NearlyEquals(new Vector3D(1.0, 2.5, 0.0), 1e-12));
    }

    [Fact]
    public void VelocityVerlet_ConstantAcceleration_MatchesExactKinematicsWithinMachinePrecision()
    {
        // Arrange: Với gia tốc không đổi, Velocity Verlet cho nghiệm vị trí chính xác tuyệt đối r = r0 + v0*t + 0.5*a*t²
        var a = new Vector3D(2.5, -1.2, 0.4);
        var verlet = new VelocityVerletIntegrator(new StubConstantForceCalculator(a));
        var r0 = new Vector3D(0.0, 1.0, 0.0);
        var v0 = new Vector3D(1.0, 0.5, -0.2);
        var model = CreateSingleMoverModel(r0, v0, dt: 0.1);

        // Act
        for (int k = 0; k < 10; k++)
            verlet.Step(model, 0.1);

        double t = 1.0;
        Vector3D exactR = r0 + v0 * t + a * (0.5 * t * t);
        Vector3D exactV = v0 + a * t;

        // Assert
        Assert.True(model.Bodies[0].Position.NearlyEquals(exactR, 1e-12));
        Assert.True(model.Bodies[0].Velocity.NearlyEquals(exactV, 1e-12));
    }

    [Fact]
    public void Rk4Integrator_HarmonicOscillator_MatchesCosineAnalyticalSolutionWithinTolerance()
    {
        // Arrange: x'' = -x, x(0) = 1, v(0) = 0 ⇒ x(t) = cos(t), v(t) = -sin(t)
        var rk4 = new Rk4Integrator(new StubHarmonicForceCalculator(omega: 1.0));
        var model = CreateSingleMoverModel(new Vector3D(1.0, 0.0, 0.0), Vector3D.Zero, dt: 0.05);

        // Act: 40 bước * 0.05 = 2.0 s
        for (int k = 0; k < 40; k++)
            rk4.Step(model, 0.05);

        double exactX = Math.Cos(2.0);
        double exactV = -Math.Sin(2.0);

        // Assert
        Assert.InRange(Math.Abs(model.Bodies[0].Position.X - exactX), 0.0, 1e-7);
        Assert.InRange(Math.Abs(model.Bodies[0].Velocity.X - exactV), 0.0, 1e-7);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.01)]
    [InlineData(double.NaN)]
    public void AbstractOdeIntegrator_InvalidDt_ThrowsOutOfDomainParameterException(double badDt)
    {
        var solver = new VelocityVerletIntegrator(new StubConstantForceCalculator(Vector3D.Zero));
        var model = CreateSingleMoverModel(Vector3D.Zero, Vector3D.Zero);

        Assert.Throws<OutOfDomainParameterException>(() => solver.Step(model, badDt));
    }

    [Fact]
    public void SimulationRunner_StepOnceAndReset_NotifiesObserverAccurately()
    {
        // Arrange
        var spy = new SpySimulationObserver();
        var model = CreateSingleMoverModel(new Vector3D(1, 0, 0), new Vector3D(0, 1, 0), dt: 0.01);
        var runner = new SimulationRunner(model, new VelocityVerletIntegrator(new StubHarmonicForceCalculator(1.0)));
        runner.Subscribe(spy);

        // Act
        runner.StepOnce();
        runner.StepOnce();
        runner.StepOnce();
        int stepsAfterRun = runner.Model.StepCount;
        runner.Reset();

        // Assert
        Assert.Equal(3, stepsAfterRun);
        Assert.Equal(3, spy.StepCompletedCount);
        Assert.Equal(1, spy.ResetCount);
        Assert.Equal(0, runner.Model.StepCount);
        Assert.InRange(runner.Model.CurrentTime, 0.0, 1e-12);
    }

    [Fact]
    public void SimulationRunner_RuntimeSwapStrategy_SwitchesIntegratorWithoutResettingModel()
    {
        // Arrange
        var stubForce = new StubHarmonicForceCalculator(1.0);
        var model = CreateSingleMoverModel(new Vector3D(1, 0, 0), Vector3D.Zero, dt: 0.01);
        var runner = new SimulationRunner(model, new ExplicitEulerIntegrator(stubForce));

        // Act
        runner.StepOnce();
        runner.SetIntegrator(new Rk4Integrator(stubForce));
        runner.StepOnce();

        // Assert
        Assert.Equal(2, runner.Model.StepCount);
        Assert.Equal("RK4", runner.CurrentIntegrator.Id);
    }

    [Fact]
    public void SimulationRunner_FaultDuringStep_NotifiesObserverOnFault()
    {
        // Arrange: Stub trả về NaN từ lực
        var badForce = new StubNaNForceCalculator();
        var spy = new SpySimulationObserver();
        var model = CreateSingleMoverModel(new Vector3D(1, 0, 0), Vector3D.Zero, dt: 0.01);
        var runner = new SimulationRunner(model, new ExplicitEulerIntegrator(badForce));
        runner.Subscribe(spy);

        // Act & Assert
        Assert.Throws<NumericalInstabilityException>(() => runner.StepOnce());
        Assert.Equal(1, spy.FaultCount);
        Assert.IsType<NumericalInstabilityException>(spy.LastFault);
    }

    [Fact]
    public void VelocityVerlet_ResetInternalState_ClearsAccelerationCacheSafely()
    {
        var verlet = new VelocityVerletIntegrator(new StubHarmonicForceCalculator(1.0));
        var model = CreateSingleMoverModel(new Vector3D(1, 0, 0), Vector3D.Zero, dt: 0.02);

        verlet.Step(model, 0.02);
        model.ResetToInitial();
        verlet.ResetInternalState();
        verlet.Step(model, 0.02);

        Assert.InRange(Math.Abs(model.Bodies[0].Position.X - Math.Cos(0.02)), 0.0, 1e-6);
    }

    private sealed class StubNaNForceCalculator : Interfaces.IForceCalculator
    {
        public string Id => "StubNaN";
        public string Name => "Stub NaN";
        public string ComplexityNotation => "O(1)";
        public Vector3D[] ComputeAccelerations(IReadOnlyList<CelestialBody> bodies, double eps, double g)
            => Enumerable.Repeat(new Vector3D(double.NaN, 0, 0), bodies.Count).ToArray();
    }
}
