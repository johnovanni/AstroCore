namespace AstroCore.Bodies;

/// <summary>Body sizes.</summary>
public static class BodyConstants
{
    /// <summary>
    /// Equatorial and polar radii in km, from Archinal et al. 2018 (IAU WGCCRE 2015 report,
    /// doi:10.1007/s10569-017-9805-5): Table 4 for the Sun (695,700; a sphere), the Earth (6378.1366 / 6356.7519)
    /// and Mars (3396.19 / 3376.20, the average of the north and south polar radii), Table 5 for the Moon
    /// (1737.4 mean radius for cartographic use). Stage 2 adds Table 4 values (as in NAIF pck00011.tpc BODYnnn_RADII):
    /// Mercury (2440.53 / 2438.26), Venus (6051.8, a sphere), Jupiter (71492 / 66854), Saturn (60268 / 54364),
    /// Uranus (25559 / 24973), Neptune (24764 / 24341; Jupiter, Saturn, Uranus and Neptune at the 1-bar level) and
    /// Pluto (1188.3, a sphere). Moons of other planets: Table 5 (pck00011.tpc BODYnnn_RADII). Io (1829.4 and 1819.4 along the
    /// equator, 1815.7), Europa (1562.6, 1560.3, 1559.5) and Titan (2575.15, 2574.78, 2574.47) have three axes; the equatorial radius
    /// here is the average of the two along the equator. Ganymede (2631.2), Callisto (2410.3) and Triton (1352.6) are spheres.
    /// Ids: "sun", "moon", "earth", "mars", "mercury", "venus", "jupiter", "saturn", "uranus", "neptune", "pluto",
    /// "io", "europa", "ganymede", "callisto", "titan", "triton"
    /// (case-insensitive).
    /// </summary>
    public static (double EquatorialKm, double PolarKm) Radii(string bodyId) => bodyId.ToLowerInvariant() switch
    {
        "sun" => (695700.0, 695700.0),
        "moon" => (1737.4, 1737.4),
        "earth" => (6378.1366, 6356.7519),
        "mars" => (3396.19, 3376.20),
        "mercury" => (2440.53, 2438.26),
        "venus" => (6051.8, 6051.8),
        "jupiter" => (71492.0, 66854.0),
        "saturn" => (60268.0, 54364.0),
        "uranus" => (25559.0, 24973.0),
        "neptune" => (24764.0, 24341.0),
        "pluto" => (1188.3, 1188.3),
        "io" => (1824.4, 1815.7),
        "europa" => (1561.45, 1559.5),
        "ganymede" => (2631.2, 2631.2),
        "callisto" => (2410.3, 2410.3),
        "titan" => (2574.965, 2574.47),
        "triton" => (1352.6, 1352.6),
        _ => throw new ArgumentException($"No radii for body '{bodyId}'.", nameof(bodyId)),
    };
}
