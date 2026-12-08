namespace AstroCore.Bodies;

/// <summary>Ready-made rotation models (see <see cref="IauRotationElements"/> for the sources of the IAU elements).</summary>
public static class BodyRotations
{
    public static EarthRotationModel Earth { get; } = new();
    public static IauRotationModel Sun { get; } = new(IauRotationElements.Sun);
    public static IauRotationModel Moon { get; } = new(IauRotationElements.Moon);
    public static IauRotationModel Mars { get; } = new(IauRotationElements.Mars);
    public static IauRotationModel Mercury { get; } = new(IauRotationElements.Mercury);
    public static IauRotationModel Venus { get; } = new(IauRotationElements.Venus);
    public static IauRotationModel Jupiter { get; } = new(IauRotationElements.Jupiter);
    public static IauRotationModel Saturn { get; } = new(IauRotationElements.Saturn);
    public static IauRotationModel Uranus { get; } = new(IauRotationElements.Uranus);
    public static IauRotationModel Neptune { get; } = new(IauRotationElements.Neptune);
    public static IauRotationModel Pluto { get; } = new(IauRotationElements.Pluto);
}
