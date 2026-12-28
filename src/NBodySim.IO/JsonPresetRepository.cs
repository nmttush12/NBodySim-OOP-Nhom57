using System.Text.Json;
using System.Text.Json.Serialization;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.IO;

/// <summary>
/// Repository đọc/ghi cấu hình config.json và nạp các kịch bản Preset 1-click.
/// </summary>
public sealed class JsonPresetRepository : IPresetRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public IReadOnlyList<PresetDescriptor> ListPresets(string presetsDirectory)
    {
        if (!Directory.Exists(presetsDirectory))
            throw new OutOfDomainParameterException(nameof(presetsDirectory), $"Thư mục Preset không tồn tại: '{presetsDirectory}'.");

        var descriptors = new List<PresetDescriptor>();
        foreach (string file in Directory.GetFiles(presetsDirectory, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                string raw = File.ReadAllText(file);
                var dto = JsonSerializer.Deserialize<PresetFileDto>(raw, JsonOptions);
                if (dto is null) continue;

                descriptors.Add(new PresetDescriptor(
                    Id: Path.GetFileNameWithoutExtension(file),
                    DisplayName: string.IsNullOrWhiteSpace(dto.DisplayName) ? Path.GetFileNameWithoutExtension(file) : dto.DisplayName,
                    Category: string.IsNullOrWhiteSpace(dto.Category) ? "General" : dto.Category,
                    FilePath: file,
                    Description: dto.Description ?? ""));
            }
            catch (JsonException)
            {
                // Bỏ qua tệp JSON hỏng khi quét danh mục; sẽ ném lỗi rõ khi người dùng nạp trực tiếp
            }
        }

        return descriptors;
    }

    public SimulationConfig LoadConfig(string configPath)
    {
        if (!File.Exists(configPath))
            throw new OutOfDomainParameterException(nameof(configPath), $"Không tìm thấy tệp cấu hình '{configPath}'.");

        try
        {
            string json = File.ReadAllText(configPath);
            var cfg = JsonSerializer.Deserialize<SimulationConfig>(json, JsonOptions)
                ?? throw new OutOfDomainParameterException(nameof(configPath), "Nội dung config.json rỗng hoặc sai định dạng.");
            cfg.Validate();
            return cfg;
        }
        catch (JsonException ex)
        {
            throw new OutOfDomainParameterException(nameof(configPath), $"Lỗi cú pháp JSON trong '{configPath}': {ex.Message}", ex);
        }
    }

    public void SaveConfig(SimulationConfig config, string configPath)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        string? dir = Path.GetDirectoryName(configPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(configPath, json);
    }

    public SimulationModel LoadPreset(string filePath, SimulationConfig? overrideConfig = null)
    {
        if (!File.Exists(filePath))
            throw new OutOfDomainParameterException(nameof(filePath), $"Không tìm thấy tệp Preset '{filePath}'.");

        PresetFileDto dto;
        try
        {
            string json = File.ReadAllText(filePath);
            dto = JsonSerializer.Deserialize<PresetFileDto>(json, JsonOptions)
                ?? throw new OutOfDomainParameterException(nameof(filePath), "Tệp Preset JSON rỗng hoặc không hợp lệ.");
        }
        catch (JsonException ex)
        {
            throw new OutOfDomainParameterException(nameof(filePath), $"Lỗi cú pháp JSON trong Preset '{filePath}': {ex.Message}", ex);
        }

        SimulationConfig cfg = overrideConfig is not null
            ? overrideConfig.Clone()
            : BuildConfigFromPreset(dto, filePath);

        if (overrideConfig is null && dto.DefaultConfig is not null)
        {
            // Giữ cấu hình khuyến nghị của Preset (đặc biệt GravityG cho Figure-8 hay Softening cho ca biên)
            cfg.Validate();
        }
        else
        {
            cfg.Validate();
        }

        if (dto.PlummerCount is int count && count >= 2)
        {
            return PlummerClusterGenerator.GenerateCluster(count, cfg);
        }

        if (dto.Bodies is null || dto.Bodies.Count < 2)
            throw new OutOfDomainParameterException(nameof(filePath), $"Preset '{filePath}' phải định nghĩa ít nhất 2 thiên thể.");

        var bodies = new List<CelestialBody>(dto.Bodies.Count);
        foreach (var b in dto.Bodies)
        {
            if (b.Position is not { Length: 3 } || b.Velocity is not { Length: 3 })
                throw new OutOfDomainParameterException(nameof(filePath), $"Thiên thể '{b.Name}' thiếu tọa độ hoặc vận tốc 3 chiều.");

            var mass = new Mass(b.Mass);
            var pos = new Vector3D(b.Position[0], b.Position[1], b.Position[2]);
            var vel = new Vector3D(b.Velocity[0], b.Velocity[1], b.Velocity[2]);

            if (string.Equals(b.Kind, "Star", StringComparison.OrdinalIgnoreCase))
            {
                bodies.Add(new Star(
                    b.Id ?? b.Name ?? "star",
                    b.Name ?? "Star",
                    mass,
                    pos,
                    vel,
                    b.LuminositySolar ?? 1.0,
                    b.ColorHex ?? "#FDB813",
                    b.VisualRadius ?? 0.28));
            }
            else
            {
                bodies.Add(new Planet(
                    b.Id ?? b.Name ?? "planet",
                    b.Name ?? "Planet",
                    mass,
                    pos,
                    vel,
                    b.RadiusAu ?? 4.2635e-5,
                    b.HasRings ?? false,
                    b.TextureKey ?? "rocky",
                    b.ColorHex ?? "#38BDF8",
                    b.VisualRadius ?? 0.08));
            }
        }

        return new SimulationModel(bodies, cfg);
    }

    public void SavePreset(
        SimulationModel model,
        string filePath,
        string displayName,
        string category = "Tùy chỉnh",
        string description = "")
    {
        ArgumentNullException.ThrowIfNull(model);
        if (string.IsNullOrWhiteSpace(filePath))
            throw new OutOfDomainParameterException(nameof(filePath), "Đường dẫn tệp Preset không được rỗng.");

        var cfg = model.Config;
        var dto = new PresetFileDto
        {
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? cfg.ExperimentName : displayName,
            Category = string.IsNullOrWhiteSpace(category) ? "Tùy chỉnh" : category,
            Description = description,
            DefaultConfig = new PresetConfigOverrideDto
            {
                IntegratorId = cfg.IntegratorId,
                ForceCalcId = cfg.ForceCalcId,
                StepSizeDt = cfg.StepSizeDt,
                SofteningEps = cfg.SofteningEps,
                BarnesHutTheta = cfg.BarnesHutTheta,
                GravityG = cfg.GravityG,
                MaxSteps = cfg.MaxSteps,
                RandomSeed = cfg.RandomSeed,
            },
            Bodies = model.Bodies.Select(b => new BodyDto
            {
                Id = b.Id,
                Name = b.Name,
                Kind = b.BodyKind(),
                Mass = b.Mass.SolarMasses,
                Position = [b.Position.X, b.Position.Y, b.Position.Z],
                Velocity = [b.Velocity.X, b.Velocity.Y, b.Velocity.Z],
                LuminositySolar = b is Star s ? s.LuminositySolar : null,
                RadiusAu = b is Planet p ? p.RadiusAu : null,
                HasRings = b is Planet pl ? pl.HasRings : null,
                TextureKey = b is Planet plt ? plt.TextureKey : null,
                ColorHex = b.ColorHex,
                VisualRadius = b.VisualRadius,
            }).ToList(),
        };

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(dto, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    private static SimulationConfig BuildConfigFromPreset(PresetFileDto dto, string filePath)
    {
        var cfg = new SimulationConfig
        {
            ExperimentName = dto.DisplayName ?? Path.GetFileNameWithoutExtension(filePath),
            PresetPath = filePath,
        };

        if (dto.DefaultConfig is { } dc)
        {
            if (!string.IsNullOrWhiteSpace(dc.IntegratorId)) cfg.IntegratorId = dc.IntegratorId;
            if (!string.IsNullOrWhiteSpace(dc.ForceCalcId)) cfg.ForceCalcId = dc.ForceCalcId;
            if (dc.StepSizeDt.HasValue) cfg.StepSizeDt = dc.StepSizeDt.Value;
            if (dc.SofteningEps.HasValue) cfg.SofteningEps = dc.SofteningEps.Value;
            if (dc.BarnesHutTheta.HasValue) cfg.BarnesHutTheta = dc.BarnesHutTheta.Value;
            if (dc.GravityG.HasValue) cfg.GravityG = dc.GravityG.Value;
            if (dc.MaxSteps.HasValue) cfg.MaxSteps = dc.MaxSteps.Value;
            if (dc.RandomSeed.HasValue) cfg.RandomSeed = dc.RandomSeed.Value;
        }

        return cfg;
    }

    private sealed class PresetFileDto
    {
        public string? DisplayName { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public int? PlummerCount { get; set; }
        public PresetConfigOverrideDto? DefaultConfig { get; set; }
        public List<BodyDto>? Bodies { get; set; }
    }

    private sealed class PresetConfigOverrideDto
    {
        public string? IntegratorId { get; set; }
        public string? ForceCalcId { get; set; }
        public double? StepSizeDt { get; set; }
        public double? SofteningEps { get; set; }
        public double? BarnesHutTheta { get; set; }
        public double? GravityG { get; set; }
        public int? MaxSteps { get; set; }
        public int? RandomSeed { get; set; }
    }

    private sealed class BodyDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public double Mass { get; set; }
        public double[]? Position { get; set; }
        public double[]? Velocity { get; set; }
        public double? LuminositySolar { get; set; }
        public double? RadiusAu { get; set; }
        public bool? HasRings { get; set; }
        public string? TextureKey { get; set; }
        public string? ColorHex { get; set; }
        public double? VisualRadius { get; set; }
    }
}
