using System.Text.Json;
using AstroCore.Astronomy;
using AstroCore.Ephemeris;
using Xunit.Abstractions;

namespace AstroCore.Tests;

/// <summary>
/// JPL planet, Pluto and Moon positions against JPL Horizons on dates that were not used to make the data
/// (Data/horizons-positions.json, written by tools/ephemeris/build_ephemeris.py).
/// </summary>
public class PlanetEphemerisTests(ITestOutputHelper output)
{
    private const double AuKm = 149_597_870.7;
    private const string FileName = "planets-1949-2051.eph";
    private static readonly string[] Ids = ["199", "299", "399", "301", "499", "599", "699", "799", "899", "999"];

    private sealed record Row(string Id, double Jd, Vector3d Km);

    private static readonly Lazy<IReadOnlyList<Row>> Reference = new(() =>
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "horizons-positions.json")));
        return json.RootElement.GetProperty("rows").EnumerateArray().Select(r => new Row(
            r.GetProperty("id").GetString()!, r.GetProperty("jdTdb").GetDouble(),
            new Vector3d(r.GetProperty("xKm").GetDouble(), r.GetProperty("yKm").GetDouble(), r.GetProperty("zKm").GetDouble()))).ToArray();
    });

    private static byte[] FileBytes()
    {
        using var s = typeof(PlanetEphemeris).Assembly.GetManifestResourceStream(FileName)!;
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    [Fact]
    public void EveryReferencePositionIsWithin20Km()
    {
        foreach (var body in Reference.Value.GroupBy(r => r.Id))
        {
            double worst = body.Max(r => (PlanetEphemeris.Default.PositionAt(r.Id, r.Jd) * AuKm - r.Km).Length);
            output.WriteLine($"{body.Key}: worst {worst:F2} km of {body.Count()} dates");
            Assert.True(worst < 20, $"{body.Key}: {worst:F1} km");
        }
    }

    [Fact]
    public void ReferenceHasAtLeast20DatesPerBody()
    {
        Assert.Equal(Ids.Order(), Reference.Value.Select(r => r.Id).Distinct().Order());
        Assert.All(Ids, id => Assert.True(Reference.Value.Where(r => r.Id == id).Select(r => r.Jd).Distinct().Count() >= 20, id));
    }

    [Fact]
    public void PiecesJoinWithoutAJump()
    {
        const double ms = 0.001 / 86400;
        foreach (string id in Ids)
        {
            double worst = 0;
            // Every piece length is a multiple of 8 days, so every joint is on this grid.
            for (double jd = PlanetEphemeris.DataStartJd + 8; jd < PlanetEphemeris.DataEndJd; jd += 8)
                worst = Math.Max(worst, (PlanetEphemeris.Default.PositionAt(id, jd + ms) - PlanetEphemeris.Default.PositionAt(id, jd - ms)).Length * AuKm);
            output.WriteLine($"{id}: largest step at a joint {worst:F2} km");
            Assert.True(worst < 25, $"{id}: {worst:F1} km");
        }
    }

    [Fact]
    public void UndamagedDataLoads()
    {
        var loaded = PlanetEphemeris.Load(new MemoryStream(FileBytes()), "copy.eph");
        Assert.All(Ids, id => Assert.Equal(PlanetEphemeris.Default.PositionAt(id, 2444555.5), loaded.PositionAt(id, 2444555.5)));
    }

    [Theory]
    [InlineData("flipped")]
    [InlineData("short")]
    [InlineData("empty")]
    [InlineData("long")]
    public void DamagedDataIsRefusedByName(string damage)
    {
        byte[] bytes = FileBytes();
        switch (damage)
        {
            case "flipped": bytes[bytes.Length / 2] ^= 1; break;
            case "short": bytes = bytes[..(bytes.Length / 2)]; break;
            case "empty": bytes = []; break;
            case "long": bytes = [.. bytes, 0]; break;
        }
        var error = Assert.Throws<InvalidDataException>(() => PlanetEphemeris.Load(new MemoryStream(bytes), "broken.eph"));
        Assert.Contains("broken.eph", error.Message);
    }

    [Fact]
    public void OutsideTheDataThrows()
    {
        foreach (double jd in new[] { PlanetEphemeris.DataStartJd - 1, PlanetEphemeris.DataEndJd + 1, double.NaN })
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetEphemeris.Default.PositionAt("699", jd));
        Assert.True(PlanetEphemeris.Default.PositionAt("699", PlanetEphemeris.DataStartJd).Length > 8);
        Assert.True(PlanetEphemeris.Default.PositionAt("699", PlanetEphemeris.DataEndJd).Length > 8);
    }

    [Fact]
    public void KnowsWhichBodiesItHas()
    {
        Assert.All(Ids, id => Assert.True(PlanetEphemeris.Default.Contains(id)));
        Assert.False(PlanetEphemeris.Default.Contains("606"));
        Assert.Throws<ArgumentException>(() => PlanetEphemeris.Default.PositionAt("606", 2451545));
    }

    [Fact]
    public void ManyThreadsGetTheSameAnswer()
    {
        double Jd(int i) => PlanetEphemeris.DataStartJd + i * 3.7;
        var together = new Vector3d[10_000];
        Parallel.For(0, together.Length, i => together[i] = PlanetEphemeris.Default.PositionAt(Ids[i % 10], Jd(i)));
        for (int i = 0; i < together.Length; i++) Assert.Equal(PlanetEphemeris.Default.PositionAt(Ids[i % 10], Jd(i)), together[i]);
    }

    [Theory]
    [InlineData(PlanetEphemeris.DataStartJd - 1, 0)]
    [InlineData(PlanetEphemeris.DataStartJd, 0)]
    [InlineData(PlanetEphemeris.DataStartJd + 182.5, 0.5)]
    [InlineData(PlanetEphemeris.FullStartJd, 1)]
    [InlineData(2451545.0, 1)]
    [InlineData(PlanetEphemeris.FullEndJd, 1)]
    [InlineData(PlanetEphemeris.DataEndJd - 182.5, 0.5)]
    [InlineData(PlanetEphemeris.DataEndJd, 0)]
    [InlineData(PlanetEphemeris.DataEndJd + 1, 0)]
    public void WeightIsOneInsideAndZeroOutside(double jd, double weight) => Assert.Equal(weight, PlanetEphemeris.Weight(jd), 12);

    [Fact]
    public void TheDateLimitsAreTheStartsOfTheirYears()
    {
        static double Jd(int year) => AstroTime.ToJulianDayUtc(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(Jd(1949), PlanetEphemeris.DataStartJd);
        Assert.Equal(Jd(1950), PlanetEphemeris.FullStartJd);
        Assert.Equal(Jd(2050), PlanetEphemeris.FullEndJd);
        Assert.Equal(Jd(2051), PlanetEphemeris.DataEndJd);
    }
}
