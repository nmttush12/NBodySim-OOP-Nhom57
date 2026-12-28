using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;

namespace NBodySim.Core.Tests.Unit;

public sealed class DomainValueObjectTests
{
    [Fact]
    public void Vector3D_ArithmeticAndCrossProduct_MatchesMathDefinitionWithinTolerance()
    {
        // Arrange
        var a = new Vector3D(1.5, -2.0, 3.0);
        var b = new Vector3D(-0.5, 4.0, 1.0);

        // Act
        Vector3D sum = a + b;
        Vector3D diff = a - b;
        Vector3D scaled = a * 2.0;
        double dot = a.Dot(b);
        Vector3D cross = a.Cross(b);

        // Assert (dùng dung sai ε, cấm ==)
        Assert.True(sum.NearlyEquals(new Vector3D(1.0, 2.0, 4.0), 1e-12));
        Assert.True(diff.NearlyEquals(new Vector3D(2.0, -6.0, 2.0), 1e-12));
        Assert.True(scaled.NearlyEquals(new Vector3D(3.0, -4.0, 6.0), 1e-12));
        Assert.InRange(Math.Abs(dot - (-5.75)), 0.0, 1e-12);
        Assert.True(cross.NearlyEquals(new Vector3D(-14.0, -3.0, 5.0), 1e-12));
    }

    [Fact]
    public void Vector3D_NonFiniteComponent_ThrowsNumericalInstabilityException()
    {
        Assert.Throws<NumericalInstabilityException>(() => new Vector3D(double.NaN, 0.0, 0.0));
        Assert.Throws<NumericalInstabilityException>(() => new Vector3D(0.0, double.PositiveInfinity, 0.0));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.5)]
    [InlineData(double.NaN)]
    public void Mass_NonPositiveOrNaN_ThrowsOutOfDomainParameterException(double invalidMass)
    {
        Assert.Throws<OutOfDomainParameterException>(() => new Mass(invalidMass));
    }

    [Fact]
    public void SimulationConfig_InvalidTimeStepOrTheta_ThrowsOutOfDomainParameterException()
    {
        var badDt = new SimulationConfig { StepSizeDt = 0.0 };
        var badTheta = new SimulationConfig { BarnesHutTheta = 1.5 };
        var badEps = new SimulationConfig { SofteningEps = -0.01 };

        Assert.Throws<OutOfDomainParameterException>(() => badDt.Validate());
        Assert.Throws<OutOfDomainParameterException>(() => badTheta.Validate());
        Assert.Throws<OutOfDomainParameterException>(() => badEps.Validate());
    }

    [Fact]
    public void SimulationModel_BodiesCollection_IsReadOnlyAndDefensivelyCloned()
    {
        var input = new List<CelestialBody>
        {
            new Star("s1", "Sun", new Mass(1.0), Vector3D.Zero, Vector3D.Zero),
            new Planet("p1", "Earth", new Mass(3e-6), new Vector3D(1, 0, 0), new Vector3D(0, 6.28, 0)),
        };

        var model = new SimulationModel(input, new SimulationConfig());
        input[1].UpdateKinematics(new Vector3D(99, 99, 99), Vector3D.Zero);

        // Thay đổi list ngoài không ảnh hưởng trạng thái nội bộ Model
        Assert.InRange(Math.Abs(model.Bodies[1].Position.X - 1.0), 0.0, 1e-12);
        Assert.IsNotType<List<CelestialBody>>(model.Bodies);
    }

    [Fact]
    public void BoundingBox3D_SubOctant_PartitionsSpaceCorrectly()
    {
        var box = new BoundingBox3D(Vector3D.Zero, 4.0);
        var p = new Vector3D(1.5, -2.0, 3.0); // +X (1), -Y (0), +Z (4) => octant 5

        int idx = box.GetOctantIndex(p);
        BoundingBox3D sub = box.SubOctant(idx);

        Assert.Equal(5, idx);
        Assert.True(sub.Contains(p));
        Assert.InRange(Math.Abs(sub.HalfSize - 2.0), 0.0, 1e-12);
    }

    [Fact]
    public void OrbitalElements_CircularOrbit_ComputesExactPeriodAndEccentricity()
    {
        double mu = SimulationConfig.AstronomicalGravityG; // M = 1 M☉
        var r = new Vector3D(1.0, 0.0, 0.0);
        var v = new Vector3D(0.0, 2.0 * Math.PI, 0.0);

        OrbitalElements oe = OrbitalElements.FromState(r, v, mu);

        Assert.InRange(Math.Abs(oe.SemiMajorAxisAu - 1.0), 0.0, 1e-9);
        Assert.InRange(oe.Eccentricity, 0.0, 1e-9);
        Assert.InRange(Math.Abs(oe.OrbitalPeriodYears(mu) - 1.0), 0.0, 1e-9);
    }
}
