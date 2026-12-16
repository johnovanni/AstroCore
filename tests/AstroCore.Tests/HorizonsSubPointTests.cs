using System.Text.Json;
using AstroCore.Astronomy;
using AstroCore.Bodies;
using AstroCore.Earth;
using AstroCore.Orbits;
using Xunit.Abstractions;

namespace AstroCore.Tests;

/// <summary>
/// Sub-solar and sub-observer points of the Moon, Mars and the Sun, seen from the geocentre, against JPL Horizons
/// (Data/horizons-subpoints.json, written by tools/fetch-horizons-subpoints.ps1). Horizons' values are converted to
/// AstroCore's planetocentric, east-positive convention using the notes Horizons gives for each body.
/// </summary>
public class HorizonsSubPointTests(ITestOutputHelper output)
{
    private const double ToleranceDeg = 0.05;

    private static readonly Func<double, Vector3d> EarthHelio = jd => EarthMoonSystem.Earth.PositionAt(jd);
    private static readonly Func<double, Vector3d> MoonHelio = jd => EarthMoonSystem.Earth.PositionAt(jd) + EarthMoonSystem.Moon.PositionAt(jd);
    private static readonly Func<double, Vector3d> MarsHelio = jd => PlanetOrbits.Mars.PositionAt(jd);
    private static readonly Func<double, Vector3d> SunHelio = _ => new Vector3d(0, 0, 0);

    private sealed record Row(DateTime ObserverUtc, double LightTimeMinutes, GeoPosition? SubObserver, GeoPosition? SubSolar);

    private static readonly Lazy<JsonDocument> Json = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "horizons-subpoints.json"))));

    /// <summary>Rows for a body, converted to planetocentric latitude and east-positive longitude.</summary>
    private static IReadOnlyList<Row> Rows(string bodyId)
    {
        var body = Json.Value.RootElement.GetProperty("bodies").EnumerateArray()
            .Single(b => b.GetProperty("bodyId").GetString() == bodyId);
        string sense = body.GetProperty("longitudeSense").GetString()!;
        string latType = body.GetProperty("latitudeType").GetString()!;
        Assert.Contains(sense, new[] { "east", "west" });
        Assert.Contains(latType, new[] { "planetodetic", "planetocentric" });
        var (a, b) = BodyConstants.Radii(bodyId);

        GeoPosition? Convert(JsonElement lon, JsonElement lat)
        {
            if (lon.ValueKind == JsonValueKind.Null || lat.ValueKind == JsonValueKind.Null) return null;
            double lonEast = sense == "west" ? -lon.GetDouble() : lon.GetDouble();
            double phi = lat.GetDouble();
            if (latType == "planetodetic")
                phi = Math.Atan(Math.Tan(phi * Frames.Deg) * (b / a) * (b / a)) / Frames.Deg;
            return new GeoPosition(phi, GeoPosition.NormalizeLongitude(lonEast));
        }

        return body.GetProperty("rows").EnumerateArray().Select(r => new Row(
            DateTime.Parse(r.GetProperty("observerUtc").GetString()!, null, System.Globalization.DateTimeStyles.AdjustToUniversal),
            r.GetProperty("lightTimeMinutes").GetDouble(),
            Convert(r.GetProperty("subObserverLonDeg"), r.GetProperty("subObserverLatDeg")),
            Convert(r.GetProperty("subSolarLonDeg"), r.GetProperty("subSolarLatDeg")))).ToList();
    }

    private static double SeparationDeg(GeoPosition p, GeoPosition q)
    {
        var u = p.ToUnitVector();
        var v = q.ToUnitVector();
        return Math.Atan2(Vector3d.Cross(u, v).Length, Vector3d.Dot(u, v)) / Frames.Deg;
    }

    private static string Signed(double x) => (x >= 0 ? "+" : "") + x.ToString("F4", System.Globalization.CultureInfo.InvariantCulture);

    private void AssertAll(string label, IEnumerable<(DateTime utc, GeoPosition expected, GeoPosition actual)> cases)
    {
        double worst = 0;
        var lines = new List<string>();
        foreach (var (utc, expected, actual) in cases)
        {
            double err = SeparationDeg(expected, actual);
            worst = Math.Max(worst, err);
            lines.Add($"{label} {utc:yyyy-MM-dd}: error {err:F4} deg (lat {Signed(actual.LatitudeDeg - expected.LatitudeDeg)}, " +
                      $"lon {Signed(GeoPosition.NormalizeLongitude(actual.LongitudeDeg - expected.LongitudeDeg))}); " +
                      $"Horizons ({expected.LatitudeDeg:F4}, {expected.LongitudeDeg:F4}), AstroCore ({actual.LatitudeDeg:F4}, {actual.LongitudeDeg:F4})");
        }
        Assert.NotEmpty(lines);
        foreach (var l in lines) output.WriteLine(l);
        output.WriteLine($"{label} worst: {worst:F4} deg");
        Assert.True(worst <= ToleranceDeg, $"{label} worst error {worst:F4} deg > {ToleranceDeg} deg:\n" + string.Join("\n", lines));
    }

    /// <summary>
    /// Horizons' sub-solar point is "as seen by the observer at print-time": the body (and its rotation) are taken at
    /// the time the light now arriving left it, so AstroCore's sub-solar point is evaluated at t - one-way light time.
    /// </summary>
    private void CheckSubSolar(string bodyId, Func<double, Vector3d> helio, IBodyRotation rotation) =>
        AssertAll($"{bodyId} sub-solar", Rows(bodyId).Select(r =>
            (r.ObserverUtc, r.SubSolar!.Value,
             BodySubPoints.SubSolarPoint(helio, rotation, r.ObserverUtc.AddMinutes(-r.LightTimeMinutes)))));

    private void CheckSubObserver(string bodyId, Func<double, Vector3d> helio, IBodyRotation rotation) =>
        AssertAll($"{bodyId} sub-observer", Rows(bodyId).Select(r =>
            (r.ObserverUtc, r.SubObserver!.Value,
             BodySubPoints.SubObserverPoint(helio, rotation, EarthHelio, r.ObserverUtc))));

    [Fact] public void MoonSubSolar() => CheckSubSolar("moon", MoonHelio, BodyRotations.Moon);
    [Fact] public void MoonSubObserver() => CheckSubObserver("moon", MoonHelio, BodyRotations.Moon);
    [Fact] public void MarsSubSolar() => CheckSubSolar("mars", MarsHelio, BodyRotations.Mars);
    [Fact] public void MarsSubObserver() => CheckSubObserver("mars", MarsHelio, BodyRotations.Mars);
    [Fact] public void SunSubObserver() => CheckSubObserver("sun", SunHelio, BodyRotations.Sun);

    // ---- Stage 2 bodies (Mercury to Pluto), seen from the geocentre, light-time on ----
    //
    // Horizons observer table (quantities 14 = ObsSub-LON/LAT; 21 = one-way light time), fetched 2026-12-08, per body:
    //   https://ssd.jpl.nasa.gov/api/horizons.api?format=text&COMMAND='<id>'&OBJ_DATA='NO'&MAKE_EPHEM='YES'&EPHEM_TYPE='OBSERVER'
    //     &CENTER='500@399'&TLIST='2461382.5' '2462653.5'&TLIST_TYPE='JD'&TIME_TYPE='UT'&QUANTITIES='14,21'&ANG_FORMAT='DEG'
    //     &EXTRA_PREC='YES'&CSV_FORMAT='NO'          (id = 199, 299, 599, 699, 799, 899, 999; JD = 2026-12-08 and 2030-06-01, 00:00 UT)
    // The body's heliocentric J2000-ecliptic position (AstroCore has Keplerian orbits for Mars only) is a Horizons
    // vector table with the same dates:
    //   ...&EPHEM_TYPE='VECTORS'&CENTER='500@10'&REF_PLANE='ECLIPTIC'&REF_SYSTEM='ICRF'&OUT_UNITS='AU-D'&VEC_TABLE='2'
    //   (position in AU and velocity in AU/day at the observer date, extrapolated linearly over the light time).
    // Longitude sense and latitude type per header/footnote ("{West-longitude positive}", "planetodetic", radii as in
    // BodyConstants.Radii): Mercury, Jupiter (IAU System III), Saturn (System III) and Neptune are West-positive;
    // Venus, Uranus and Pluto are East-positive. AstroCore's planetocentric east-positive convention is derived from that.

    private const double Stage2ToleranceDeg = 0.5;

    private sealed record Stage2Case(string BodyId, string Date, double LonDeg, double LatDeg, bool WestPositive,
        double X, double Y, double Z, double Vx, double Vy, double Vz);

    private static readonly Stage2Case[] Stage2Cases =
    [
        new("mercury", "2026-12-08T00:00:00Z", 185.138248, -2.406466, true, -3.722439658380500E-01, -2.155721704901052E-01, 1.652329405005131E-02, 8.310829007451547E-03, -2.311439479011562E-02, -2.651245460422167E-03),
        new("mercury", "2030-06-01T00:00:00Z", 261.713562, 2.622757, true, 3.370481131780905E-01, -2.044343335134290E-01, -4.761828173655328E-02, 9.068268025761182E-03, 2.534331352228080E-02, 1.239643017878306E-03),
        new("venus", "2026-12-08T00:00:00Z", 42.313403, -1.016878, false, -1.558678091293383E-01, 7.017204248516685E-01, 1.863715751904951E-02, -1.981304127012380E-02, -4.497457705056837E-03, 1.081401765661258E-03),
        new("venus", "2030-06-01T00:00:00Z", 307.137004, 0.748648, false, 6.775723831193617E-01, -2.618084956933954E-01, -4.269412950267033E-02, 7.178564200899469E-03, 1.877990075565179E-02, -1.559586596605091E-04),
        new("jupiter", "2026-12-08T00:00:00Z", 150.430717, -0.455579, true, -3.866747290279704E+00, 3.665488035504899E+00, 7.128709473379781E-02, -5.284780290824148E-03, -5.128476149293881E-03, 1.395303748549105E-04),
        new("jupiter", "2030-06-01T00:00:00Z", 240.737883, -3.732651, true, -3.186088633680073E+00, -4.348290843262899E+00, 8.935825811135308E-02, 6.002271957926096E-03, -4.113357962949191E-03, -1.171973053879546E-04),
        new("saturn", "2026-12-08T00:00:00Z", 325.254040, -7.467346, true, 9.159483735847299E+00, 2.136822525193718E+00, -4.018175083877981E-01, -1.575606905130188E-03, 5.418651503086180E-03, -3.185089288810183E-05),
        new("saturn", "2030-06-01T00:00:00Z", 108.401563, -29.161763, true, 4.764415928066026E+00, 7.741339598052464E+00, -3.243918427355169E-01, -5.047236063009285E-03, 2.910832088912223E-03, 1.507040207558194E-04),
        new("uranus", "2026-12-08T00:00:00Z", 266.896546, 74.080600, false, 8.689975608467114E+00, 1.737714267452184E+01, -4.813681486930372E-02, -3.552190988695348E-03, 1.572961630237440E-03, 5.200253173151537E-05),
        new("uranus", "2030-06-01T00:00:00Z", 100.617851, 82.573602, false, 3.945773016269046E+00, 1.878166929091681E+01, 1.858047597990771E-02, -3.873810922896806E-03, 6.221009067419889E-04, 5.235646834735954E-05),
        new("neptune", "2026-12-08T00:00:00Z", 140.710407, -20.021445, true, 2.982517022275539E+01, 1.594428270893016E+00, -7.201509467851285E-01, -1.936575885731643E-04, 3.149748508294443E-03, -6.070120561239702E-05),
        new("neptune", "2030-06-01T00:00:00Z", 316.079612, -15.696498, true, 2.931900604259325E+01, 5.570253170717599E+00, -7.904619998398560E-01, -6.026376470775542E-04, 3.099832281903621E-03, -4.960712925927942E-05),
        new("pluto", "2026-12-08T00:00:00Z", 104.218889, 59.668489, false, 2.014618199061703E+01, -2.929748273727606E+01, -2.691779550901536E+00, 2.670484259337920E-03, 1.064260164689232E-03, -9.007580072580289E-04),
        new("pluto", "2030-06-01T00:00:00Z", 90.608092, 60.572635, false, 2.343853032075958E+01, -2.778794956706517E+01, -3.806468382710583E+00, 2.506569362607641E-03, 1.293666338463191E-03, -8.752999583481434E-04),

        // Moons of other planets (id = 501, 502, 503, 504, 606, 801), fetched 2026-12-16: the same requests, and one more date near a Voyager flyby.
        // Io to Titan are "{West-longitude positive}", Triton "{East-longitude positive}".
        new("io", "1979-03-05T00:00:00Z", 211.215290, 0.642964, true, -3.217521076475431E+00, 4.195473504229877E+00, 5.487619210689099E-02, -2.046430095552056E-03, 4.928592880707718E-03, 5.356506148616140E-04),
        new("io", "2026-12-08T00:00:00Z", 88.956714, -0.384974, true, -3.868135349345986E+00, 3.663035984034951E+00, 7.117831139901090E-02, 3.449039993310027E-03, -1.002199714252117E-02, 8.780302023902344E-05),
        new("io", "2030-06-01T00:00:00Z", 160.566265, -3.299548, true, -3.183781406044046E+00, -4.346677858034037E+00, 8.944971036739131E-02, 2.225992911204116E-04, 4.072408915832894E-03, 8.400751703007927E-05),
        new("europa", "1979-07-09T00:00:00Z", 162.990842, 0.703350, true, -3.929739834120390E+00, 3.594146974470478E+00, 7.314210224799210E-02, 1.889614733925499E-03, -1.563018978301470E-03, 3.262359412834272E-04),
        new("europa", "2026-12-08T00:00:00Z", 138.696628, -0.849522, true, -3.865396491716724E+00, 3.661180989744409E+00, 7.118518681112437E-02, 2.253204864442930E-03, -2.824134024428653E-03, 3.592110421248559E-04),
        new("europa", "2030-06-01T00:00:00Z", 22.801688, -2.927822, true, -3.187376191725939E+00, -4.352550720856784E+00, 8.922063558574599E-02, 1.366925676511887E-02, -6.381667805802640E-03, -6.833686106037222E-05),
        new("ganymede", "1979-07-09T00:00:00Z", 196.784442, 0.312827, true, -3.925624241266033E+00, 3.594440524781964E+00, 7.322678804670890E-02, -1.948262980285006E-03, 1.525141864829284E-04, 3.556823255129310E-04),
        new("ganymede", "2026-12-08T00:00:00Z", 73.842705, -0.326000, true, -3.872295076859074E+00, 3.660962570788529E+00, 7.103283934972443E-02, -1.301891014993104E-03, -9.978543816427127E-03, 1.243864491140763E-05),
        new("ganymede", "2030-06-01T00:00:00Z", 224.355590, -3.395490, true, -3.186516802804588E+00, -4.341154120770113E+00, 8.962353768740591E-02, -2.711087042815786E-04, -4.474964037327033E-03, -2.268771102668564E-04),
        new("callisto", "1979-07-08T00:00:00Z", 179.549623, 0.263747, true, -3.917997693103608E+00, 3.594248751879245E+00, 7.294567205477705E-02, -1.734270006883763E-03, -1.937516111984075E-03, 2.928990633319331E-04),
        new("callisto", "2026-12-08T00:00:00Z", 96.430683, -0.491864, true, -3.872295068058887E+00, 3.654138089115753E+00, 7.085695243812885E-02, -1.033448659887705E-03, -7.175987045022934E-03, 1.325749077703802E-04),
        new("callisto", "2030-06-01T00:00:00Z", 69.855039, -3.009938, true, -3.179674166855510E+00, -4.359082693259745E+00, 8.910819134619470E-02, 1.006693460580288E-02, -1.661950010212249E-03, 1.324753647190192E-05),
        new("titan", "1980-11-12T00:00:00Z", 186.556961, 6.043697, true, -9.493352187312928E+00, -3.573856469847955E-01, 3.819543726286376E-01, -1.089276158669389E-03, -2.785224085775503E-03, -1.253002613595952E-03),
        new("titan", "2026-12-08T00:00:00Z", 108.130290, -6.251176, true, 9.155118530556379E+00, 2.143289483122804E+00, -4.047177485192838E-01, -4.284505846333925E-03, 4.102478605809257E-03, 9.162259411031059E-04),
        new("titan", "2030-06-01T00:00:00Z", 312.545681, -24.480422, true, 4.772032048197518E+00, 7.742984273717105E+00, -3.259971679691655E-01, -5.918014880463199E-03, 5.777996368911897E-03, -1.239249849804319E-03),
        new("triton", "1989-08-25T00:00:00Z", 316.670056, -44.815530, false, 6.000721093490063E+00, -2.960936188066789E+01, 4.696729597088981E-01, 9.600006110856694E-04, -7.890563855388116E-04, -1.449682100417089E-04),
        new("triton", "2026-12-08T00:00:00Z", 200.500532, -30.026481, false, 2.982339594207046E+01, 1.594522709529891E+00, -7.185806798002174E-01, 8.243740830687777E-04, 5.233742586387724E-03, 9.638822365488984E-04),
        new("triton", "2030-06-01T00:00:00Z", 307.119308, -22.862485, false, 2.932018600658396E+01, 5.572183539289003E+00, -7.897520784678819E-01, 1.122917981687189E-03, 2.713696954507671E-03, -1.866937871908657E-03),
    ];

    private void CheckStage2SubObserver(string bodyId, IBodyRotation rotation, int count = 2, double toleranceDeg = Stage2ToleranceDeg)
    {
        var (a, b) = BodyConstants.Radii(bodyId);
        var cases = Stage2Cases.Where(c => c.BodyId == bodyId).Select(c =>
        {
            var utc = DateTime.Parse(c.Date, null, System.Globalization.DateTimeStyles.AdjustToUniversal);
            double jd0 = AstroTime.ToJulianDayTT(utc);
            Vector3d Helio(double jd) => new Vector3d(c.X, c.Y, c.Z) + new Vector3d(c.Vx, c.Vy, c.Vz) * (jd - jd0);
            double phi = Math.Atan(Math.Tan(c.LatDeg * Frames.Deg) * (b / a) * (b / a)) / Frames.Deg; // planetodetic -> planetocentric
            var expected = new GeoPosition(phi, GeoPosition.NormalizeLongitude(c.WestPositive ? -c.LonDeg : c.LonDeg));
            return (utc, expected, BodySubPoints.SubObserverPoint(Helio, rotation, EarthHelio, utc));
        }).ToList();
        Assert.Equal(count, cases.Count);
        double worst = 0;
        foreach (var (utc, expected, actual) in cases)
        {
            double err = SeparationDeg(expected, actual);
            worst = Math.Max(worst, err);
            output.WriteLine($"{bodyId} sub-observer {utc:yyyy-MM-dd}: error {err:F4} deg; Horizons ({expected.LatitudeDeg:F4}, {expected.LongitudeDeg:F4}), AstroCore ({actual.LatitudeDeg:F4}, {actual.LongitudeDeg:F4})");
        }
        Assert.True(worst <= toleranceDeg, $"{bodyId} worst sub-observer error {worst:F4} deg > {toleranceDeg} deg");
    }

    [Fact] public void MercurySubObserver() => CheckStage2SubObserver("mercury", BodyRotations.Mercury);
    [Fact] public void VenusSubObserver() => CheckStage2SubObserver("venus", BodyRotations.Venus);
    [Fact] public void JupiterSubObserver() => CheckStage2SubObserver("jupiter", BodyRotations.Jupiter);
    [Fact] public void SaturnSubObserver() => CheckStage2SubObserver("saturn", BodyRotations.Saturn);
    [Fact] public void UranusSubObserver() => CheckStage2SubObserver("uranus", BodyRotations.Uranus);
    [Fact] public void NeptuneSubObserver() => CheckStage2SubObserver("neptune", BodyRotations.Neptune);
    [Fact] public void PlutoSubObserver() => CheckStage2SubObserver("pluto", BodyRotations.Pluto);

    // Tighter than the planets: 0.05 deg is about 2 km on these moons. Horizons turns them with the same IAU models.
    [Fact] public void IoSubObserver() => CheckStage2SubObserver("io", BodyRotations.Io, 3, 0.05);
    [Fact] public void EuropaSubObserver() => CheckStage2SubObserver("europa", BodyRotations.Europa, 3, 0.05);
    [Fact] public void GanymedeSubObserver() => CheckStage2SubObserver("ganymede", BodyRotations.Ganymede, 3, 0.05);
    [Fact] public void CallistoSubObserver() => CheckStage2SubObserver("callisto", BodyRotations.Callisto, 3, 0.05);
    [Fact] public void TitanSubObserver() => CheckStage2SubObserver("titan", BodyRotations.Titan, 3, 0.05);
    [Fact] public void TritonSubObserver() => CheckStage2SubObserver("triton", BodyRotations.Triton, 3, 0.05);
}
