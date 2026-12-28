using System.Diagnostics;
using NBodySim.Core.Domain;
using NBodySim.Core.Interfaces;

namespace NBodySim.Core.Runner;

/// <summary>
/// Mô-đun Benchmark tự động đo hiệu năng cỡ N và kiểm chứng bậc hội tụ O(hᵖ) trên tập bài toán đối chuẩn.
/// </summary>
public sealed class BenchmarkRunner
{
    private readonly ISolverFactory _factory;

    public BenchmarkRunner(ISolverFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public BenchmarkResult RunSingleBenchmark(
        SimulationModel templateModel,
        string integratorId,
        string forceCalcId,
        int steps)
    {
        var cfg = templateModel.Config.Clone();
        cfg.IntegratorId = integratorId;
        cfg.ForceCalcId = forceCalcId;
        cfg.Validate();

        // Warm-up 1 bước nhỏ trên mô hình tách biệt để loại nhiễu JIT khi đo Stopwatch
        var warmupModel = new SimulationModel(templateModel.Bodies, cfg);
        var warmupSolver = _factory.CreateIntegrator(cfg);
        warmupSolver.Step(warmupModel, cfg.StepSizeDt);

        var model = new SimulationModel(templateModel.Bodies, cfg);
        var solver = _factory.CreateIntegrator(cfg);
        double e0 = model.InitialTotalEnergy;

        var sw = Stopwatch.StartNew();
        for (int k = 0; k < steps; k++)
        {
            solver.Step(model, cfg.StepSizeDt);
        }
        sw.Stop();

        double maxDrift = model.ComputeSnapshot(0.0).RelativeDrift(e0);

        return new BenchmarkResult(
            solver.Name,
            solver.ForceCalculator.Name,
            model.Bodies.Count,
            steps,
            cfg.StepSizeDt,
            sw.Elapsed.TotalMilliseconds,
            maxDrift);
    }

    /// <summary>
    /// Đo sai số vị trí cực đại tại thời điểm tEnd của bài toán 2-vật thể tròn chuẩn để tính bậc hội tụ O(hᵖ).
    /// </summary>
    public (double MaxPositionError, double MaxEnergyDrift) MeasureCircularTwoBodyError(
        string integratorId,
        double dt,
        double totalTimeYears = 1.0)
    {
        double g = SimulationConfig.AstronomicalGravityG;
        var cfg = new SimulationConfig
        {
            IntegratorId = integratorId,
            ForceCalcId = "DirectSum",
            StepSizeDt = dt,
            SofteningEps = 0.0,
            GravityG = g,
            MaxSteps = (int)Math.Round(totalTimeYears / dt),
        };

        // Mặt Trời cố định gần đúng (M=1.0) & Hành tinh thử (m=1e-6) ở r0=(1,0,0), v0=(0,2π,0)
        // Dùng khối tâm triệt tiêu động lượng để nghiệm 2-vật thể tròn chính xác tuyệt đối
        double m1 = 1.0;
        double m2 = 1e-6;
        double mTot = m1 + m2;
        double rSep = 1.0;
        double vRel = Math.Sqrt(g * mTot / rSep);

        var sun = new Star("sun", "Star", new Mass(m1),
            new Vector3D(-m2 / mTot * rSep, 0, 0),
            new Vector3D(0, -m2 / mTot * vRel, 0));
        var planet = new Planet("p1", "TestPlanet", new Mass(m2),
            new Vector3D(m1 / mTot * rSep, 0, 0),
            new Vector3D(0, m1 / mTot * vRel, 0));

        var model = new SimulationModel(new CelestialBody[] { sun, planet }, cfg);
        var solver = _factory.CreateIntegrator(cfg);

        int steps = cfg.MaxSteps;
        double actualDt = totalTimeYears / steps;
        double omega = vRel / rSep;
        double maxPosErr = 0.0;
        double maxEnergyDrift = 0.0;
        double r2Orb = m1 / mTot * rSep;

        for (int k = 1; k <= steps; k++)
        {
            solver.Step(model, actualDt);
            double t = k * actualDt;
            var exactPos = new Vector3D(r2Orb * Math.Cos(omega * t), r2Orb * Math.Sin(omega * t), 0);
            double posErr = (model.Bodies[1].Position - exactPos).Norm();
            if (posErr > maxPosErr) maxPosErr = posErr;

            double drift = model.ComputeSnapshot(0.0).RelativeDrift(model.InitialTotalEnergy);
            if (drift > maxEnergyDrift) maxEnergyDrift = drift;
        }

        return (maxPosErr, maxEnergyDrift);
    }
}
