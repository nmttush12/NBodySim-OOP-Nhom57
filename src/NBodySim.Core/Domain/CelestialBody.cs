using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Thực thể miền trừu tượng đại diện cho một thiên thể trong hệ N-vật thể.
/// Đóng gói trạng thái động học (_position, _velocity) và bảo vệ bất biến khối lượng.
/// </summary>
public abstract class CelestialBody
{
    private Vector3D _position;
    private Vector3D _velocity;

    public string Id { get; }
    public string Name { get; }
    public Mass Mass { get; private set; }
    public string ColorHex { get; }
    public double VisualRadius { get; }

    public Vector3D Position => _position;
    public Vector3D Velocity => _velocity;

    protected CelestialBody(
        string id,
        string name,
        Mass mass,
        Vector3D position,
        Vector3D velocity,
        string colorHex = "#CBD5E1",
        double visualRadius = 0.08)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new OutOfDomainParameterException(nameof(id), "Id thiên thể không được rỗng.");
        if (string.IsNullOrWhiteSpace(name))
            throw new OutOfDomainParameterException(nameof(name), "Tên thiên thể không được rỗng.");
        if (!double.IsFinite(visualRadius) || visualRadius <= 0.0)
            throw new OutOfDomainParameterException(nameof(visualRadius), "Bán kính hiển thị phải > 0.");

        Id = id;
        Name = name;
        Mass = mass;
        _position = position;
        _velocity = velocity;
        ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#CBD5E1" : colorHex;
        VisualRadius = visualRadius;
    }

    public void UpdateMass(Mass newMass) => Mass = newMass;

    public void UpdateKinematics(Vector3D newPosition, Vector3D newVelocity)
    {
        if (!newPosition.IsFinite() || !newVelocity.IsFinite())
            throw new NumericalInstabilityException($"Thiên thể '{Name}' phát sinh tọa độ hoặc vận tốc NaN/Infinity.");

        _position = newPosition;
        _velocity = newVelocity;
    }

    public double KineticEnergy() => 0.5 * Mass.SolarMasses * _velocity.NormSq();

    public Vector3D LinearMomentum() => Mass.SolarMasses * _velocity;

    public Vector3D AngularMomentum() => _position.Cross(LinearMomentum());

    public abstract string BodyKind();

    public abstract CelestialBody DeepClone();
}
