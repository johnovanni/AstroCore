using AstroCore.Astronomy;

namespace AstroCore.Tests;

/// <summary>UTC to dynamical time against JPL Horizons' own offsets (TDB − UT, quantity 30, fetched 2026-12-15; TDB is within 2 ms of TT).</summary>
public class AstroTimeTests
{
    private static DateTime U(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1972, 6, 30, 42.184116)]
    [InlineData(1972, 7, 2, 43.184059)]
    [InlineData(1979, 3, 5, 50.185438)]   // Voyager 1 at Jupiter
    [InlineData(1985, 12, 31, 55.183884)]
    [InlineData(1986, 1, 1, 55.183913)]
    [InlineData(1986, 1, 24, 55.184577)]  // Voyager 2 at Uranus
    [InlineData(1989, 8, 25, 56.182756)]  // Voyager 2 at Neptune
    [InlineData(1998, 12, 31, 63.183859)]
    [InlineData(1999, 1, 2, 64.183916)]
    [InlineData(2005, 1, 14, 64.184331)]  // Huygens at Titan
    [InlineData(2015, 4, 15, 67.185618)]
    [InlineData(2016, 12, 31, 68.183926)]
    [InlineData(2017, 1, 2, 69.183984)]
    [InlineData(2026, 12, 15, 69.183445)]
    public void UtcToDynamicalTimeMatchesHorizonsSince1972(int year, int month, int day, double seconds)
    {
        var utc = U(year, month, day);
        Assert.Equal(seconds, AstroTime.TtMinusUtcSeconds(utc), 0.01);
        Assert.Equal(seconds, (AstroTime.ToJulianDayTT(utc) - AstroTime.ToJulianDayUtc(utc)) * 86400, 0.01);
    }

    [Theory]
    [InlineData(1965, 7, 15, 36.176577)]  // Mariner 4 at Mars
    [InlineData(1971, 12, 1, 41.994956)]
    public void UtcToDynamicalTimeIsCloseBefore1972(int year, int month, int day, double seconds) =>
        Assert.Equal(seconds, AstroTime.TtMinusUtcSeconds(U(year, month, day)), 0.6);

    /// <summary>Observed ΔT from Espenak and Meeus' table (NASA eclipse site).</summary>
    [Theory]
    [InlineData(1986, 54.87)]
    [InlineData(1990, 56.86)]
    [InlineData(1995, 60.79)]
    [InlineData(2000, 63.83)]
    public void DeltaTMatchesThePublishedTable(double year, double seconds) =>
        Assert.Equal(seconds, AstroTime.DeltaTSeconds(year), 0.2);

    [Fact]
    public void DynamicalTimeNeverJumpsByMoreThanALeapSecondBefore2050()
    {
        double last = AstroTime.TtMinusUtcSeconds(U(1945, 1, 1));
        for (var day = U(1945, 1, 2); day < U(2050, 1, 1); day = day.AddDays(1))
        {
            double now = AstroTime.TtMinusUtcSeconds(day);
            Assert.True(Math.Abs(now - last) < 1.001, $"{day:yyyy-MM-dd}: {last:F2} to {now:F2} s");
            last = now;
        }
    }

    [Fact]
    public void ALeapSecondStartsAtMidnight()
    {
        Assert.Equal(68.184, AstroTime.TtMinusUtcSeconds(U(2017, 1, 1).AddSeconds(-1)), 6);
        Assert.Equal(69.184, AstroTime.TtMinusUtcSeconds(U(2017, 1, 1)), 6);
    }

    [Fact]
    public void LocalTimesAreConvertedFirst()
    {
        var utc = U(2017, 1, 1).AddHours(-1);
        Assert.Equal(AstroTime.TtMinusUtcSeconds(utc), AstroTime.TtMinusUtcSeconds(utc.ToLocalTime()));
    }
}
