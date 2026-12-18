namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng bộ sinh số ngẫu nhiên tất định (Deterministic Seed) phục vụ tái lập kết quả 100% và Mock kiểm thử.
/// </summary>
public interface IRng
{
    int Seed { get; }
    double NextDouble();
    double NextDouble(double minInclusive, double maxExclusive);
}
