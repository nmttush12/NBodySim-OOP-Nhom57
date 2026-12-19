namespace NBodySim.Core.Domain;

/// <summary>
/// Sự kiện va chạm hợp nhất giữa hai thiên thể trong quá trình mô phỏng (bảo toàn khối lượng và động lượng).
/// </summary>
public sealed record CollisionEvent(
    double Time,
    Vector3D Position,
    string SurvivorName,
    string AbsorbedName,
    double MergedMassSolar);
