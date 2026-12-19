using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Đối tượng cấu hình thực nghiệm (đọc/ghi từ config.json) có kiểm tra toàn bộ miền hợp lệ.
/// </summary>
public sealed class SimulationConfig
{
    public const double AstronomicalGravityG = 4.0 * Math.PI * Math.PI; // ~39.4784176 AU³/(M☉·yr²)

    public string ExperimentName { get; set; } = "SolarSystem_Verlet_BH";
    public string IntegratorId { get; set; } = "VelocityVerlet";
    public string ForceCalcId { get; set; } = "BarnesHut";
    public double StepSizeDt { get; set; } = 0.002;
    public double SofteningEps { get; set; } = 1e-4;
    public double BarnesHutTheta { get; set; } = 0.50;
    public double GravityG { get; set; } = AstronomicalGravityG;
    public int MaxSteps { get; set; } = 10000;
    public int RandomSeed { get; set; } = 20260409;
    public string PresetPath { get; set; } = "data/presets/04_SolarSystem_9Bodies.json";
    public string ExportPath { get; set; } = "outputs/simulation_result.csv";
    public bool EnableCollisions { get; set; } = false;

    public void Validate()
    {
        if (!double.IsFinite(StepSizeDt) || StepSizeDt <= 0.0)
            throw new OutOfDomainParameterException(nameof(StepSizeDt), $"Bước thời gian Δt phải > 0 (nhận {StepSizeDt}).");

        if (!double.IsFinite(SofteningEps) || SofteningEps < 0.0)
            throw new OutOfDomainParameterException(nameof(SofteningEps), $"Tham số làm mềm ε_soft phải ≥ 0 (nhận {SofteningEps}).");

        if (!double.IsFinite(BarnesHutTheta) || BarnesHutTheta < 0.0 || BarnesHutTheta > 1.2)
            throw new OutOfDomainParameterException(nameof(BarnesHutTheta), $"Góc mở Barnes-Hut θ phải thuộc [0.0, 1.2] (nhận {BarnesHutTheta}).");

        if (!double.IsFinite(GravityG) || GravityG <= 0.0)
            throw new OutOfDomainParameterException(nameof(GravityG), $"Hằng số hấp dẫn G phải > 0 (nhận {GravityG}).");

        if (MaxSteps < 1)
            throw new OutOfDomainParameterException(nameof(MaxSteps), $"Số bước tối đa N_max phải ≥ 1 (nhận {MaxSteps}).");

        if (RandomSeed < 0)
            throw new OutOfDomainParameterException(nameof(RandomSeed), $"RandomSeed phải ≥ 0 (nhận {RandomSeed}).");

        if (string.IsNullOrWhiteSpace(IntegratorId))
            throw new OutOfDomainParameterException(nameof(IntegratorId), "IntegratorId không được để trống.");

        if (string.IsNullOrWhiteSpace(ForceCalcId))
            throw new OutOfDomainParameterException(nameof(ForceCalcId), "ForceCalcId không được để trống.");
    }

    public SimulationConfig Clone() => new()
    {
        ExperimentName = ExperimentName,
        IntegratorId = IntegratorId,
        ForceCalcId = ForceCalcId,
        StepSizeDt = StepSizeDt,
        SofteningEps = SofteningEps,
        BarnesHutTheta = BarnesHutTheta,
        GravityG = GravityG,
        MaxSteps = MaxSteps,
        RandomSeed = RandomSeed,
        PresetPath = PresetPath,
        ExportPath = ExportPath,
        EnableCollisions = EnableCollisions,
    };
}
