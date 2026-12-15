"""Makes src/AstroCore.Ephemeris/Data/planets-1949-2051.eph from JPL Horizons, and the reference positions the tests use.

Run from the repository root, in the venv described in README.md:
    python tools/ephemeris/build_ephemeris.py fetch|fit|reference|check

fetch      downloads positions into tools/ephemeris/.cache/ (files already there are kept)
fit        fits them with Chebyshev pieces and writes the .eph file
reference  downloads positions at dates that were NOT fitted, into the tests' Data folder
check      evaluates the written .eph file at those dates

File format, little-endian:
    8 bytes "ACEPH001"; int32 body count
    per body: int32 id; int32 center id; float64 start JD; float64 piece days; int32 pieces; int32 degree
    per body, per piece, per axis (x, y, z): float64 coefficient 0; float32 coefficients 1..degree   (km)
    32 bytes: SHA-256 of everything before
Within a piece, time runs from -1 at its start to +1 at its end.
"""
import array, datetime, hashlib, json, os, random, re, struct, sys, time, urllib.parse, urllib.request

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(ROOT, "tools", "ephemeris", ".cache", "horizons")
EPH = os.path.join(ROOT, "src", "AstroCore.Ephemeris", "Data", "planets-1949-2051.eph")
REFERENCE = os.path.join(ROOT, "tests", "AstroCore.Tests", "Data", "horizons-positions.json")
API = "https://ssd.jpl.nasa.gov/api/horizons.api"

START_JD = 2432917.5   # 1949-01-01 TDB
END_JD = 2470172.5     # 2051-01-01 TDB
FETCH_FROM, FETCH_TO = datetime.date(1949, 1, 1), datetime.date(2051, 4, 1)  # past the end, so the last piece is complete
MAX_ROWS = 60_000
MAX_FIT_KM, MAX_REFERENCE_KM = 10.0, 20.0

# name, Horizons id, center id, sample step (hours), piece length (days), degree
BODIES = [
    ("Mercury", 199, 10, 6, 32, 15),
    ("Venus", 299, 10, 12, 64, 8),
    ("Earth", 399, 10, 12, 32, 12),
    ("Moon", 301, 399, 6, 16, 13),
    ("Mars", 499, 10, 12, 64, 6),
    ("Jupiter", 599, 10, 3, 8, 16),
    ("Saturn", 699, 10, 12, 64, 18),
    ("Uranus", 799, 10, 12, 32, 14),
    ("Neptune", 899, 10, 12, 16, 12),
    ("Pluto", 999, 10, 3, 32, 23),
]

# Days of spacecraft encounters, all at 12:07 TDB.
ENCOUNTERS = ["1962-12-14", "1965-07-15", "1974-03-29", "1979-03-05", "1980-11-12", "1986-01-24", "1989-08-25",
              "2005-01-14", "2015-07-14"]
RANDOM_DATES, SEED = 24, 20261215


def jd_of(moment):
    return 2440587.5 + (moment - datetime.datetime(1970, 1, 1)).total_seconds() / 86400


def horizons(body, center, **span):
    """One Horizons vector request: (header text, rows of [jd, x, y, z] in km, J2000 ecliptic, TDB)."""
    query = dict(format="text", COMMAND=f"'{body}'", CENTER=f"'500@{center}'", EPHEM_TYPE="VECTORS", VEC_TABLE="'1'",
                 REF_PLANE="'ECLIPTIC'", REF_SYSTEM="'ICRF'", OUT_UNITS="'KM-S'", CSV_FORMAT="YES", OBJ_DATA="NO", **span)
    request = urllib.request.Request(API + "?" + urllib.parse.urlencode(query), headers={"User-Agent": "AstroCore-tools"})
    text = urllib.request.urlopen(request, timeout=300).read().decode()
    time.sleep(1)
    if "$$SOE" not in text:
        raise SystemExit(f"Horizons gave no data for {body}: {text[-600:]}")
    head, rest = text.split("$$SOE")
    for need in ("Ecliptic of J2000.0", "KM-S", "TDB"):
        if need not in head:
            raise SystemExit(f"Horizons header for {body} lacks '{need}'")
    rows = [l.split(",") for l in rest.split("$$EOE")[0].strip().splitlines()]
    return head, [[float(r[0]), float(r[2]), float(r[3]), float(r[4])] for r in rows]


def source_of(head):
    return re.sub(r"\s+", " ", re.search(r"Target body name:\s*(.*)", head).group(1)).strip()


def fetch():
    os.makedirs(CACHE, exist_ok=True)
    for name, body, center, hours, _, _ in BODIES:
        path = os.path.join(CACHE, f"{body}.f64")
        if os.path.exists(path):
            print(f"{name}: already downloaded")
            continue
        days = MAX_ROWS * hours // 24 - 2
        out, sources, day = array.array("d"), set(), FETCH_FROM
        while day < FETCH_TO:
            stop = min(day + datetime.timedelta(days=days), FETCH_TO)
            head, rows = horizons(body, center, START_TIME=f"'{day}'", STOP_TIME=f"'{stop}'", STEP_SIZE=f"'{hours}h'")
            sources.add(source_of(head))
            for row in rows:
                if not len(out) or row[0] > out[-4] + 1e-6:
                    out.extend(row)
            day = stop
        with open(path + ".part", "wb") as f:
            out.tofile(f)
        with open(os.path.join(CACHE, f"{body}.source.txt"), "w", encoding="utf-8") as f:
            f.write("; ".join(sorted(sources)))
        os.replace(path + ".part", path)
        print(f"{name}: {len(out) // 4} samples, {'; '.join(sorted(sources))}", flush=True)


def fit():
    table, blocks, failed = b"", b"", False
    for name, body, center, hours, length, degree in BODIES:
        data = np.fromfile(os.path.join(CACHE, f"{body}.f64")).reshape(-1, 4)
        per = length * 24 // hours                       # sample steps in a piece
        pieces = int(np.ceil((END_JD - START_JD) / length))
        if abs(data[0, 0] - START_JD) > 1e-6 or np.abs(np.diff(data[:, 0]) - hours / 24).max() > 1e-6:
            raise SystemExit(f"{name}: samples are not evenly spaced from {START_JD}")
        if pieces * per >= len(data):
            raise SystemExit(f"{name}: not enough samples for the last piece")
        y = data[np.arange(per + 1) + per * np.arange(pieces)[:, None], 1:]              # piece, sample, axis
        basis = np.polynomial.chebyshev.chebvander(np.linspace(-1, 1, per + 1), degree)
        coefficients = np.einsum("ks,psa->pak", np.linalg.pinv(basis[::2]), y[:, ::2])    # piece, axis, k: every second sample
        stored = coefficients.copy()
        stored[:, :, 1:] = coefficients[:, :, 1:].astype("<f4")
        worst = np.linalg.norm(np.einsum("sk,pak->psa", basis, stored) - y, axis=2).max()  # all samples
        print(f"{name:8} {length:3} d, degree {degree:2}, {pieces:5} pieces, max error {worst:.2f} km")
        failed |= worst > MAX_FIT_KM
        record = np.zeros((pieces, 3), dtype=[("c0", "<f8"), ("c", "<f4", (degree,))])
        record["c0"], record["c"] = stored[:, :, 0], stored[:, :, 1:]
        table += struct.pack("<iiddii", body, center, START_JD, float(length), pieces, degree)
        blocks += record.tobytes()
    if failed:
        raise SystemExit(f"A body missed the {MAX_FIT_KM} km limit; nothing written.")
    content = b"ACEPH001" + struct.pack("<i", len(BODIES)) + table + blocks
    os.makedirs(os.path.dirname(EPH), exist_ok=True)
    with open(EPH, "wb") as f:
        f.write(content + hashlib.sha256(content).digest())
    print(f"wrote {EPH}: {os.path.getsize(EPH):,} bytes")


def reference():
    rng = random.Random(SEED)
    first, last = datetime.datetime(1950, 1, 2), datetime.datetime(2049, 12, 30)
    rows = []
    for name, body, center, *_ in BODIES:
        moments = [first + datetime.timedelta(days=rng.randrange((last - first).days), hours=rng.randrange(24),
                                              minutes=2 * rng.randrange(30) + 1) for _ in range(RANDOM_DATES)]
        moments += [datetime.datetime.fromisoformat(d + "T12:07:00") for d in ENCOUNTERS]
        wanted = sorted(jd_of(m) for m in moments)
        _, got = horizons(body, center, TLIST="'" + " ".join(f"{jd:.9f}" for jd in wanted) + "'")
        if len(got) != len(wanted) or max(abs(g[0] - w) for g, w in zip(got, wanted)) > 1e-8:
            raise SystemExit(f"{name}: Horizons did not return the dates asked for")
        rows += [dict(id=str(body), center=str(center), jdTdb=g[0], xKm=g[1], yKm=g[2], zKm=g[3]) for g in got]
        print(f"{name}: {len(got)} reference dates", flush=True)
    doc = dict(source="JPL Horizons API, EPHEM_TYPE=VECTORS, geometric, J2000 ecliptic, km, TDB; "
                      "written by tools/ephemeris/build_ephemeris.py",
               fetchedUtc=datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), rows=rows)
    with open(REFERENCE, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=1)
        f.write("\n")


def check():
    content = open(EPH, "rb").read()
    if hashlib.sha256(content[:-32]).digest() != content[-32:]:
        raise SystemExit("The .eph file's checksum is wrong.")
    count, at = struct.unpack_from("<i", content, 8)[0], 12
    heads = [struct.unpack_from("<iiddii", content, at + 32 * k) for k in range(count)]
    at += 32 * count
    data = {}
    for body, center, start, length, pieces, degree in heads:
        kind = np.dtype([("c0", "<f8"), ("c", "<f4", (degree,))])
        data[str(body)] = (start, length, np.frombuffer(content, kind, pieces * 3, at).reshape(pieces, 3))
        at += pieces * 3 * kind.itemsize
    if at != len(content) - 32:
        raise SystemExit("The .eph file's length is wrong.")
    worst = {}
    for row in json.load(open(REFERENCE, encoding="utf-8"))["rows"]:
        start, length, pieces = data[row["id"]]
        k = int((row["jdTdb"] - start) // length)
        s = 2 * (row["jdTdb"] - start - k * length) / length - 1
        p = [np.polynomial.chebyshev.chebval(s, [a["c0"], *a["c"].astype(float)]) for a in pieces[k]]
        worst[row["id"]] = max(worst.get(row["id"], 0), float(np.linalg.norm(np.subtract(p, [row["xKm"], row["yKm"], row["zKm"]]))))
    for name, body, *_ in BODIES:
        print(f"{name:8} worst of the reference dates: {worst[str(body)]:.2f} km")
    if max(worst.values()) > MAX_REFERENCE_KM:
        raise SystemExit(f"Over the {MAX_REFERENCE_KM} km limit.")


if __name__ == "__main__":
    commands = dict(fetch=fetch, fit=fit, reference=reference, check=check)
    if len(sys.argv) != 2 or sys.argv[1] not in commands:
        raise SystemExit(__doc__)
    commands[sys.argv[1]]()
