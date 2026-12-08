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
    public void UnknownBodyRadiiThrow() => Assert.Throws<ArgumentException>(() => BodyConstants.Radii("ceres"));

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

    // ---- Stage 2 bodies (Mercury to Pluto) ----

    public static TheoryData<string> Stage2Ids => new() { "mercury", "venus", "jupiter", "saturn", "uranus", "neptune", "pluto" };

    private static IauRotationModel Stage2Model(string id) => id switch
    {
        "mercury" => BodyRotations.Mercury,
        "venus" => BodyRotations.Venus,
        "jupiter" => BodyRotations.Jupiter,
        "saturn" => BodyRotations.Saturn,
        "uranus" => BodyRotations.Uranus,
        "neptune" => BodyRotations.Neptune,
        "pluto" => BodyRotations.Pluto,
        _ => throw new ArgumentException(id),
    };

    [Theory]
    [MemberData(nameof(Stage2Ids))]
    public void Stage2Models_AreProperRotations(string body)
    {
        IBodyRotation rot = Stage2Model(body);
        foreach (var t in new[] { U(2026, 12, 8, 0, 0), U(1000, 1, 1, 0, 0), U(3000, 12, 31, 0, 0) })
        {
            var m = rot.BodyFixedToEcliptic(t);
            var prod = m.Transpose() * m;
            foreach (var e in new[] { new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1) })
            {
                var d = prod * e - Matrix3d.Identity * e;
                Assert.True(d.Length < 1e-12, $"{body} {t:o}: M^T M != I: {d}");
            }
            double det = Vector3d.Dot(m * new Vector3d(1, 0, 0), Vector3d.Cross(m * new Vector3d(0, 1, 0), m * new Vector3d(0, 0, 1)));
            Assert.True(Math.Abs(det - 1) < 1e-12, $"{body} {t:o}: det {det}");
        }
    }

    [Theory]
    [InlineData("mercury", true)]
    [InlineData("venus", false)]   // W rate -1.4813688 deg/day (Table 1)
    [InlineData("jupiter", true)]
    [InlineData("saturn", true)]
    [InlineData("uranus", false)]  // W rate -501.1600928 deg/day
    [InlineData("neptune", true)]
    [InlineData("pluto", true)]    // W rate +56.3625225 deg/day (positive in Table 1)
    public void Stage2Models_SpinSense(string body, bool wIncreases)
    {
        var rot = Stage2Model(body);
        double jd = AstroTime.ToJulianDayTT(U(2026, 12, 8, 0, 0));
        double w0 = rot.AnglesAt(jd).WDeg, w1 = rot.AnglesAt(jd + 1.0 / 24).WDeg;
        Assert.True(wIncreases ? w1 > w0 : w1 < w0, $"{body}: W {w0} -> {w1} over 1 h");
    }

    [Fact]
    public void Stage2Elements_AtJ2000_MatchTable1()
    {
        // At d = T = 0 the angles are the constants plus the periodic terms evaluated at their phases.
        double jd = AstroTime.J2000;
        var (a, d, w) = BodyRotations.Jupiter.AnglesAt(jd);
        Assert.Equal(268.056595 + 0.000117 * Math.Sin(99.360714 * Frames.Deg) + 0.000938 * Math.Sin(175.895369 * Frames.Deg)
            + 0.001432 * Math.Sin(300.323162 * Frames.Deg) + 0.000030 * Math.Sin(114.012305 * Frames.Deg)
            + 0.002150 * Math.Sin(49.511251 * Frames.Deg), a, 9);
        Assert.Equal(64.495303 + 0.000050 * Math.Cos(99.360714 * Frames.Deg) + 0.000404 * Math.Cos(175.895369 * Frames.Deg)
            + 0.000617 * Math.Cos(300.323162 * Frames.Deg) - 0.000013 * Math.Cos(114.012305 * Frames.Deg)
            + 0.000926 * Math.Cos(49.511251 * Frames.Deg), d, 9);
        Assert.Equal(284.95, w, 9);

        var (na, nd, nw) = BodyRotations.Neptune.AnglesAt(jd);
        double n = 357.85 * Frames.Deg;
        Assert.Equal(299.36 + 0.70 * Math.Sin(n), na, 9);
        Assert.Equal(43.46 - 0.51 * Math.Cos(n), nd, 9);
        Assert.Equal(249.978 - 0.48 * Math.Sin(n), nw, 9);

        var (_, _, mw) = BodyRotations.Mercury.AnglesAt(jd);
        double expectedMw = 329.5988 + 0.01067257 * Math.Sin(174.7910857 * Frames.Deg) - 0.00112309 * Math.Sin(349.5821714 * Frames.Deg)
            - 0.00011040 * Math.Sin(164.3732571 * Frames.Deg) - 0.00002539 * Math.Sin(339.1643429 * Frames.Deg)
            - 0.00000571 * Math.Sin(153.9554286 * Frames.Deg);
        Assert.Equal(expectedMw, mw, 9);
    }

    [Fact]
    public void Radii_Stage2()
    {
        // Archinal et al. 2018 Table 4 / NAIF pck00011.tpc BODYnnn_RADII (Jupiter, Saturn, Neptune: 1 bar).
        Assert.Equal((2440.53, 2438.26), BodyConstants.Radii("mercury"));
        Assert.Equal((6051.8, 6051.8), BodyConstants.Radii("venus"));
        Assert.Equal((71492.0, 66854.0), BodyConstants.Radii("jupiter"));
        Assert.Equal((60268.0, 54364.0), BodyConstants.Radii("saturn"));
        Assert.Equal((25559.0, 24973.0), BodyConstants.Radii("uranus"));
        Assert.Equal((24764.0, 24341.0), BodyConstants.Radii("neptune"));
        Assert.Equal((1188.3, 1188.3), BodyConstants.Radii("pluto"));
        Assert.Equal((71492.0, 66854.0), BodyConstants.Radii("Jupiter"));
    }
}
