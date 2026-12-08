using AstroCore.Astronomy;
using AstroCore.Bodies;
using AstroCore.Earth;
using AstroCore.Orbits;

namespace AstroCore.Tests;

public class BodyRotationTests
{
    private static DateTime U(int y, int mo, int d, int h, int mi) => new(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    public static TheoryData<DateTime> Times => new()
    {
        U(2000, 1, 1, 12, 0), U(2026, 11, 10, 0, 0), U(2026, 6, 21, 6, 30), U(2049, 12, 31, 23, 59),
    };

    [Theory]
    [MemberData(nameof(Times))]
    public void EarthModelMatchesSubPoints(DateTime t)
    {
        var expected = SubPoints.SubSolarPoint(t);
        var actual = BodySubPoints.SubSolarPoint(null, new EarthRotationModel(), t);
        Assert.Equal(expected.LatitudeDeg, actual.LatitudeDeg, 9);
        Assert.Equal(expected.LongitudeDeg, actual.LongitudeDeg, 9);
    }

    [Fact]
    public void SubObserverWithoutLightTimeIsSubPointOfObserverDirection()
    {
        var t = U(2026, 11, 10, 0, 0);
        var model = new EarthRotationModel();
        var observer = new Vector3d(1e6, 0, 0); // far along +X, at rest
        Func<double, Vector3d> earth = jd => EarthMoonSystem.Earth.PositionAt(jd);
        var actual = BodySubPoints.SubObserverPoint(earth, model, _ => observer, t, lightTime: false);

        double jd = AstroTime.ToJulianDayTT(t);
        var expected = model.ToBodyFixed(observer - earth(jd), t);
        Assert.Equal(expected.LatitudeDeg, actual.LatitudeDeg, 9);
        Assert.Equal(expected.LongitudeDeg, actual.LongitudeDeg, 9);

        // Essentially the +X direction (the Earth's ~1 AU offset is ~6e-5 deg at 1e6 AU).
        var far = model.ToBodyFixed(new Vector3d(1, 0, 0), t);
        Assert.Equal(far.LatitudeDeg, actual.LatitudeDeg, 3);
        Assert.Equal(far.LongitudeDeg, actual.LongitudeDeg, 3);
    }

    [Fact]
    public void RadiiMatchIau2015()
    {
        Assert.Equal((695700.0, 695700.0), BodyConstants.Radii("sun"));
        Assert.Equal((1737.4, 1737.4), BodyConstants.Radii("moon"));
        Assert.Equal((6378.1366, 6356.7519), BodyConstants.Radii("earth"));
        Assert.Equal((3396.19, 3376.20), BodyConstants.Radii("mars"));
    }

    [Fact]
    public void UnknownBodyRadiiThrow() => Assert.Throws<ArgumentException>(() => BodyConstants.Radii("pluto"));

    [Theory]
    [InlineData("sun")]
    [InlineData("moon")]
    [InlineData("mars")]
    public void IauPoleDirectionMapsToNorthPole(string body)
    {
        // At J2000.0 (d = T = 0) the IAU pole is alpha0, delta0 from the polynomial plus the periodic terms at d = 0.
        var e = body switch { "sun" => IauRotationElements.Sun, "moon" => IauRotationElements.Moon, _ => IauRotationElements.Mars };
        double a0 = e.Alpha0.C0, d0 = e.Delta0.C0;
        foreach (var p in e.PeriodicTerms)
        {
            a0 += p.AlphaAmp * Math.Sin(p.Phase * Frames.Deg);
            d0 += p.DeltaAmp * Math.Cos(p.Phase * Frames.Deg);
        }
        var j2000Utc = new DateTime(2000, 1, 1, 11, 58, 56, DateTimeKind.Utc); // TT 12:00
        var rot = new IauRotationModel(e);
        var pos = rot.ToBodyFixed(Frames.PoleVector(a0, d0), j2000Utc);
        Assert.Equal(90.0, pos.LatitudeDeg, 4);
    }

    public static TheoryData<string, DateTime> BodiesAndDates()
    {
        var d = new TheoryData<string, DateTime>();
        foreach (var b in new[] { "earth", "moon", "mars" })
            foreach (var t in new[] { U(2026, 12, 8, 0, 0), U(1000, 1, 1, 0, 0), U(3000, 12, 31, 0, 0) })
                d.Add(b, t);
        return d;
    }

    private static IBodyRotation Rot(string b) => b switch
    {
        "earth" => BodyRotations.Earth,
        "moon" => BodyRotations.Moon,
        _ => BodyRotations.Mars,
    };

    [Theory]
    [MemberData(nameof(BodiesAndDates))]
    public void BodyFixedToEcliptic_InvertsToBodyFixed(string body, DateTime t)
    {
        var rot = Rot(body);
        var mt = rot.BodyFixedToEcliptic(t).Transpose();
        var rng = new Random(12345);
        for (int i = 0; i < 20; i++)
        {
            var v = new Vector3d(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5).Normalized();
            var a = rot.ToBodyFixed(v, t).ToUnitVector();
            var b = GeoPosition.FromVector(mt * v).ToUnitVector();
            double angleDeg = Math.Atan2(Vector3d.Cross(a, b).Length, Vector3d.Dot(a, b)) / Frames.Deg; // acos is ill-conditioned near 0
            Assert.True(angleDeg < 1e-9, $"{body} {t:o} dir {i}: angle {angleDeg}");
        }
    }

    [Theory]
    [MemberData(nameof(BodiesAndDates))]
    public void BodyFixedToEcliptic_IsProperRotation(string body, DateTime t)
    {
        var m = Rot(body).BodyFixedToEcliptic(t);
        var c1 = m * new Vector3d(1, 0, 0);
        var c2 = m * new Vector3d(0, 1, 0);
        var c3 = m * new Vector3d(0, 0, 1);
        var prod = m.Transpose() * m;
        var id = Matrix3d.Identity;
        foreach (var e in new[] { new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1) })
        {
            var d = prod * e - id * e;
            Assert.True(d.Length < 1e-12, $"M^T M != I: {d}");
        }
        double det = Vector3d.Dot(c1, Vector3d.Cross(c2, c3));
        Assert.True(Math.Abs(det - 1) < 1e-12, $"det {det}");
    }

    [Fact]
    public void EarthPoleAtJ2000()
    {
        var t = new DateTime(2000, 1, 1, 11, 58, 56, DateTimeKind.Utc);
        IBodyRotation earth = BodyRotations.Earth;
        var pole = earth.BodyFixedToEcliptic(t) * new Vector3d(0, 0, 1);
        var expected = new Vector3d(0, Math.Sin(Frames.ObliquityJ2000), Math.Cos(Frames.ObliquityJ2000));
        double angleDeg = Math.Atan2(Vector3d.Cross(pole, expected).Length, Vector3d.Dot(pole, expected)) / Frames.Deg;
        Assert.True(angleDeg < 0.01, $"angle {angleDeg}");
    }
}
