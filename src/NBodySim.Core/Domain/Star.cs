using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Thực thể Ngôi sao (kế thừa CelestialBody, thỏa LSP), bổ sung độ sáng và nhiệt độ bề mặt.
/// </summary>
public sealed class Star : CelestialBody
{
    public double LuminositySolar { get; }

    public Star(
        string id,
        string name,
        Mass mass,
        Vector3D position,
        Vector3D velocity,
        double luminositySolar = 1.0,
        string colorHex = "#FDB813",
        double visualRadius = 0.24)
        : base(id, name, mass, position, velocity, colorHex, visualRadius)
    {
        if (!double.IsFinite(luminositySolar) || luminositySolar <= 0.0)
            throw new OutOfDomainParameterException(nameof(luminositySolar), "Độ sáng ngôi sao phải > 0.");
        LuminositySolar = luminositySolar;
    }

    public double SurfaceTempK() => 5778.0 * Math.Pow(LuminositySolar, 0.25);

    public override string BodyKind() => "Star";

    public override CelestialBody DeepClone() =>
        new Star(Id, Name, Mass, Position, Velocity, LuminositySolar, ColorHex, VisualRadius);
}
