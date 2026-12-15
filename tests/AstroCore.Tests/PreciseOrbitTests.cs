using AstroCore.Astronomy;
using AstroCore.Ephemeris;
using AstroCore.Orbits;

namespace AstroCore.Tests;

/// <summary>The precise positions with the approximate models around them: what each date uses, and no jump between.</summary>
public class PreciseOrbitTests
{
    private const double AuKm = 149_597_870.7;

    // JPL approximate elements for Saturn, as SolarSystem3D uses them.
    private static readonly PlanetOrbit Saturn = new(9.53667594, -0.00125060, 0.05386179, -0.00050991, 2.48599187, 0.00193609,
                                                     49.95424423, 1222.49362201, 92.59887831, -0.41897216, 113.66242448, -0.28867794);

    public static TheoryData<string> Bodies => ["699", "301"];

    private static IOrbitModel Old(string id) => id == "301" ? EarthMoonSystem.Moon : Saturn;
    private static double Jd(int year, int month = 1, int day = 1) =>
        AstroTime.ToJulianDayUtc(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));

    [Theory, MemberData(nameof(Bodies))]
    public void FarOutsideEqualsTheOldModelExactly(string id)
    {
        var orbit = new PreciseOrbit(id, Old(id));
        foreach (int year in new[] { 1000, 1800, 1949, 2051, 2100, 3000 })
            Assert.Equal(Old(id).PositionAt(Jd(year)), orbit.PositionAt(Jd(year)));
    }

    [Theory, MemberData(nameof(Bodies))]
    public void InsideEqualsThePreciseModelExactly(string id)
    {
        var orbit = new PreciseOrbit(id, Old(id));
        foreach (double jd in new[] { Jd(1950), Jd(1980, 11, 12), Jd(2050) })
            Assert.Equal(PlanetEphemeris.Default.PositionAt(id, jd), orbit.PositionAt(jd));
    }

    [Theory, MemberData(nameof(Bodies))]
    public void NoJumpAtTheFourEdges(string id)
    {
        const double second = 1.0 / 86400;
        var orbit = new PreciseOrbit(id, Old(id));
        foreach (int year in new[] { 1949, 1950, 2050, 2051 })
        {
            Vector3d before = orbit.PositionAt(Jd(year) - second), at = orbit.PositionAt(Jd(year)), after = orbit.PositionAt(Jd(year) + second);
            Assert.True(((after - at) - (at - before)).Length * AuKm < 1, $"{id} at {year}");
            Assert.True((after - before).Length > 0);
        }
    }

    [Theory, MemberData(nameof(Bodies))]
    public void BlendStaysBetweenTheTwoModels(string id)
    {
        var orbit = new PreciseOrbit(id, Old(id));
        foreach (double jd in new[] { Jd(1949, 7), Jd(2050, 7) })
        {
            Vector3d old = Old(id).PositionAt(jd), precise = PlanetEphemeris.Default.PositionAt(id, jd), p = orbit.PositionAt(jd);
            double apart = (old - precise).Length;
            Assert.InRange((p - old).Length, apart * 0.4, apart * 0.6);
            Assert.InRange((p - precise).Length, apart * 0.4, apart * 0.6);
        }
    }

    [Fact]
    public void SamplePathHasSegmentsPlusOnePoints()
    {
        var orbit = new PreciseOrbit("301", EarthMoonSystem.Moon);
        double jd = Jd(1980), period = EarthMoonSystem.Moon.PeriodDays!.Value;
        var path = orbit.SamplePath(jd, 48, 100);
        Assert.Equal(49, path.Count);
        Assert.Equal(orbit.PositionAt(jd), path[24]);
        Assert.Equal(orbit.PositionAt(jd - period / 2), path[0]);
        Assert.Equal(period, orbit.PeriodDays);
    }

    [Fact]
    public void DescribeNamesTheSourceInUse()
    {
        var orbit = new PreciseOrbit("699", Saturn);
        string Source(double jd) => orbit.Describe(jd).Source;
        string OldSource(double jd) => Saturn.Describe(jd).Source;
        Assert.Equal("Position: JPL Horizons, within 10 km. Orbit figures: " + OldSource(Jd(1980)), Source(Jd(1980)));
        Assert.Equal("Position: changing between JPL Horizons and the approximate model. Orbit figures: " + OldSource(Jd(2050, 7)), Source(Jd(2050, 7)));
        Assert.Equal(OldSource(Jd(1900)), Source(Jd(1900)));
        Assert.Equal(Saturn.Describe(Jd(1980)) with { Source = "" }, orbit.Describe(Jd(1980)) with { Source = "" });
    }

    [Fact]
    public void UnknownBodyIsRefused() =>
        Assert.Contains("606", Assert.Throws<ArgumentException>(() => new PreciseOrbit("606", Saturn)).Message);
}
