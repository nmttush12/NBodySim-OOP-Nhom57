using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Aggregate Root quản lý trạng thái hệ N-vật thể (quan hệ Composition chặt 1..* CelestialBody).
/// Cấm lộ danh sách nội bộ có thể chỉnh sửa ra ngoài (trả IReadOnlyList).
/// </summary>
public sealed class SimulationModel
{
    private readonly List<CelestialBody> _bodies;
    private readonly List<CelestialBody> _initialBodies;
    private readonly IReadOnlyList<CelestialBody> _readOnlyBodies;

    public SimulationConfig Config { get; }
    public double CurrentTime { get; private set; }
    public int StepCount { get; private set; }
    public double InitialTotalEnergy { get; private set; }
    public Vector3D InitialAngularMomentum { get; private set; }

    public IReadOnlyList<CelestialBody> Bodies => _readOnlyBodies;

    public SimulationModel(IEnumerable<CelestialBody> bodies, SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        _initialBodies = bodies.Select(b => b.DeepClone()).ToList();
        if (_initialBodies.Count < 2)
            throw new OutOfDomainParameterException(nameof(bodies), "Bài toán N-vật thể yêu cầu ít nhất 2 thiên thể.");

        _bodies = _initialBodies.Select(b => b.DeepClone()).ToList();
        _readOnlyBodies = _bodies.AsReadOnly();
        Config = config.Clone();
        CurrentTime = 0.0;
        StepCount = 0;
        var initialSnap = ComputeSnapshot(0.0);
        InitialTotalEnergy = initialSnap.TotalEnergy();
        InitialAngularMomentum = initialSnap.AngMom;
    }

    public void AdvanceTime(double dt)
    {
        if (!double.IsFinite(dt) || dt <= 0.0)
            throw new OutOfDomainParameterException(nameof(dt), "Bước thời gian dt phải > 0.");

        CurrentTime += dt;
        StepCount++;
    }

    public void ValidateFiniteState()
    {
        foreach (var body in _bodies)
        {
            if (!body.Position.IsFinite() || !body.Velocity.IsFinite())
                throw new NumericalInstabilityException($"Phát hiện NaN/Infinity ở thiên thể '{body.Name}' tại bước {StepCount}.");
        }
    }

    public EnergySnapshot ComputeSnapshot(double stepElapsedMs = 0.0)
    {
        double kinetic = 0.0;
        double potential = 0.0;
        Vector3D linearMom = Vector3D.Zero;
        Vector3D angMom = Vector3D.Zero;

        double epsSq = Config.SofteningEps * Config.SofteningEps;
        double g = Config.GravityG;
        int n = _bodies.Count;

        for (int i = 0; i < n; i++)
        {
            var bi = _bodies[i];
            kinetic += bi.KineticEnergy();
            linearMom += bi.LinearMomentum();
            angMom += bi.AngularMomentum();

            for (int j = i + 1; j < n; j++)
            {
                var bj = _bodies[j];
                double distSq = bi.Position.DistanceSqTo(bj.Position);
                double denom = Math.Sqrt(distSq + epsSq);
                if (denom <= 0.0)
                    throw new SingularConfigurationException($"Hai thiên thể '{bi.Name}' và '{bj.Name}' trùng vị trí khi ε_soft = 0.");

                potential -= g * bi.Mass.SolarMasses * bj.Mass.SolarMasses / denom;
            }
        }

        if (!double.IsFinite(kinetic) || !double.IsFinite(potential))
            throw new NumericalInstabilityException("Năng lượng hệ trở thành NaN hoặc Infinity.");

        return new EnergySnapshot(StepCount, CurrentTime, kinetic, potential, linearMom, angMom, stepElapsedMs);
    }

    public void AddBody(CelestialBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_bodies.Any(b => string.Equals(b.Id, body.Id, StringComparison.OrdinalIgnoreCase)))
            throw new OutOfDomainParameterException(nameof(body), $"Đã tồn tại thiên thể với Id '{body.Id}'.");

        _initialBodies.Add(body.DeepClone());
        _bodies.Add(body.DeepClone());

        var snap = ComputeSnapshot(0.0);
        InitialTotalEnergy = snap.TotalEnergy();
        InitialAngularMomentum = snap.AngMom;
    }

    public void ReverseVelocities()
    {
        for (int i = 0; i < _bodies.Count; i++)
        {
            var b = _bodies[i];
            b.UpdateKinematics(b.Position, -b.Velocity);
        }
    }

    /// <summary>
    /// Tính tham số quỹ đạo Kepler tức thời (a, e, T) của thiên thể so với thiên thể chủ (tự nhận diện vùng Hill vệ tinh).
    /// </summary>
    public bool TryComputeOrbitalElements(string bodyId, out OrbitalElements elements)
        => TryComputeOrbitalElements(bodyId, out elements, out _, out _);

    public bool TryComputeOrbitalElements(
        string bodyId,
        out OrbitalElements elements,
        out string? primaryId,
        out double mu)
    {
        elements = default;
        primaryId = null;
        mu = 0.0;
        if (string.IsNullOrWhiteSpace(bodyId) || _bodies.Count < 2)
            return false;

        CelestialBody? target = null;
        CelestialBody? overallHeaviest = null;

        foreach (var b in _bodies)
        {
            if (overallHeaviest is null || b.Mass.SolarMasses > overallHeaviest.Mass.SolarMasses)
                overallHeaviest = b;

            if (string.Equals(b.Id, bodyId, StringComparison.OrdinalIgnoreCase))
                target = b;
        }

        if (target is null || overallHeaviest is null || ReferenceEquals(target, overallHeaviest))
            return false;

        // Kiểm tra thiên thể có nằm trong bán kính Hill và liên kết hấp dẫn quanh hành tinh chủ (ví dụ Mặt Trăng quanh Trái Đất)
        CelestialBody? boundSatellitePrimary = null;
        double bestPrimaryDist = double.PositiveInfinity;
        foreach (var cand in _bodies)
        {
            if (ReferenceEquals(cand, target) || ReferenceEquals(cand, overallHeaviest))
                continue;
            if (cand.Mass.SolarMasses <= target.Mass.SolarMasses * 5.0)
                continue;

            double rCandToHeaviest = (cand.Position - overallHeaviest.Position).Norm();
            if (rCandToHeaviest <= 0.0)
                continue;

            double rHill = rCandToHeaviest * Math.Cbrt(cand.Mass.SolarMasses / (3.0 * overallHeaviest.Mass.SolarMasses));
            double rRel = (target.Position - cand.Position).Norm();
            if (rRel <= 0.0 || rRel >= rHill)
                continue;

            double candMu = Config.GravityG * (cand.Mass.SolarMasses + target.Mass.SolarMasses);
            double vRelSq = (target.Velocity - cand.Velocity).NormSq();
            double specificEnergy = 0.5 * vRelSq - candMu / rRel;
            if (specificEnergy < 0.0 && rRel < bestPrimaryDist)
            {
                bestPrimaryDist = rRel;
                boundSatellitePrimary = cand;
            }
        }

        CelestialBody primary = boundSatellitePrimary ?? overallHeaviest;
        primaryId = primary.Id;

        try
        {
            mu = Config.GravityG * (primary.Mass.SolarMasses + target.Mass.SolarMasses);
            elements = OrbitalElements.FromState(target.Position - primary.Position, target.Velocity - primary.Velocity, mu);
            return true;
        }
        catch (NBodySimulationException)
        {
            return false;
        }
    }

    public void UpdateBodyProperties(string bodyId, Mass newMass, Vector3D newPosition, Vector3D newVelocity)
    {
        var body = _bodies.FirstOrDefault(b => string.Equals(b.Id, bodyId, StringComparison.OrdinalIgnoreCase))
            ?? throw new OutOfDomainParameterException(nameof(bodyId), $"Không tìm thấy thiên thể '{bodyId}'.");

        body.UpdateMass(newMass);
        body.UpdateKinematics(newPosition, newVelocity);

        var initBody = _initialBodies.FirstOrDefault(b => string.Equals(b.Id, bodyId, StringComparison.OrdinalIgnoreCase));
        if (initBody is not null)
        {
            initBody.UpdateMass(newMass);
            initBody.UpdateKinematics(newPosition, newVelocity);
        }

        var snap = ComputeSnapshot(0.0);
        InitialTotalEnergy = snap.TotalEnergy();
        InitialAngularMomentum = snap.AngMom;
    }

    public bool RemoveBody(string bodyId)
    {
        if (_bodies.Count <= 2)
            throw new OutOfDomainParameterException(nameof(bodyId), "Hệ N-vật thể cần tối thiểu 2 thiên thể.");

        int idx = _bodies.FindIndex(b => string.Equals(b.Id, bodyId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return false;

        _bodies.RemoveAt(idx);
        int initIdx = _initialBodies.FindIndex(b => string.Equals(b.Id, bodyId, StringComparison.OrdinalIgnoreCase));
        if (initIdx >= 0)
            _initialBodies.RemoveAt(initIdx);

        var snap = ComputeSnapshot(0.0);
        InitialTotalEnergy = snap.TotalEnergy();
        InitialAngularMomentum = snap.AngMom;
        return true;
    }

    /// <summary>
    /// Kiểm tra và hợp nhất các cặp thiên thể va chạm (r &lt; R1 + R2) theo bảo toàn khối lượng và động lượng.
    /// </summary>
    public IReadOnlyList<CollisionEvent> ResolveCollisions(double radiusMultiplier = 1.0)
    {
        List<CollisionEvent>? events = null;

        for (int i = 0; i < _bodies.Count - 1; i++)
        {
            for (int j = i + 1; j < _bodies.Count; j++)
            {
                var bi = _bodies[i];
                var bj = _bodies[j];
                double hitDist = (GetPhysicalRadiusAu(bi) + GetPhysicalRadiusAu(bj)) * radiusMultiplier;
                if ((bi.Position - bj.Position).Norm() >= hitDist)
                    continue;

                bool biHeavier = bi.Mass.SolarMasses >= bj.Mass.SolarMasses;
                var survivor = biHeavier ? bi : bj;
                var absorbed = biHeavier ? bj : bi;
                int absorbedIndex = biHeavier ? j : i;

                double m1 = survivor.Mass.SolarMasses;
                double m2 = absorbed.Mass.SolarMasses;
                double mNew = m1 + m2;
                Vector3D posNew = (survivor.Position * m1 + absorbed.Position * m2) / mNew;
                Vector3D velNew = (survivor.Velocity * m1 + absorbed.Velocity * m2) / mNew;

                survivor.UpdateMass(new Mass(mNew));
                survivor.UpdateKinematics(posNew, velNew);
                _bodies.RemoveAt(absorbedIndex);

                events ??= new List<CollisionEvent>();
                events.Add(new CollisionEvent(CurrentTime, posNew, survivor.Name, absorbed.Name, mNew));

                if (!biHeavier)
                {
                    i--;
                    break;
                }
                j--;
            }
        }

        return events is null ? Array.Empty<CollisionEvent>() : events;
    }

    private static double GetPhysicalRadiusAu(CelestialBody b) => b switch
    {
        Planet p => p.RadiusAu,
        Star s => Math.Clamp(0.00465 * Math.Cbrt(s.Mass.SolarMasses), 0.002, 0.05),
        _ => 1e-4,
    };

    public void ResetToInitial()
    {
        _bodies.Clear();
        foreach (var b in _initialBodies)
            _bodies.Add(b.DeepClone());

        CurrentTime = 0.0;
        StepCount = 0;
        var initialSnap = ComputeSnapshot(0.0);
        InitialTotalEnergy = initialSnap.TotalEnergy();
        InitialAngularMomentum = initialSnap.AngMom;
    }
}
