namespace AstroCore.Bodies;

/// <summary>Quadratic polynomial C0 + C1·x + C2·x², in degrees.</summary>
public sealed record Polynomial(double C0, double C1, double C2)
{
    public double Evaluate(double x) => C0 + (C1 + C2 * x) * x;
}

/// <summary>
/// One periodic term of a WGCCRE rotation model. Its argument is θ = Phase + RatePerDay·d + RatePerDay2·d² (degrees,
/// d in days from J2000 TDB). It adds AlphaAmp·sin θ to α0, DeltaAmp·cos θ to δ0 and WAmp·sin θ to W (degrees).
/// </summary>
public sealed record PeriodicTerm(double AlphaAmp, double DeltaAmp, double WAmp, double Phase, double RatePerDay, double RatePerDay2);

/// <summary>
/// IAU WGCCRE rotational elements: north-pole right ascension α0 and declination δ0 (ICRF, degrees; polynomials in T,
/// Julian centuries from J2000 TDB) and prime-meridian angle W (degrees; polynomial in d, days from J2000 TDB),
/// plus periodic terms.
/// </summary>
public sealed record IauRotationElements(Polynomial Alpha0, Polynomial Delta0, Polynomial W, IReadOnlyList<PeriodicTerm> PeriodicTerms)
{
    private const double DaysPerCentury = 36525.0;

    /// <summary>
    /// The Sun. Archinal et al. 2018, "Report of the IAU Working Group on Cartographic Coordinates and Rotational
    /// Elements: 2015", Celest. Mech. Dyn. Astr. 130:22, doi:10.1007/s10569-017-9805-5, Table 1:
    /// α0 = 286.13, δ0 = 63.87, W = 84.176 + 14.1844000d. (Same values in NAIF pck00011.tpc, BODY10_*.)
    /// </summary>
    public static IauRotationElements Sun { get; } = new(
        new Polynomial(286.13, 0, 0),
        new Polynomial(63.87, 0, 0),
        new Polynomial(84.176, 14.1844000, 0),
        []);

    /// <summary>
    /// The Moon (mean-Earth/polar-axis frame, low-precision series). The 2015 report (Archinal et al. 2018, Table 2:
    /// "Moon — See Sect. 3") removed this low-precision series (abstract of that report), so the values are those
    /// of the 2009 report: Archinal et al. 2011, Celest. Mech. Dyn. Astr. 109:101–135, doi:10.1007/s10569-010-9320-4
    /// (not open access), as carried by NAIF pck00011.tpc (BODY301_POLE_RA/DEC/PM, BODY301_NUT_PREC_RA/DEC/PM, and the E1–E13
    /// rates in degrees per day from the comment above BODY3_NUT_PREC_ANGLES):
    /// α0 = 269.9949 + 0.0031T − 3.8787 sin E1 − 0.1204 sin E2 + 0.0700 sin E3 − 0.0172 sin E4 + 0.0072 sin E6
    ///      − 0.0052 sin E10 + 0.0043 sin E13;
    /// δ0 = 66.5392 + 0.0130T + 1.5419 cos E1 + 0.0239 cos E2 − 0.0278 cos E3 + 0.0068 cos E4 − 0.0029 cos E6
    ///      + 0.0009 cos E7 + 0.0008 cos E10 − 0.0009 cos E13;
    /// W  = 38.3213 + 13.17635815d − 1.4e−12 d² + 3.5610 sin E1 + 0.1208 sin E2 − 0.0642 sin E3 + 0.0158 sin E4
    ///      + 0.0252 sin E5 − 0.0066 sin E6 − 0.0047 sin E7 − 0.0046 sin E8 + 0.0028 sin E9 + 0.0052 sin E10
    ///      + 0.0040 sin E11 + 0.0019 sin E12 − 0.0044 sin E13.
    /// </summary>
    public static IauRotationElements Moon { get; } = new(
        new Polynomial(269.9949, 0.0031, 0),
        new Polynomial(66.5392, 0.0130, 0),
        new Polynomial(38.3213, 13.17635815, -1.4e-12),
        [
            //               α amp    δ amp    W amp    phase     rate (deg/day)
            new PeriodicTerm(-3.8787, 1.5419, 3.5610, 125.045, -0.0529921, 0), // E1
            new PeriodicTerm(-0.1204, 0.0239, 0.1208, 250.089, -0.1059842, 0), // E2
            new PeriodicTerm(0.0700, -0.0278, -0.0642, 260.008, 13.0120009, 0), // E3
            new PeriodicTerm(-0.0172, 0.0068, 0.0158, 176.625, 13.3407154, 0), // E4
            new PeriodicTerm(0.0, 0.0, 0.0252, 357.529, 0.9856003, 0),          // E5
            new PeriodicTerm(0.0072, -0.0029, -0.0066, 311.589, 26.4057084, 0), // E6
            new PeriodicTerm(0.0, 0.0009, -0.0047, 134.963, 13.0649930, 0),     // E7
            new PeriodicTerm(0.0, 0.0, -0.0046, 276.617, 0.3287146, 0),         // E8
            new PeriodicTerm(0.0, 0.0, 0.0028, 34.226, 1.7484877, 0),           // E9
            new PeriodicTerm(-0.0052, 0.0008, 0.0052, 15.134, -0.1589763, 0),   // E10
            new PeriodicTerm(0.0, 0.0, 0.0040, 119.743, 0.0036096, 0),          // E11
            new PeriodicTerm(0.0, 0.0, 0.0019, 239.961, 0.1643573, 0),          // E12
            new PeriodicTerm(0.0043, -0.0009, -0.0044, 25.053, 12.9590088, 0),  // E13
        ]);

    /// <summary>
    /// Mars. Archinal et al. 2018 (2015 report), doi:10.1007/s10569-017-9805-5, Table 1 (also NAIF pck00011.tpc,
    /// BODY499_* and BODY4_NUT_PREC_ANGLES 11–26). Angle rates are per Julian century T in the table; they are kept
    /// as printed and divided by 36525 here.
    /// α0 = 317.269202 − 0.10927547T + 0.000068 sin(198.991226 + 19139.4819985T) + 0.000238 sin(226.292679 + 38280.8511281T)
    ///      + 0.000052 sin(249.663391 + 57420.7251593T) + 0.000009 sin(266.183510 + 76560.6367950T)
    ///      + 0.419057 sin(79.398797 + 0.5042615T);
    /// δ0 = 54.432516 − 0.05827105T + 0.000051 cos(122.433576 + 19139.9407476T) + 0.000141 cos(43.058401 + 38280.8753272T)
    ///      + 0.000031 cos(57.663379 + 57420.7517205T) + 0.000005 cos(79.476401 + 76560.6495004T)
    ///      + 1.591274 cos(166.325722 + 0.5042615T);
    /// W  = 176.049863 + 350.891982443297d + 0.000145 sin(129.071773 + 19140.0328244T) + 0.000157 sin(36.352167 + 38281.0473591T)
    ///      + 0.000040 sin(56.668646 + 57420.9295360T) + 0.000001 sin(67.364003 + 76560.2552215T)
    ///      + 0.000001 sin(104.792680 + 95700.4387578T) + 0.584542 sin(95.391654 + 0.5042615T).
    /// </summary>
    public static IauRotationElements Mars { get; } = new(
        new Polynomial(317.269202, -0.10927547, 0),
        new Polynomial(54.432516, -0.05827105, 0),
        new Polynomial(176.049863, 350.891982443297, 0),
        [
            // α0 terms (sin)
            new PeriodicTerm(0.000068, 0, 0, 198.991226, 19139.4819985 / DaysPerCentury, 0),
            new PeriodicTerm(0.000238, 0, 0, 226.292679, 38280.8511281 / DaysPerCentury, 0),
            new PeriodicTerm(0.000052, 0, 0, 249.663391, 57420.7251593 / DaysPerCentury, 0),
            new PeriodicTerm(0.000009, 0, 0, 266.183510, 76560.6367950 / DaysPerCentury, 0),
            new PeriodicTerm(0.419057, 0, 0, 79.398797, 0.5042615 / DaysPerCentury, 0),
            // δ0 terms (cos)
            new PeriodicTerm(0, 0.000051, 0, 122.433576, 19139.9407476 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0.000141, 0, 43.058401, 38280.8753272 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0.000031, 0, 57.663379, 57420.7517205 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0.000005, 0, 79.476401, 76560.6495004 / DaysPerCentury, 0),
            new PeriodicTerm(0, 1.591274, 0, 166.325722, 0.5042615 / DaysPerCentury, 0),
            // W terms (sin)
            new PeriodicTerm(0, 0, 0.000145, 129.071773, 19140.0328244 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0, 0.000157, 36.352167, 38281.0473591 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0, 0.000040, 56.668646, 57420.9295360 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0, 0.000001, 67.364003, 76560.2552215 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0, 0.000001, 104.792680, 95700.4387578 / DaysPerCentury, 0),
            new PeriodicTerm(0, 0, 0.584542, 95.391654, 0.5042615 / DaysPerCentury, 0),
        ]);

    // ---- Stage 2 bodies: Mercury to Pluto. ----
    // Source for all of them: Archinal et al. 2018 (IAU WGCCRE 2015 report), Celest. Mech. Dyn. Astr. 130:22,
    // doi:10.1007/s10569-017-9805-5, Table 1, as carried by NAIF pck00011.tpc (BODYnnn_POLE_RA/DEC/PM and the
    // BODYn_NUT_PREC_ANGLES kernel variables). T is Julian centuries and d days from J2000 TDB.

    /// <summary>
    /// Mercury. Archinal et al. 2018 (2015 report), doi:10.1007/s10569-017-9805-5, Table 1 (NAIF pck00011.tpc, BODY199_*
    /// and BODY1_NUT_PREC_ANGLES; the angle rates are the per-day values quoted in the kernel comments):
    /// α0 = 281.0103 − 0.0328T; δ0 = 61.4155 − 0.0049T;
    /// W = 329.5988 + 6.1385108d + 0.01067257 sin M1 − 0.00112309 sin M2 − 0.00011040 sin M3 − 0.00002539 sin M4
    ///     − 0.00000571 sin M5,
    /// with M1 = 174.7910857 + 4.092335d, M2 = 349.5821714 + 8.184670d, M3 = 164.3732571 + 12.277005d,
    /// M4 = 339.1643429 + 16.369340d, M5 = 153.9554286 + 20.461675d.
    /// </summary>
    public static IauRotationElements Mercury { get; } = new(
        new Polynomial(281.0103, -0.0328, 0),
        new Polynomial(61.4155, -0.0049, 0),
        new Polynomial(329.5988, 6.1385108, 0),
        [
            //               α amp  δ amp  W amp          phase         rate (deg/day)
            new PeriodicTerm(0, 0, 0.01067257, 174.7910857, 4.092335, 0),    // M1
            new PeriodicTerm(0, 0, -0.00112309, 349.5821714, 8.184670, 0),   // M2
            new PeriodicTerm(0, 0, -0.00011040, 164.3732571, 12.277005, 0),  // M3
            new PeriodicTerm(0, 0, -0.00002539, 339.1643429, 16.369340, 0),  // M4
            new PeriodicTerm(0, 0, -0.00000571, 153.9554286, 20.461675, 0),  // M5
        ]);

    /// <summary>
    /// Venus. Archinal et al. 2018 (2015 report), Table 1 (NAIF pck00011.tpc, BODY299_*; unchanged from the 2009 report):
    /// α0 = 272.76; δ0 = 67.16; W = 160.20 − 1.4813688d (retrograde: W decreases).
    /// </summary>
    public static IauRotationElements Venus { get; } = new(
        new Polynomial(272.76, 0, 0),
        new Polynomial(67.16, 0, 0),
        new Polynomial(160.20, -1.4813688, 0),
        []);

    /// <summary>
    /// Jupiter, System III (the rotation of the magnetic field). Archinal et al. 2018 (2015 report), Table 1
    /// (NAIF pck00011.tpc, BODY599_* and BODY5_NUT_PREC_ANGLES 11–15; angle rates are per Julian century T in the table,
    /// kept as printed and divided by 36525 here):
    /// α0 = 268.056595 − 0.006499T + 0.000117 sin Ja + 0.000938 sin Jb + 0.001432 sin Jc + 0.000030 sin Jd + 0.002150 sin Je;
    /// δ0 = 64.495303 + 0.002413T + 0.000050 cos Ja + 0.000404 cos Jb + 0.000617 cos Jc − 0.000013 cos Jd + 0.000926 cos Je;
    /// W  = 284.95 + 870.5360000d;
    /// Ja = 99.360714 + 4850.4046T, Jb = 175.895369 + 1191.9605T, Jc = 300.323162 + 262.5475T,
    /// Jd = 114.012305 + 6070.2476T, Je = 49.511251 + 64.3000T.
    /// The δ0 amplitudes pair with Ja..Je in this order in pck00011.tpc (BODY599_NUT_PREC_DEC entries 11–15).
    /// </summary>
    public static IauRotationElements Jupiter { get; } = new(
        new Polynomial(268.056595, -0.006499, 0),
        new Polynomial(64.495303, 0.002413, 0),
        new Polynomial(284.95, 870.5360000, 0),
        [
            //               α amp (sin)  δ amp (cos)  W amp  phase        rate (deg/day)
            new PeriodicTerm(0.000117, 0.000050, 0, 99.360714, 4850.4046 / DaysPerCentury, 0),   // Ja
            new PeriodicTerm(0.000938, 0.000404, 0, 175.895369, 1191.9605 / DaysPerCentury, 0),  // Jb
            new PeriodicTerm(0.001432, 0.000617, 0, 300.323162, 262.5475 / DaysPerCentury, 0),   // Jc
            new PeriodicTerm(0.000030, -0.000013, 0, 114.012305, 6070.2476 / DaysPerCentury, 0), // Jd
            new PeriodicTerm(0.002150, 0.000926, 0, 49.511251, 64.3000 / DaysPerCentury, 0),     // Je
        ]);

    /// <summary>
    /// Saturn, System III. Archinal et al. 2018 (2015 report), Table 1 (NAIF pck00011.tpc, BODY699_*; no periodic terms in
    /// the 2015 report — its S1–S6 angles are for the satellites):
    /// α0 = 40.589 − 0.036T; δ0 = 83.537 − 0.004T; W = 38.90 + 810.7939024d.
    /// </summary>
    public static IauRotationElements Saturn { get; } = new(
        new Polynomial(40.589, -0.036, 0),
        new Polynomial(83.537, -0.004, 0),
        new Polynomial(38.90, 810.7939024, 0),
        []);

    /// <summary>
    /// Uranus. Archinal et al. 2018 (2015 report), Table 1 (NAIF pck00011.tpc, BODY799_*; retrograde, its U1–U16 angles are
    /// for the satellites): α0 = 257.311; δ0 = −15.175; W = 203.81 − 501.1600928d (W decreases).
    /// </summary>
    public static IauRotationElements Uranus { get; } = new(
        new Polynomial(257.311, 0, 0),
        new Polynomial(-15.175, 0, 0),
        new Polynomial(203.81, -501.1600928, 0),
        []);

    /// <summary>
    /// Neptune. Archinal et al. 2018 (2015 report), Table 1 (NAIF pck00011.tpc, BODY899_*, BODY8_NUT_PREC_ANGLES first angle):
    /// α0 = 299.36 + 0.70 sin N; δ0 = 43.46 − 0.51 cos N; W = 249.978 + 541.1397757d − 0.48 sin N;
    /// N = 357.85 + 52.316T. (α0 and W use sin N, δ0 uses cos N, the same form as PeriodicTerm.) The satellite angles
    /// N1–N7 are not needed for the planet.
    /// </summary>
    public static IauRotationElements Neptune { get; } = new(
        new Polynomial(299.36, 0, 0),
        new Polynomial(43.46, 0, 0),
        new Polynomial(249.978, 541.1397757, 0),
        [
            new PeriodicTerm(0.70, -0.51, -0.48, 357.85, 52.316 / DaysPerCentury, 0), // N
        ]);

    /// <summary>
    /// Pluto. Archinal et al. 2018 (2015 report), Table 1 (NAIF pck00011.tpc, BODY999_*; unchanged from the 2009 report):
    /// α0 = 132.993; δ0 = −6.163; W = 302.695 + 56.3625225d (the W rate is positive in the
    /// table, so W increases about the IAU pole, unlike Venus and Uranus).
    /// </summary>
    public static IauRotationElements Pluto { get; } = new(
        new Polynomial(132.993, 0, 0),
        new Polynomial(-6.163, 0, 0),
        new Polynomial(302.695, 56.3625225, 0),
        []);

    // ---- Moons of other planets. ----
    // Source: Archinal et al. 2018 (IAU WGCCRE 2015 report), doi:10.1007/s10569-017-9805-5, Table 2, as carried by NAIF pck00011.tpc
    // (SHA-256 3dff7b1dbeceaa01f25467767d3fa25816051c85d162d1edf04acb310ee28bb1; BODYnnn_POLE_RA/DEC/PM, BODYnnn_NUT_PREC_RA/DEC/PM).
    // They keep one side toward their planet. Angle rates are per Julian century T in the table and divided by 36525 here.

    // J3 to J8, the angles of Jupiter's moons (BODY5_NUT_PREC_ANGLES).
    private static PeriodicTerm J3(double a, double d, double w) => new(a, d, w, 283.90, 4850.7 / DaysPerCentury, 0);
    private static PeriodicTerm J4(double a, double d, double w) => new(a, d, w, 355.80, 1191.3 / DaysPerCentury, 0);
    private static PeriodicTerm J5(double a, double d, double w) => new(a, d, w, 119.90, 262.1 / DaysPerCentury, 0);
    private static PeriodicTerm J6(double a, double d, double w) => new(a, d, w, 229.80, 64.3 / DaysPerCentury, 0);
    private static PeriodicTerm J7(double a, double d, double w) => new(a, d, w, 352.25, 2382.6 / DaysPerCentury, 0);
    private static PeriodicTerm J8(double a, double d, double w) => new(a, d, w, 113.35, 6070.0 / DaysPerCentury, 0);

    /// <summary>Io (BODY501_*): α0 = 268.05 − 0.009T + 0.094 sin J3 + 0.024 sin J4; δ0 = 64.50 + 0.003T + 0.040 cos J3 + 0.011 cos J4;
    /// W = 200.39 + 203.4889538d − 0.085 sin J3 − 0.022 sin J4.</summary>
    public static IauRotationElements Io { get; } = new(
        new Polynomial(268.05, -0.009, 0), new Polynomial(64.50, 0.003, 0), new Polynomial(200.39, 203.4889538, 0),
        [J3(0.094, 0.040, -0.085), J4(0.024, 0.011, -0.022)]);

    /// <summary>Europa (BODY502_*): α0 = 268.08 − 0.009T + 1.086 sin J4 + 0.060 sin J5 + 0.015 sin J6 + 0.009 sin J7;
    /// δ0 = 64.51 + 0.003T + 0.468 cos J4 + 0.026 cos J5 + 0.007 cos J6 + 0.002 cos J7;
    /// W = 36.022 + 101.3747235d − 0.980 sin J4 − 0.054 sin J5 − 0.014 sin J6 − 0.008 sin J7.</summary>
    public static IauRotationElements Europa { get; } = new(
        new Polynomial(268.08, -0.009, 0), new Polynomial(64.51, 0.003, 0), new Polynomial(36.022, 101.3747235, 0),
        [J4(1.086, 0.468, -0.980), J5(0.060, 0.026, -0.054), J6(0.015, 0.007, -0.014), J7(0.009, 0.002, -0.008)]);

    /// <summary>Ganymede (BODY503_*): α0 = 268.20 − 0.009T − 0.037 sin J4 + 0.431 sin J5 + 0.091 sin J6;
    /// δ0 = 64.57 + 0.003T − 0.016 cos J4 + 0.186 cos J5 + 0.039 cos J6; W = 44.064 + 50.3176081d + 0.033 sin J4 − 0.389 sin J5 − 0.082 sin J6.</summary>
    public static IauRotationElements Ganymede { get; } = new(
        new Polynomial(268.20, -0.009, 0), new Polynomial(64.57, 0.003, 0), new Polynomial(44.064, 50.3176081, 0),
        [J4(-0.037, -0.016, 0.033), J5(0.431, 0.186, -0.389), J6(0.091, 0.039, -0.082)]);

    /// <summary>Callisto (BODY504_*): α0 = 268.72 − 0.009T − 0.068 sin J5 + 0.590 sin J6 + 0.010 sin J8;
    /// δ0 = 64.83 + 0.003T − 0.029 cos J5 + 0.254 cos J6 − 0.004 cos J8; W = 259.51 + 21.5710715d + 0.061 sin J5 − 0.533 sin J6 − 0.009 sin J8.</summary>
    public static IauRotationElements Callisto { get; } = new(
        new Polynomial(268.72, -0.009, 0), new Polynomial(64.83, 0.003, 0), new Polynomial(259.51, 21.5710715, 0),
        [J5(-0.068, -0.029, 0.061), J6(0.590, 0.254, -0.533), J8(0.010, -0.004, -0.009)]);

    /// <summary>Titan, the solid surface (BODY606_*): α0 = 39.4827; δ0 = 83.4279; W = 186.5855 + 22.5769768d.</summary>
    public static IauRotationElements Titan { get; } = new(
        new Polynomial(39.4827, 0, 0), new Polynomial(83.4279, 0, 0), new Polynomial(186.5855, 22.5769768, 0), []);

    /// <summary>Triton (BODY801_*, retrograde: W decreases), with multiples of N7 = 177.85 + 52.316T:
    /// α0 = 299.36 − 32.35 sin N7 − 6.28 sin 2N7 − 2.08 sin 3N7 − 0.74 sin 4N7 − 0.28 sin 5N7 − 0.11 sin 6N7 − 0.07 sin 7N7 − 0.02 sin 8N7 − 0.01 sin 9N7;
    /// δ0 = 41.17 + 22.55 cos N7 + 2.10 cos 2N7 + 0.55 cos 3N7 + 0.16 cos 4N7 + 0.05 cos 5N7 + 0.02 cos 6N7 + 0.01 cos 7N7;
    /// W = 296.53 − 61.2572637d + 22.25 sin N7 + 6.73 sin 2N7 + 2.05 sin 3N7 + 0.74 sin 4N7 + 0.28 sin 5N7 + 0.11 sin 6N7 + 0.05 sin 7N7
    /// + 0.02 sin 8N7 + 0.01 sin 9N7.</summary>
    public static IauRotationElements Triton { get; } = new(
        new Polynomial(299.36, 0, 0), new Polynomial(41.17, 0, 0), new Polynomial(296.53, -61.2572637, 0),
        [
            N7(1, -32.35, 22.55, 22.25), N7(2, -6.28, 2.10, 6.73), N7(3, -2.08, 0.55, 2.05), N7(4, -0.74, 0.16, 0.74), N7(5, -0.28, 0.05, 0.28),
            N7(6, -0.11, 0.02, 0.11), N7(7, -0.07, 0.01, 0.05), N7(8, -0.02, 0, 0.02), N7(9, -0.01, 0, 0.01),
        ]);

    private static PeriodicTerm N7(int times, double a, double d, double w) => new(a, d, w, times * 177.85, times * 52.316 / DaysPerCentury, 0);
}
