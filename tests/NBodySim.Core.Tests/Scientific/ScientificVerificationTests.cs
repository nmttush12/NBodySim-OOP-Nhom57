using NBodySim.Core.Domain;
using NBodySim.Core.Forces;
using NBodySim.Core.Integrators;
using NBodySim.Core.Patterns;
using NBodySim.Core.Runner;
using NBodySim.IO;

namespace NBodySim.Core.Tests.Scientific;

public sealed class ScientificVerificationTests
{
    [Fact]
    public void CircularTwoBody_OneFullKeplerPeriod_ReturnsToInitialPositionWithinTolerance()
    {
        var factory = new DefaultSolverFactory();
        var bench = new BenchmarkRunner(factory);

        // Chạy 1 chu kỳ T = 1.0 yr bằng RK4 với Δt = 0.001 yr
        var (maxPosErr, maxEnergyDrift) = bench.MeasureCircularTwoBodyError("RK4", dt: 0.001, totalTimeYears: 1.0);

        Assert.InRange(maxPosErr, 0.0, 1e-6);
        Assert.InRange(maxEnergyDrift, 0.0, 1e-8);
    }

    [Fact]
    public void EllipticKeplerOrbit_Eccentricity06_ConservesEnergyAndAngularMomentum()
    {
        // Arrange: a = 1 AU, e = 0.6 ⇒ rp = 0.4 AU, vp = 2*sqrt(μ)
        double g = SimulationConfig.AstronomicalGravityG;
        double m1 = 1.0, m2 = 1e-6, mTot = m1 + m2;
        double rp = 0.4;
        double vp = 2.0 * Math.Sqrt(g * mTot);

        var star = new Star("s", "Star", new Mass(m1),
            new Vector3D(-rp * m2 / mTot, 0, 0),
            new Vector3D(0, -vp * m2 / mTot, 0));
        var planet = new Planet("p", "Planet", new Mass(m2),
            new Vector3D(rp * m1 / mTot, 0, 0),
            new Vector3D(0, vp * m1 / mTot, 0));

        var cfg = new SimulationConfig
        {
            IntegratorId = "RK4",
            ForceCalcId = "DirectSum",
            StepSizeDt = 0.0005,
            SofteningEps = 0.0,
            GravityG = g,
        };
        var model = new SimulationModel(new CelestialBody[] { star, planet }, cfg);
        var runner = new SimulationRunner(model, new DefaultSolverFactory().CreateIntegrator(cfg));
        Vector3D l0 = model.ComputeSnapshot().AngMom;

        // Act: 1 chu kỳ T = 1.0 yr (2000 bước)
        for (int k = 0; k < 2000; k++)
            runner.StepOnce();

        var snap = runner.LastSnapshot;

        // Assert: Quay về đúng điểm cận nhật r_x ≈ 0.4 AU, bảo toàn E và L
        Assert.InRange(Math.Abs(model.Bodies[1].Position.X - rp * m1 / mTot), 0.0, 1e-5);
        Assert.InRange(snap.RelativeDrift(model.InitialTotalEnergy), 0.0, 1e-7);
        Assert.True((snap.AngMom - l0).Norm() <= 1e-9);
    }

    [Fact]
    public void Figure8ThreeBody_OnePeriod_ConservesZeroAngularMomentumAndEnergy()
    {
        // Quỹ đạo số 8 Chenciner-Montgomery (2000), G=1, m=1, T ≈ 6.3259
        var cfg = new SimulationConfig
        {
            IntegratorId = "VelocityVerlet",
            ForceCalcId = "DirectSum",
            StepSizeDt = 0.002,
            SofteningEps = 0.0,
            GravityG = 1.0,
        };
        var b1 = new Planet("1", "Alpha", new Mass(1.0), new Vector3D(-0.97000436, 0.24308753, 0), new Vector3D(0.466203685, 0.43236573, 0));
        var b2 = new Planet("2", "Beta", new Mass(1.0), new Vector3D(0.97000436, -0.24308753, 0), new Vector3D(0.466203685, 0.43236573, 0));
        var b3 = new Planet("3", "Gamma", new Mass(1.0), Vector3D.Zero, new Vector3D(-0.93240737, -0.86473146, 0));

        var model = new SimulationModel(new CelestialBody[] { b1, b2, b3 }, cfg);
        var runner = new SimulationRunner(model, new DefaultSolverFactory().CreateIntegrator(cfg));

        int steps = (int)Math.Round(6.32591398 / cfg.StepSizeDt);
        double maxDrift = 0.0;
        for (int k = 0; k < steps; k++)
        {
            var s = runner.StepOnce();
            maxDrift = Math.Max(maxDrift, s.RelativeDrift(model.InitialTotalEnergy));
        }

        Assert.InRange(maxDrift, 0.0, 1e-4);
        Assert.InRange(runner.LastSnapshot.AngMom.Norm(), 0.0, 1e-10);
        Assert.InRange(runner.LastSnapshot.LinearMom.Norm(), 0.0, 1e-10);
    }

    [Fact]
    public void LongTermEnergyConservation_VelocityVerletOutperformsExplicitEuler()
    {
        var factory = new DefaultSolverFactory();
        var bench = new BenchmarkRunner(factory);

        // So sánh sau 10 chu kỳ (t = 10 yr) với bước Δt = 0.005 yr
        var (_, eulerDrift) = bench.MeasureCircularTwoBodyError("ExplicitEuler", dt: 0.005, totalTimeYears: 10.0);
        var (_, verletDrift) = bench.MeasureCircularTwoBodyError("VelocityVerlet", dt: 0.005, totalTimeYears: 10.0);

        Assert.True(verletDrift < 1e-3, $"Verlet drift quá cao: {verletDrift}");
        Assert.True(verletDrift < eulerDrift * 0.01, "Velocity Verlet phải bảo toàn năng lượng vượt trội Euler ở dài hạn.");
    }

    [Theory]
    [InlineData("ExplicitEuler", 1.0, 0.002, 0.001, 0.15)]
    [InlineData("VelocityVerlet", 2.0, 0.01, 0.005, 0.15)]
    [InlineData("Yoshida4", 4.0, 0.01, 0.005, 0.25)]
    [InlineData("RK4", 4.0, 0.005, 0.0025, 0.20)]
    public void EmpiricalConvergenceOrder_HalvingTimeStep_MatchesTheoreticalOrderP(
        string integratorId,
        double expectedOrderP,
        double dtH,
        double dtHalfH,
        double tolerance)
    {
        var bench = new BenchmarkRunner(new DefaultSolverFactory());

        var (errH, _) = bench.MeasureCircularTwoBodyError(integratorId, dtH, totalTimeYears: 1.0);
        var (errHalfH, _) = bench.MeasureCircularTwoBodyError(integratorId, dtHalfH, totalTimeYears: 1.0);

        double observedP = BenchmarkResult.ComputeConvergenceOrderP(errH, errHalfH);

        Assert.InRange(observedP, expectedOrderP - tolerance, expectedOrderP + tolerance);
    }

    [Fact]
    public void BarnesHutApproximation_Theta05_StaysWithinAcceptableForceAccuracyVsDirectSum()
    {
        var cfg = new SimulationConfig { RandomSeed = 20260409, SofteningEps = 0.1, BarnesHutTheta = 0.5 };
        var cluster = PlummerClusterGenerator.GenerateCluster(120, cfg);
        var direct = new DirectSumForceCalculator();
        var bh = new BarnesHutForceCalculator(0.5);

        Vector3D[] aExact = direct.ComputeAccelerations(cluster.Bodies, cfg.SofteningEps, cfg.GravityG);
        Vector3D[] aApprox = bh.ComputeAccelerations(cluster.Bodies, cfg.SofteningEps, cfg.GravityG);

        double sumErr = 0.0;
        double sumExact = 0.0;
        for (int i = 0; i < cluster.Bodies.Count; i++)
        {
            sumErr += (aApprox[i] - aExact[i]).Norm();
            sumExact += aExact[i].Norm();
        }
        double meanRelativeError = sumErr / sumExact;

        Assert.InRange(meanRelativeError, 0.0, 0.03); // Sai số lực trung bình < 3% tại θ = 0.5
    }

    [Fact]
    public void DeterministicSeedReproducibility_TwoIndependentRunsWithSameSeed_MatchBitExact()
    {
        var cfg1 = new SimulationConfig { RandomSeed = 20260409, StepSizeDt = 0.003, SofteningEps = 0.1, BarnesHutTheta = 0.5 };
        var cfg2 = cfg1.Clone();

        var m1 = PlummerClusterGenerator.GenerateCluster(60, cfg1);
        var m2 = PlummerClusterGenerator.GenerateCluster(60, cfg2);

        var r1 = new SimulationRunner(m1, new VelocityVerletIntegrator(new BarnesHutForceCalculator(0.5)));
        var r2 = new SimulationRunner(m2, new VelocityVerletIntegrator(new BarnesHutForceCalculator(0.5)));

        for (int k = 0; k < 25; k++)
        {
            r1.StepOnce();
            r2.StepOnce();
        }

        for (int i = 0; i < m1.Bodies.Count; i++)
        {
            Assert.True(m1.Bodies[i].Position.NearlyEquals(m2.Bodies[i].Position, 1e-14));
            Assert.True(m1.Bodies[i].Velocity.NearlyEquals(m2.Bodies[i].Velocity, 1e-14));
        }
    }

    [Fact]
    public void MultiSizeBenchmark_FourProblemSizes_BarnesHutScalesBetterThanDirectSumAtLargeN()
    {
        var bench = new BenchmarkRunner(new DefaultSolverFactory());
        int[] sizes = [100, 500, 1500, 2500];
        var results = new List<(int N, double DirectMs, double BhMs)>();

        foreach (int n in sizes)
        {
            var cfg = new SimulationConfig { StepSizeDt = 0.004, SofteningEps = 0.12, BarnesHutTheta = 0.70, RandomSeed = 20260409 };
            var cluster = PlummerClusterGenerator.GenerateCluster(n, cfg);
            int steps = n >= 1500 ? 3 : 8;

            var rDirect = bench.RunSingleBenchmark(cluster, "VelocityVerlet", "DirectSum", steps);
            var rBh = bench.RunSingleBenchmark(cluster, "VelocityVerlet", "BarnesHut", steps);
            results.Add((n, rDirect.MsPerStep, rBh.MsPerStep));
        }

        Assert.Equal(4, results.Count);
        Assert.All(results, r => Assert.True(r.DirectMs > 0 && r.BhMs > 0));
        // Tại N = 1000, Barnes-Hut O(N log N) phải nhanh hơn Direct Sum O(N²)
        var largest = results[^1];
        Assert.True(largest.BhMs < largest.DirectMs,
            $"Kỳ vọng tại N={largest.N}: BH ({largest.BhMs:F2} ms) < Direct ({largest.DirectMs:F2} ms)");
    }

    [Fact]
    public void Yoshida4_LongTermSymplecticConservation_OutperformsExplicitEuler()
    {
        var bench = new BenchmarkRunner(new DefaultSolverFactory());

        var (_, eulerDrift) = bench.MeasureCircularTwoBodyError("ExplicitEuler", dt: 0.005, totalTimeYears: 10.0);
        var (yoshidaErr, yoshidaDrift) = bench.MeasureCircularTwoBodyError("Yoshida4", dt: 0.005, totalTimeYears: 10.0);

        Assert.True(yoshidaDrift < 1e-6, $"Yoshida4 drift quá cao: {yoshidaDrift}");
        Assert.True(yoshidaErr < 1e-4, $"Yoshida4 sai số quỹ đạo quá cao: {yoshidaErr}");
        Assert.True(yoshidaDrift < eulerDrift * 1e-4);
    }

    [Theory]
    [InlineData("VelocityVerlet")]
    [InlineData("Yoshida4")]
    public void SymplecticTimeReversibility_ReverseVelocities_ReturnsToInitialState(string integratorId)
    {
        double g = SimulationConfig.AstronomicalGravityG;
        var star = new Star("s", "Star", new Mass(1.0), Vector3D.Zero, Vector3D.Zero);
        var planet = new Planet("p", "Planet", new Mass(1e-6), new Vector3D(0.5, 0.0, 0.0), new Vector3D(0.0, 10.5, 0.2));
        var initPos = planet.Position;

        var cfg = new SimulationConfig
        {
            IntegratorId = integratorId,
            ForceCalcId = "DirectSum",
            StepSizeDt = 0.001,
            SofteningEps = 0.0,
            GravityG = g,
        };

        var model = new SimulationModel(new CelestialBody[] { star, planet }, cfg);
        var runner = new SimulationRunner(model, new DefaultSolverFactory().CreateIntegrator(cfg));

        for (int k = 0; k < 150; k++)
            runner.StepOnce();

        runner.ReverseVelocities();

        for (int k = 0; k < 150; k++)
            runner.StepOnce();

        Assert.True(model.Bodies[1].Position.NearlyEquals(initPos, 1e-8),
            $"Lệch vị trí khi đảo chiều {integratorId}: {(model.Bodies[1].Position - initPos).Norm()}");
    }

    [Fact]
    public void SolarSystemWithMoon_TwoLunarOrbits_MoonRemainsBoundAroundEarthWithCorrectPeriod()
    {
        string? dir = AppContext.BaseDirectory;
        string? solarPreset = null;
        while (!string.IsNullOrEmpty(dir))
        {
            string candidate = Path.Combine(dir, "data", "presets", "04_SolarSystem_9Bodies.json");
            if (File.Exists(candidate))
            {
                solarPreset = candidate;
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(solarPreset);
        var repo = new JsonPresetRepository();
        SimulationModel model = repo.LoadPreset(solarPreset!);

        Assert.Equal(10, model.Bodies.Count);
        Assert.True(model.TryComputeOrbitalElements("moon", out var oe, out string? primaryId, out double mu));
        Assert.Equal("earth", primaryId);
        Assert.InRange(oe.SemiMajorAxisAu, 0.0023, 0.0029);
        Assert.InRange(oe.OrbitalPeriodYears(mu) * 365.25, 25.0, 30.0);

        var runner = new SimulationRunner(model, new DefaultSolverFactory().CreateIntegrator(model.Config));
        for (int k = 0; k < 150; k++)
            runner.StepOnce();

        var earth = model.Bodies.First(b => b.Id == "earth");
        var moon = model.Bodies.First(b => b.Id == "moon");
        double relDist = (moon.Position - earth.Position).Norm();
        Assert.InRange(relDist, 0.0021, 0.0031);
    }

    [Fact]
    public void Rkf45Adaptive_HighEccentricityComet_ConservesEnergyAndAdaptsSubsteps()
    {
        // Sao chổi e = 0.90, a = 2.0 AU => rp = 0.2 AU, vp = sqrt(mu*(1+e)/rp)
        double g = SimulationConfig.AstronomicalGravityG;
        double m1 = 1.0, m2 = 1e-12;
        double mu = g * (m1 + m2);
        double rp = 0.2;
        double vp = Math.Sqrt(mu * 1.90 / rp);

        var star = new Star("sun", "Sun", new Mass(m1), Vector3D.Zero, Vector3D.Zero);
        var comet = new Planet("comet", "Comet", new Mass(m2), new Vector3D(rp, 0, 0), new Vector3D(0, vp, 0));

        var cfg = new SimulationConfig
        {
            IntegratorId = "RKF45",
            ForceCalcId = "DirectSum",
            StepSizeDt = 0.02,
            SofteningEps = 0.0,
            GravityG = g,
        };
        var model = new SimulationModel(new CelestialBody[] { star, comet }, cfg);
        var rkf45 = new Rkf45Integrator(new DirectSumForceCalculator(), tolerance: 1e-8);
        var runner = new SimulationRunner(model, rkf45);

        int maxSubStepsSeen = 0;
        double maxDrift = 0.0;
        for (int k = 0; k < 50; k++)
        {
            var snap = runner.StepOnce();
            maxSubStepsSeen = Math.Max(maxSubStepsSeen, rkf45.LastSubStepCount);
            maxDrift = Math.Max(maxDrift, snap.RelativeDrift(model.InitialTotalEnergy));
        }

        Assert.True(maxSubStepsSeen > 1, "RKF45 phải tự chia nhỏ bước tại điểm cận nhật.");
        Assert.InRange(maxDrift, 0.0, 1e-6);
    }

    [Fact]
    public void Rkf45Adaptive_CircularTwoBody_MatchesAnalyticalOrbitWithinTolerance()
    {
        var bench = new BenchmarkRunner(new DefaultSolverFactory());
        var (maxPosErr, maxEnergyDrift) = bench.MeasureCircularTwoBodyError("RKF45", dt: 0.05, totalTimeYears: 1.0);

        Assert.InRange(maxPosErr, 0.0, 1e-6);
        Assert.InRange(maxEnergyDrift, 0.0, 5e-7);
    }
}
