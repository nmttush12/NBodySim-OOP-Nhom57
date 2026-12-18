namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến ghi nhận trạng thái năng lượng và động lượng tại thời điểm mô phỏng t.
/// </summary>
public readonly record struct EnergySnapshot(
    int StepIndex,
    double Time,
    double Kinetic,
    double Potential,
    Vector3D LinearMom,
    Vector3D AngMom,
    double StepElapsedMs)
{
    public double TotalEnergy() => Kinetic + Potential;

    /// <summary>
    /// Độ lệch cơ năng tương đối |E(t) - E₀| / |E₀| (hoặc sai số tuyệt đối nếu E₀ ≈ 0).
    /// </summary>
    public double RelativeDrift(double initialTotalEnergy)
    {
        double e = TotalEnergy();
        double denom = Math.Abs(initialTotalEnergy);
        return denom > 1e-12 ? Math.Abs(e - initialTotalEnergy) / denom : Math.Abs(e - initialTotalEnergy);
    }
}
