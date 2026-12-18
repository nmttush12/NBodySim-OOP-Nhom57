using NBodySim.Core.Domain;

namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng lưu trữ và nạp cấu hình/Preset độc lập khỏi định dạng tệp cụ thể.
/// </summary>
public interface IPresetRepository
{
    IReadOnlyList<PresetDescriptor> ListPresets(string presetsDirectory);
    SimulationModel LoadPreset(string filePath, SimulationConfig? overrideConfig = null);
    void SavePreset(SimulationModel model, string filePath, string displayName, string category = "Tùy chỉnh", string description = "");
    SimulationConfig LoadConfig(string configPath);
    void SaveConfig(SimulationConfig config, string configPath);
}
