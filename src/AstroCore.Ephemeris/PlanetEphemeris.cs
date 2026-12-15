using System.Buffers.Binary;
using System.Security.Cryptography;
using AstroCore.Astronomy;

namespace AstroCore.Ephemeris;

/// <summary>
/// JPL Horizons positions of the planets, Pluto and the Moon, stored as Chebyshev pieces that stay within 10 km of them.
/// Full use is 1950 to 2050; the data also covers 1949 and 2050 so that <see cref="PreciseOrbit"/> can change over smoothly.
/// Bodies are named by their Horizons ids: 199, 299, 399, 301 (from Earth), 499, 599, 699, 799, 899, 999.
/// The data file is made by tools/ephemeris/build_ephemeris.py, which also describes its format.
/// </summary>
public sealed class PlanetEphemeris
{
    /// <summary>1949-01-01: the first date with data.</summary>
    public const double DataStartJd = 2432917.5;
    /// <summary>1950-01-01: from here the data is used alone.</summary>
    public const double FullStartJd = 2433282.5;
    /// <summary>2050-01-01: up to here the data is used alone.</summary>
    public const double FullEndJd = 2469807.5;
    /// <summary>2051-01-01: the last date with data.</summary>
    public const double DataEndJd = 2470172.5;

    private const double AuKm = 149_597_870.7;
    private const string ResourceName = "planets-1949-2051.eph";
    private const int ChecksumBytes = 32, BodyHeaderBytes = 32;

    private static readonly Lazy<PlanetEphemeris> LazyDefault = new(() =>
    {
        using var stream = typeof(PlanetEphemeris).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"{ResourceName} is missing from AstroCore.Ephemeris.");
        return Load(stream, ResourceName);
    });

    /// <summary>One body's pieces. <c>Constant</c> holds coefficient 0 and <c>Rest</c> the others, by piece and then axis, in km.</summary>
    private sealed record Body(double Start, double PieceDays, int Pieces, int Degree, double[] Constant, float[] Rest);

    private readonly Dictionary<string, Body> _bodies;

    private PlanetEphemeris(Dictionary<string, Body> bodies) => _bodies = bodies;

    /// <summary>The data built into this library, loaded on first use.</summary>
    public static PlanetEphemeris Default => LazyDefault.Value;

    /// <summary>Reads a data file. Throws <see cref="InvalidDataException"/> naming <paramref name="name"/> if it is damaged.</summary>
    public static PlanetEphemeris Load(Stream stream, string name)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        ReadOnlySpan<byte> all = memory.GetBuffer().AsSpan(0, (int)memory.Length);

        if (all.Length < 12 + ChecksumBytes || !all[..8].SequenceEqual("ACEPH001"u8))
            throw new InvalidDataException($"{name} is not a planet position file.");
        var content = all[..^ChecksumBytes];
        if (!SHA256.HashData(content).AsSpan().SequenceEqual(all[^ChecksumBytes..]))
            throw new InvalidDataException($"{name} is damaged: its checksum does not match.");

        int count = BinaryPrimitives.ReadInt32LittleEndian(content[8..]);
        int at = 12 + count * BodyHeaderBytes;
        var bodies = new Dictionary<string, Body>(count);
        for (int b = 0; b < count; b++)
        {
            var head = content.Slice(12 + b * BodyHeaderBytes, BodyHeaderBytes);
            int id = BinaryPrimitives.ReadInt32LittleEndian(head);
            double start = BinaryPrimitives.ReadDoubleLittleEndian(head[8..]);
            double pieceDays = BinaryPrimitives.ReadDoubleLittleEndian(head[16..]);
            int pieces = BinaryPrimitives.ReadInt32LittleEndian(head[24..]);
            int degree = BinaryPrimitives.ReadInt32LittleEndian(head[28..]);
            if (start > DataStartJd || start + pieces * pieceDays < DataEndJd)
                throw new InvalidDataException($"{name} does not cover 1949 to 2051 for body {id}.");

            var constant = new double[pieces * 3];
            var rest = new float[pieces * 3 * degree];
            for (int k = 0; k < constant.Length; k++)
            {
                constant[k] = BinaryPrimitives.ReadDoubleLittleEndian(content[at..]);
                at += sizeof(double);
                for (int c = 0; c < degree; c++, at += sizeof(float))
                    rest[k * degree + c] = BinaryPrimitives.ReadSingleLittleEndian(content[at..]);
            }
            bodies.Add(id.ToString(System.Globalization.CultureInfo.InvariantCulture), new Body(start, pieceDays, pieces, degree, constant, rest));
        }
        if (at != content.Length) throw new InvalidDataException($"{name} has the wrong length.");
        return new PlanetEphemeris(bodies);
    }

    public bool Contains(string bodyId) => _bodies.ContainsKey(bodyId);

    /// <summary>
    /// Position of the body's center in AU, J2000 ecliptic, relative to the Sun (the Moon: relative to Earth).
    /// Throws <see cref="ArgumentOutOfRangeException"/> before <see cref="DataStartJd"/> or after <see cref="DataEndJd"/>.
    /// </summary>
    public Vector3d PositionAt(string bodyId, double jdTT)
    {
        if (!_bodies.TryGetValue(bodyId, out var body)) throw new ArgumentException($"No positions for body {bodyId}.", nameof(bodyId));
        if (!(jdTT >= DataStartJd && jdTT <= DataEndJd))
            throw new ArgumentOutOfRangeException(nameof(jdTT), jdTT, "Planet positions cover 1949-01-01 to 2051-01-01.");

        double pieceTime = (jdTT - body.Start) / body.PieceDays;
        int piece = Math.Min((int)pieceTime, body.Pieces - 1);
        double t = 2 * (pieceTime - piece) - 1;
        return new Vector3d(Evaluate(body, piece * 3, t), Evaluate(body, piece * 3 + 1, t), Evaluate(body, piece * 3 + 2, t)) / AuKm;
    }

    /// <summary>Clenshaw's recurrence for a Chebyshev series at <paramref name="t"/> in [-1, 1].</summary>
    private static double Evaluate(Body body, int series, double t)
    {
        double next = 0, afterNext = 0;
        for (int c = body.Degree; c >= 1; c--)
        {
            double current = 2 * t * next - afterNext + body.Rest[series * body.Degree + c - 1];
            afterNext = next;
            next = current;
        }
        return body.Constant[series] + t * next - afterNext;
    }

    /// <summary>How much the data counts at a date: 1 from 1950 to 2050, 0 outside 1949 to 2051, and a smooth step between.</summary>
    public static double Weight(double jdTT)
    {
        double t = jdTT < FullStartJd
            ? (jdTT - DataStartJd) / (FullStartJd - DataStartJd)
            : (DataEndJd - jdTT) / (DataEndJd - FullEndJd);
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
