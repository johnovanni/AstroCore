using AstroCore.Astronomy;
using AstroCore.Orbits;

namespace AstroCore.Ephemeris;

/// <summary>
/// A planet's, Pluto's or the Moon's position from <see cref="PlanetEphemeris"/> for 1950 to 2050, and from another model
/// outside that. During 1949 and 2050 it glides from one to the other, so nothing jumps.
/// </summary>
public sealed class PreciseOrbit : IOrbitModel
{
    private readonly string _bodyId;
    private readonly IOrbitModel _outside;

    /// <param name="bodyId">The body's Horizons id, e.g. "699" for Saturn.</param>
    /// <param name="outside">The model for other dates, relative to the same parent. It also gives the period and orbit figures.</param>
    public PreciseOrbit(string bodyId, IOrbitModel outside)
    {
        ArgumentNullException.ThrowIfNull(outside);
        if (!PlanetEphemeris.Default.Contains(bodyId)) throw new ArgumentException($"No positions for body {bodyId}.", nameof(bodyId));
        _bodyId = bodyId;
        _outside = outside;
    }

    public Vector3d PositionAt(double jdTT)
    {
        double weight = PlanetEphemeris.Weight(jdTT);
        if (!(weight > 0)) return _outside.PositionAt(jdTT);
        var precise = PlanetEphemeris.Default.PositionAt(_bodyId, jdTT);
        if (weight >= 1) return precise;
        var outside = _outside.PositionAt(jdTT);
        return outside + (precise - outside) * weight;
    }

    public double? PeriodDays => _outside.PeriodDays;

    /// <summary>The path over one period centered on the date. An orbit without a period uses the outside model's path.</summary>
    public IReadOnlyList<Vector3d> SamplePath(double jdTT, int segments, double maxRadiusAu)
    {
        if (PeriodDays is not double period) return _outside.SamplePath(jdTT, segments, maxRadiusAu);
        var points = new Vector3d[segments + 1];
        for (int k = 0; k <= segments; k++) points[k] = PositionAt(jdTT + period * ((double)k / segments - 0.5));
        return points;
    }

    /// <summary>The outside model's orbit figures, with a source that says where the position comes from.</summary>
    public OrbitSummary Describe(double jdTT)
    {
        var figures = _outside.Describe(jdTT);
        double weight = PlanetEphemeris.Weight(jdTT);
        if (!(weight > 0)) return figures;
        string position = weight >= 1
            ? "JPL Horizons, within 10 km"
            : "changing between JPL Horizons and the approximate model";
        return figures with { Source = $"Position: {position}. Orbit figures: {figures.Source}" };
    }
}
