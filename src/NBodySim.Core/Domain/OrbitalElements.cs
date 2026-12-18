using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Domain;

/// <summary>
/// Value Object bất biến tính các tham số quỹ đạo Kepler (bán trục lớn a, tâm sai e, chu kỳ T).
/// </summary>
public readonly record struct OrbitalElements(
    double SemiMajorAxisAu,
    double Eccentricity,
    double SpecificEnergy,
    double SpecificAngularMomentum)
{
    public static OrbitalElements FromState(Vector3D relPos, Vector3D relVel, double mu)
    {
        if (!double.IsFinite(mu) || mu <= 0.0)
            throw new OutOfDomainParameterException(nameof(mu), "Tham số hấp dẫn μ phải > 0.");

        double r = relPos.Norm();
        if (r <= 0.0)
            throw new SingularConfigurationException("Khoảng cách tương đối r = 0 khi tính tham số Kepler.");

        double vSq = relVel.NormSq();
        double eps = 0.5 * vSq - mu / r;
        Vector3D h = relPos.Cross(relVel);
        double hMag = h.Norm();

        Vector3D eVec = relVel.Cross(h) / mu - relPos / r;
        double e = eVec.Norm();

        double a = Math.Abs(eps) > 1e-14 ? -mu / (2.0 * eps) : double.PositiveInfinity;
        return new OrbitalElements(a, e, eps, hMag);
    }

    public double OrbitalPeriodYears(double mu)
    {
        if (!double.IsFinite(SemiMajorAxisAu) || SemiMajorAxisAu <= 0.0)
            throw new OutOfDomainParameterException(nameof(SemiMajorAxisAu), "Chỉ quỹ đạo đóng (a > 0) mới có chu kỳ.");
        return 2.0 * Math.PI * Math.Sqrt(Math.Pow(SemiMajorAxisAu, 3) / mu);
    }
}
