using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Thực thể Hành tinh (kế thừa CelestialBody, thỏa LSP), bổ sung bán kính vật lý và thuộc tính vành đai.
/// </summary>
public sealed class Planet : CelestialBody
{
    public double RadiusAu { get; }
    public bool HasRings { get; }
    public string TextureKey { get; }

    public Planet(
        string id,
        string name,
        Mass mass,
        Vector3D position,
        Vector3D velocity,
        double radiusAu = 4.2635e-5,
        bool hasRings = false,
        string textureKey = "rocky",
        string colorHex = "#38BDF8",
        double visualRadius = 0.08)
        : base(id, name, mass, position, velocity, colorHex, visualRadius)
    {
        if (!double.IsFinite(radiusAu) || radiusAu <= 0.0)
            throw new OutOfDomainParameterException(nameof(radiusAu), "Bán kính hành tinh phải > 0.");

        RadiusAu = radiusAu;
        HasRings = hasRings;
        TextureKey = string.IsNullOrWhiteSpace(textureKey) ? "rocky" : textureKey;
    }

    public double EscapeVelocityAuPerYear(double gravityG) =>
        Math.Sqrt(2.0 * gravityG * Mass.SolarMasses / RadiusAu);

    public override string BodyKind() => "Planet";

    public override CelestialBody DeepClone() =>
        new Planet(Id, Name, Mass, Position, Velocity, RadiusAu, HasRings, TextureKey, ColorHex, VisualRadius);
}
