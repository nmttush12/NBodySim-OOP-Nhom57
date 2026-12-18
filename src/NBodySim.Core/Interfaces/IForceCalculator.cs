using NBodySim.Core.Domain;

namespace NBodySim.Core.Interfaces;

/// <summary>
/// Hợp đồng Strategy cầu nối TV1 ↔ TV2 để tính trường gia tốc hấp dẫn cho N thiên thể.
/// </summary>
public interface IForceCalculator
{
    string Id { get; }
    string Name { get; }
    string ComplexityNotation { get; }

    Vector3D[] ComputeAccelerations(
        IReadOnlyList<CelestialBody> bodies,
        double softeningEps,
        double gravityG);
}
