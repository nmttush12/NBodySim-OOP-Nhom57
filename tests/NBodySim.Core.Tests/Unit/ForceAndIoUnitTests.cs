using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Forces;
using NBodySim.Core.Integrators;
using NBodySim.Core.Interfaces;
using NBodySim.Core.Patterns;
using NBodySim.Core.Runner;
using NBodySim.Core.Tests.Mocks;
using NBodySim.IO;

namespace NBodySim.Core.Tests.Unit;

public sealed class ForceAndIoUnitTests
{
    [Fact]
    public void DirectSumForce_NewtonThirdLaw_TotalMomentumRateOfChangeIsZero()
    {
        // Arrange
        var calc = new DirectSumForceCalculator();
        var bodies = new CelestialBody[]
        {
            new Star("s1", "StarA", new Mass(2.0), new Vector3D(-1.0, 0.5, 0.2), Vector3D.Zero),
            new Planet("p1", "PlanetB", new Mass(0.5), new Vector3D(2.0, -1.0, 0.8), Vector3D.Zero),
            new Planet("p2", "PlanetC", new Mass(1.2), new Vector3D(0.3, 2.5, -0.5), Vector3D.Zero),
        };

        // Act
        Vector3D[] acc = calc.ComputeAccelerations(bodies, 0.01, SimulationConfig.AstronomicalGravityG);
        Vector3D netForce = Vector3D.Zero;
        for (int i = 0; i < bodies.Length; i++)
            netForce += acc[i] * bodies[i].Mass.SolarMasses;

        // Assert: Σ m_i * a_i = 0 (Newton III)
        Assert.True(netForce.NearlyEquals(Vector3D.Zero, 1e-11));
    }

    [Fact]
    public void DirectSumForce_CoincidentBodiesWithoutSoftening_ThrowsSingularConfigurationException()
    {
        var calc = new DirectSumForceCalculator();
        var bodies = new CelestialBody[]
        {
            new Star("b1", "A", new Mass(1.0), Vector3D.Zero, Vector3D.Zero),
            new Planet("b2", "B", new Mass(1.0), Vector3D.Zero, Vector3D.Zero),
        };

        Assert.Throws<SingularConfigurationException>(() =>
            calc.ComputeAccelerations(bodies, softeningEps: 0.0, gravityG: 39.478));
    }

    [Fact]
    public void BarnesHutForce_ZeroTheta_MatchesDirectSumWithinMachineTolerance()
    {
        // Arrange: Khi θ = 0, Barnes-Hut không gom cụm nên phải khớp DirectSum tuyệt đối
        var cfg = new SimulationConfig { RandomSeed = 20260409, SofteningEps = 0.05 };
        var cluster = PlummerClusterGenerator.GenerateCluster(40, cfg);
        var direct = new DirectSumForceCalculator();
        var barnesHut = new BarnesHutForceCalculator(theta: 0.0);

        // Act
        Vector3D[] aDirect = direct.ComputeAccelerations(cluster.Bodies, cfg.SofteningEps, cfg.GravityG);
        Vector3D[] aBh = barnesHut.ComputeAccelerations(cluster.Bodies, cfg.SofteningEps, cfg.GravityG);

        // Assert
        for (int i = 0; i < cluster.Bodies.Count; i++)
        {
            Assert.True(aDirect[i].NearlyEquals(aBh[i], 1e-10), $"Sai khác tại thiên thể {i}");
        }
    }

    [Fact]
    public void BarnesHutForce_CrossModuleLsp_WorksSeamlesslyInsideTv1Integrators()
    {
        // Arrange: Truyền lớp con TV2 (BarnesHut) vào khung xử lý TV1 (RK4) — chứng minh Cross-Module LSP
        var cfg = new SimulationConfig { RandomSeed = 42, StepSizeDt = 0.002, SofteningEps = 0.05, BarnesHutTheta = 0.5 };
        var model = PlummerClusterGenerator.GenerateCluster(20, cfg);
        IIntegrator rk4WithBh = new Rk4Integrator(new BarnesHutForceCalculator(0.5));
        var runner = new SimulationRunner(model, rk4WithBh);

        // Act
        var snap = runner.StepOnce();

        // Assert
        Assert.Equal(1, snap.StepIndex);
        Assert.True(double.IsFinite(snap.TotalEnergy()));
    }

    [Fact]
    public void DefaultSolverFactory_OcpExtension_RegistersNewIntegratorWithoutModifyingFactoryCode()
    {
        // Arrange
        var factory = new DefaultSolverFactory();
        factory.RegisterIntegrator("CustomMidpoint", fc => new CustomMidpointTestIntegrator(fc));
        var cfg = new SimulationConfig { IntegratorId = "CustomMidpoint", ForceCalcId = "DirectSum" };

        // Act
        IIntegrator created = factory.CreateIntegrator(cfg);

        // Assert
        Assert.IsType<CustomMidpointTestIntegrator>(created);
        Assert.Equal(2, created.ConvergenceOrderP);
    }

    [Fact]
    public void JsonPresetRepository_SaveAndLoadConfig_RoundTripsExactly()
    {
        var repo = new JsonPresetRepository();
        string tempPath = Path.Combine(Path.GetTempPath(), $"nbody_cfg_{Guid.NewGuid():N}.json");
        try
        {
            var cfg = new SimulationConfig
            {
                ExperimentName = "TestRoundTrip",
                IntegratorId = "RK4",
                ForceCalcId = "BarnesHut",
                StepSizeDt = 0.0025,
                RandomSeed = 99999,
            };

            repo.SaveConfig(cfg, tempPath);
            var loaded = repo.LoadConfig(tempPath);

            Assert.Equal(cfg.ExperimentName, loaded.ExperimentName);
            Assert.Equal(cfg.IntegratorId, loaded.IntegratorId);
            Assert.InRange(Math.Abs(loaded.StepSizeDt - 0.0025), 0.0, 1e-12);
            Assert.Equal(99999, loaded.RandomSeed);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void JsonPresetRepository_CorruptedJson_ThrowsOutOfDomainParameterException()
    {
        var repo = new JsonPresetRepository();
        string tempPath = Path.Combine(Path.GetTempPath(), $"nbody_bad_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempPath, "{ invalid json ::: [");
            Assert.Throws<OutOfDomainParameterException>(() => repo.LoadPreset(tempPath));
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void CsvExporter_CapturesSteps_WritesMatchingCsvRowsWithoutNaN()
    {
        var cfg = new SimulationConfig { StepSizeDt = 0.001, RandomSeed = 20260409 };
        var model = PlummerClusterGenerator.GenerateCluster(5, cfg);
        var runner = new SimulationRunner(model, new VelocityVerletIntegrator(new DirectSumForceCalculator()));
        var exporter = new CsvExporter();
        exporter.CaptureInitial(model);
        runner.Subscribe(exporter);

        runner.StepOnce();
        runner.StepOnce();
        runner.StepOnce();

        string csvPath = Path.Combine(Path.GetTempPath(), $"nbody_out_{Guid.NewGuid():N}.csv");
        try
        {
            exporter.ExportToCsv(csvPath);
            string[] lines = File.ReadAllLines(csvPath);
            Assert.Equal(5, lines.Length); // 1 header + t=0 + 3 steps
            Assert.DoesNotContain("NaN", string.Join("\n", lines));
            Assert.DoesNotContain("Infinity", string.Join("\n", lines));
        }
        finally
        {
            if (File.Exists(csvPath)) File.Delete(csvPath);
        }
    }

    private sealed class CustomMidpointTestIntegrator : AbstractOdeIntegrator
    {
        public override string Id => "CustomMidpoint";
        public override string Name => "Midpoint Test";
        public override int ConvergenceOrderP => 2;
        public CustomMidpointTestIntegrator(IForceCalculator fc) : base(fc) { }
        protected override void AdvanceCore(SimulationModel model, double dt) { }
    }

    [Fact]
    public void SimulationModel_AddBody_AddsDefensivelyAndComputesOrbitalElements()
    {
        var sun = new Star("sun", "Sun", new Mass(1.0), Vector3D.Zero, Vector3D.Zero);
        var earth = new Planet("earth", "Earth", new Mass(3e-6), new Vector3D(1.0, 0.0, 0.0), new Vector3D(0.0, 2.0 * Math.PI, 0.0));
        var model = new SimulationModel(new CelestialBody[] { sun, earth }, new SimulationConfig());

        var comet = new Planet("comet", "Halley", new Mass(1e-12), new Vector3D(0.59, 0.0, 0.0), new Vector3D(0.0, 11.45, 0.0));
        model.AddBody(comet);

        Assert.Equal(3, model.Bodies.Count);
        Assert.False(model.TryComputeOrbitalElements("sun", out _));
        Assert.True(model.TryComputeOrbitalElements("earth", out var oeEarth));
        Assert.InRange(oeEarth.Eccentricity, 0.0, 1e-5);
        Assert.True(model.TryComputeOrbitalElements("comet", out var oeComet));
        Assert.InRange(oeComet.Eccentricity, 0.85, 0.99);
    }

    [Fact]
    public void JsonPresetRepository_SaveAndLoadPreset_RoundTripsCustomScene()
    {
        var repo = new JsonPresetRepository();
        var sun = new Star("sun", "Sun", new Mass(1.0), Vector3D.Zero, Vector3D.Zero);
        var planet = new Planet("p1", "CustomPlanet", new Mass(2e-5), new Vector3D(1.5, 0.0, 0.0), new Vector3D(0.0, 5.1, 0.1), 4e-5, true, "saturn", "#FDE68A", 0.22);
        var cfg = new SimulationConfig { IntegratorId = "Yoshida4", ForceCalcId = "DirectSum", StepSizeDt = 0.001 };
        var model = new SimulationModel(new CelestialBody[] { sun, planet }, cfg);

        string tempPath = Path.Combine(Path.GetTempPath(), $"nbody_preset_{Guid.NewGuid():N}.json");
        try
        {
            repo.SavePreset(model, tempPath, "Custom Test Preset", "Sandbox", "Mô tả kiểm thử");
            SimulationModel loaded = repo.LoadPreset(tempPath);

            Assert.Equal("Yoshida4", loaded.Config.IntegratorId);
            Assert.Equal(2, loaded.Bodies.Count);
            var pLoaded = Assert.IsType<Planet>(loaded.Bodies[1]);
            Assert.True(pLoaded.HasRings);
            Assert.Equal("saturn", pLoaded.TextureKey);
            Assert.True(pLoaded.Position.NearlyEquals(planet.Position, 1e-12));
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void AllShippedPresets_LoadAndValidate_NormalPresetsStepCleanlyAndDegenerateThrows()
    {
        string? dir = AppContext.BaseDirectory;
        string? presetsDir = null;
        while (!string.IsNullOrEmpty(dir))
        {
            string candidate = Path.Combine(dir, "data", "presets");
            if (Directory.Exists(candidate))
            {
                presetsDir = candidate;
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(presetsDir);
        var repo = new JsonPresetRepository();
        var factory = new DefaultSolverFactory();

        for (int idx = 1; idx <= 5; idx++)
        {
            string pattern = $"0{idx}_*.json";
            string? file = Directory.GetFiles(presetsDir!, pattern).FirstOrDefault();
            Assert.NotNull(file);

            SimulationModel model = repo.LoadPreset(file!);
            var runner = new SimulationRunner(model, factory.CreateIntegrator(model.Config));
            for (int step = 0; step < 3; step++)
            {
                var snap = runner.StepOnce();
                Assert.True(double.IsFinite(snap.TotalEnergy()));
            }
        }

        string degenerateFile = Path.Combine(presetsDir!, "06_Edge_Degenerate.json");
        Assert.True(File.Exists(degenerateFile));
        Assert.Throws<Exceptions.SingularConfigurationException>(() => repo.LoadPreset(degenerateFile));
    }

    [Fact]
    public void CsvExporter_ConcurrentStepsAndExport_IsThreadSafe()
    {
        var cfg = new SimulationConfig { StepSizeDt = 0.001, RandomSeed = 20260409 };
        var model = PlummerClusterGenerator.GenerateCluster(10, cfg);
        var runner = new SimulationRunner(model, new VelocityVerletIntegrator(new DirectSumForceCalculator()));
        var exporter = new CsvExporter();
        exporter.CaptureInitial(model);
        runner.Subscribe(exporter);

        string csvPath = Path.Combine(Path.GetTempPath(), $"nbody_concurrent_{Guid.NewGuid():N}.csv");
        try
        {
            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 40; i++)
                        runner.StepOnce();
                },
                () =>
                {
                    for (int i = 0; i < 10; i++)
                    {
                        _ = exporter.RowCount;
                        exporter.ExportToCsv(csvPath);
                    }
                });

            exporter.ExportToCsv(csvPath);
            string[] lines = File.ReadAllLines(csvPath);
            Assert.Equal(42, lines.Length); // 1 header + t=0 + 40 steps
        }
        finally
        {
            if (File.Exists(csvPath)) File.Delete(csvPath);
        }
    }

    [Fact]
    public void SimulationModel_ResolveCollisions_ConservesMassAndLinearMomentum()
    {
        var b1 = new Planet("p1", "Body1", new Mass(2.0), new Vector3D(0.0, 0.0, 0.0), new Vector3D(3.0, 0.0, 0.0), radiusAu: 0.05);
        var b2 = new Planet("p2", "Body2", new Mass(1.0), new Vector3D(0.02, 0.0, 0.0), new Vector3D(0.0, 6.0, 0.0), radiusAu: 0.05);
        var b3 = new Planet("p3", "FarBody", new Mass(0.5), new Vector3D(10.0, 0.0, 0.0), Vector3D.Zero, radiusAu: 0.01);

        var cfg = new SimulationConfig { EnableCollisions = true, SofteningEps = 0.01 };
        var model = new SimulationModel(new CelestialBody[] { b1, b2, b3 }, cfg);
        Vector3D p0 = b1.LinearMomentum() + b2.LinearMomentum();

        var events = model.ResolveCollisions();

        Assert.Single(events);
        Assert.Equal(2, model.Bodies.Count);
        Assert.InRange(Math.Abs(model.Bodies[0].Mass.SolarMasses - 3.0), 0.0, 1e-12);
        Assert.True(model.Bodies[0].LinearMomentum().NearlyEquals(p0, 1e-12));
        Assert.Equal("Body1", events[0].SurvivorName);
        Assert.Equal("Body2", events[0].AbsorbedName);
    }

    [Fact]
    public void SimulationModel_UpdateAndRemoveBody_MaintainsInvariants()
    {
        var sun = new Star("sun", "Sun", new Mass(1.0), Vector3D.Zero, Vector3D.Zero);
        var p1 = new Planet("p1", "Planet1", new Mass(1e-4), new Vector3D(1.0, 0.0, 0.0), new Vector3D(0.0, 6.0, 0.0));
        var p2 = new Planet("p2", "Planet2", new Mass(2e-4), new Vector3D(2.0, 0.0, 0.0), new Vector3D(0.0, 4.0, 0.0));
        var model = new SimulationModel(new CelestialBody[] { sun, p1, p2 }, new SimulationConfig());

        model.UpdateBodyProperties("p1", new Mass(5e-4), new Vector3D(1.2, 0.0, 0.0), new Vector3D(0.0, 5.5, 0.0));
        Assert.InRange(Math.Abs(model.Bodies[1].Mass.SolarMasses - 5e-4), 0.0, 1e-12);
        Assert.InRange(Math.Abs(model.Bodies[1].Position.X - 1.2), 0.0, 1e-12);

        Assert.True(model.RemoveBody("p2"));
        Assert.Equal(2, model.Bodies.Count);
        Assert.Throws<Exceptions.OutOfDomainParameterException>(() => model.RemoveBody("p1"));
    }

    [Fact]
    public void BarnesHutForce_IsolatedWithStubIntegrator_ComputesBalancedAccelerationsViaContract()
    {
        // Arrange: kiểm thử cô lập Barnes-Hut (TV2) qua StubRecordingIntegrator (Mock hợp đồng IIntegrator của TV1)
        var b1 = new Star("s1", "StarA", new Mass(2.0), new Vector3D(-1.0, 0.5, 0.0), Vector3D.Zero);
        var b2 = new Planet("p1", "PlanetB", new Mass(0.5), new Vector3D(2.0, -1.0, 0.5), Vector3D.Zero);
        var cfg = new SimulationConfig { SofteningEps = 0.01, StepSizeDt = 0.01 };
        var model = new SimulationModel(new CelestialBody[] { b1, b2 }, cfg);
        var stubIntegrator = new StubRecordingIntegrator(new BarnesHutForceCalculator(0.0));
        var runner = new SimulationRunner(model, stubIntegrator);

        // Act
        runner.StepOnce();

        // Assert
        Assert.Equal(1, stubIntegrator.StepCalls);
        Assert.NotNull(stubIntegrator.LastAccelerations);
        Assert.Equal(2, stubIntegrator.LastAccelerations!.Length);
        Assert.True(stubIntegrator.LastAccelerations[0].IsFinite());
        Assert.True(stubIntegrator.LastAccelerations[1].IsFinite());

        Vector3D netForce = b1.Mass.SolarMasses * stubIntegrator.LastAccelerations[0]
                          + b2.Mass.SolarMasses * stubIntegrator.LastAccelerations[1];
        Assert.InRange(netForce.Norm(), 0.0, 1e-10);
    }

    [Fact]
    public void CsvExporter_IsolatedWithStubIntegratorAndSpy_CapturesStepsAndResetsCleanly()
    {
        // Arrange: kiểm thử cô lập CsvExporter (TV2) qua Stub IIntegrator (TV1) và SpySimulationObserver
        var s = new Star("s", "Sun", new Mass(1.0), Vector3D.Zero, Vector3D.Zero);
        var p = new Planet("p", "Earth", new Mass(3e-6), new Vector3D(1.0, 0.0, 0.0), new Vector3D(0.0, 6.283, 0.0));
        var model = new SimulationModel(new CelestialBody[] { s, p }, new SimulationConfig { StepSizeDt = 0.01 });
        var stubIntegrator = new StubRecordingIntegrator(new DirectSumForceCalculator());
        var runner = new SimulationRunner(model, stubIntegrator);
        var exporter = new CsvExporter();
        var spy = new SpySimulationObserver();

        exporter.CaptureInitial(model);
        runner.Subscribe(exporter);
        runner.Subscribe(spy);

        // Act
        runner.StepOnce();
        runner.StepOnce();
        runner.StepOnce();

        // Assert trước khi reset
        Assert.Equal(4, exporter.RowCount); // t=0 + 3 steps
        Assert.Equal(3, spy.StepCompletedCount);

        // Act & Assert sau khi reset
        runner.Reset();
        Assert.Equal(1, exporter.RowCount);
        Assert.Equal(1, spy.ResetCount);
        Assert.Equal(1, stubIntegrator.ResetCalls);
    }

    [Fact]
    public void PlummerClusterGenerator_WithStubRng_InvokesRngContractAndCentersMomentum()
    {
        // Arrange: tiêm StubSequenceRng vào PlummerClusterGenerator để xác minh hợp đồng IRng và cân bằng tâm động lượng
        var stubRng = new StubSequenceRng(seed: 12345);
        var cfg = new SimulationConfig { RandomSeed = 12345, SofteningEps = 0.01 };

        // Act
        var model = PlummerClusterGenerator.GenerateCluster(12, cfg, stubRng);

        // Assert
        Assert.Equal(12, model.Bodies.Count);
        Assert.True(stubRng.NextDoubleCalls > 0);
        Vector3D totalMom = Vector3D.Zero;
        foreach (var body in model.Bodies)
            totalMom += body.LinearMomentum();
        Assert.InRange(totalMom.Norm(), 0.0, 1e-10);
    }
}
