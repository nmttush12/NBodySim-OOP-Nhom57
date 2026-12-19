using System.Globalization;

namespace NBodySim.Core.Domain;

/// <summary>
/// Thực thể tổng hợp kết quả Benchmark hiệu năng &amp; sai số giữa các cặp thuật toán TV1 × TV2.
/// </summary>
public sealed class BenchmarkResult
{
    public string IntegratorName { get; }
    public string ForceCalculatorName { get; }
    public int BodyCount { get; }
    public int Steps { get; }
    public double StepSizeDt { get; }
    public double TotalElapsedMs { get; }
    public double MsPerStep => Steps > 0 ? TotalElapsedMs / Steps : 0.0;
    public double MaxRelativeEnergyDrift { get; }

    public BenchmarkResult(
        string integratorName,
        string forceCalculatorName,
        int bodyCount,
        int steps,
        double stepSizeDt,
        double totalElapsedMs,
        double maxRelativeEnergyDrift)
    {
        IntegratorName = integratorName;
        ForceCalculatorName = forceCalculatorName;
        BodyCount = bodyCount;
        Steps = steps;
        StepSizeDt = stepSizeDt;
        TotalElapsedMs = totalElapsedMs;
        MaxRelativeEnergyDrift = maxRelativeEnergyDrift;
    }

    public static double ComputeConvergenceOrderP(double errorH, double errorHalfH)
    {
        if (errorH <= 0.0 || errorHalfH <= 0.0)
            return 0.0;
        return Math.Log2(errorH / errorHalfH);
    }

    public string ToCsvRow() => string.Format(
        CultureInfo.InvariantCulture,
        "{0},{1},{2},{3},{4:G6},{5:F4},{6:F4},{7:E6}",
        IntegratorName,
        ForceCalculatorName,
        BodyCount,
        Steps,
        StepSizeDt,
        TotalElapsedMs,
        MsPerStep,
        MaxRelativeEnergyDrift);
}
