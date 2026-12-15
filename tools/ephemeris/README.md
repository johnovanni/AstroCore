# Ephemeris tool

`build_ephemeris.py` makes `src/AstroCore.Ephemeris/Data/planets-1949-2051.eph`, the planet, Pluto and Moon positions that the
`AstroCore.Ephemeris` library carries. Apps never run it; only this tool uses the network.

```
python -m venv tools/ephemeris/.cache/venv
tools/ephemeris/.cache/venv/Scripts/python -m pip install -r tools/ephemeris/requirements.txt
tools/ephemeris/.cache/venv/Scripts/python tools/ephemeris/build_ephemeris.py fetch      # then fit, reference, check
```

- **fetch** downloads positions from the [JPL Horizons API](https://ssd-api.jpl.nasa.gov/doc/horizons.html): geometric vectors, J2000 ecliptic, km,
  TDB, centers of the bodies; Sun-centered, except the Moon, which is Earth-centered. They are kept in `.cache/` (git-ignored).
- **fit** fits short Chebyshev pieces to every second sample and measures the error on all samples. It writes nothing if any body is over 10 km.
- **reference** downloads positions on 33 dates per body for the tests: 24 random dates (fixed seed) at odd minutes and 9 days of
  spacecraft encounters. None is a fitted sample.
- **check** compares the written file with those dates (limit 20 km).

The file format is described at the top of the script.

## Result (2026-12-15)

| Body | Horizons source | Sample step | Piece | Degree | Worst error, all samples | Worst error, reference dates |
|---|---|---|---|---|---|---|
| Mercury | DE441 | 6 h | 32 d | 15 | 5.14 km | 2.75 km |
| Venus | DE441 | 12 h | 64 d | 8 | 6.22 km | 4.26 km |
| Earth | DE441 | 12 h | 32 d | 12 | 7.21 km | 2.30 km |
| Moon (from Earth) | DE441 | 6 h | 16 d | 13 | 0.63 km | 0.15 km |
| Mars | mar099 | 12 h | 64 d | 6 | 8.07 km | 3.36 km |
| Jupiter | jup365_merged | 3 h | 8 d | 16 | 8.06 km | 2.36 km |
| Saturn | sat441l | 12 h | 64 d | 18 | 8.91 km | 7.43 km |
| Uranus | ura184_merged | 12 h | 32 d | 14 | 8.74 km | 7.35 km |
| Neptune | nep098_merged | 12 h | 16 d | 12 | 6.22 km | 4.61 km |
| Pluto | plu060_merged | 3 h | 32 d | 23 | 4.40 km | 2.90 km |

Jupiter and Pluto need close samples because their moons swing them around within days.
