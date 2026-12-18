namespace NBodySim.Core.Interfaces;

/// <summary>
/// Mô tả tóm tắt một kịch bản Preset để hiển thị trên danh sách chọn nhanh.
/// </summary>
public sealed record PresetDescriptor(
    string Id,
    string DisplayName,
    string Category,
    string FilePath,
    string Description);
