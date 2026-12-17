"""Audit recorded evidence without Unity. Run from the report directory."""
from pathlib import Path
from statistics import median
import csv
import math
import sys
import xml.etree.ElementTree as ET

from measure import reduce_file


def read(name, header=True):
    with open(name, encoding="utf-8-sig", newline="") as stream:
        return list((csv.DictReader if header else csv.reader)(stream))


def check(ok, where):
    if not ok:
        raise ValueError(where)


def check_layers():
    samples = {}
    for version in ("Before", "After"):
        counts = {}
        for label, *values in read(version + "Plants.csv", False):
            check(label not in counts and len(values) == 10, label)
            counts[label] = list(map(int, values))
            check(all(0 <= n < (65536 if i < 3 else 32768)
                      for i, n in enumerate(counts[label])), label + " buffer")
        check(len(counts) == 14 and not any(counts["Glacier"]), "sites or permanent ice")
        samples[version] = counts
    for name, old in samples["Before"].items():
        new = samples["After"][name]
        check(old[:3] == new[:3], name + " grass density")
        if name in ("Desert", "Tundra", "Alpine"):
            check(new[8] > old[8], name + " debris")
    print("14 views per build. Grass counts unchanged. No counter reached its draw limit.")
    for name in ("Tropics", "Coast", "Taiga", "Alpine", "Desert", "Tundra"):
        a, b = [v[name] for v in samples.values()]
        print(f"{name}: distant crowns {a[4]} -> {b[4]}, stones {a[8]} -> {b[8]}")


def check_samples():
    for version in ("Before", "After"):
        for tier, name in enumerate(("Performance", "High", "Ultra")):
            path = Path(version + name + ".csv")
            groups = list(reduce_file(path))
            check(len(groups) == 4 and len({row[2] for row in groups}) == 4, path)
            for record in groups:
                check(int(record[1]) == tier and record[3] == 180, path)
                check(record[-1] == 0, "queued in " + str(path))
        print(version, "3 profiles, 4 views, 180 full frames each. Queue empty.")
    before = read("BeforeOrbit.csv")
    after = read("AfterOrbit.csv")
    check(len(before) == len(after) == 1950, "planet traces")
    for a, b in zip(before, after):
        for key in ("quality", "pose", "frame", "diskPx", "visibility"):
            check(a[key] == b[key], (key, a["pose"]))
    print("13 orbital views x 150 frames. Same poses, disc sizes and visibility.")
    for group in ("Habitats", "Sites"):
        check(read("Before" + group + ".csv") == read("After" + group + ".csv"), group)
    print("Same surveyed coordinates, elevation, landmass, biome and illumination.")


def check_lighting():
    observations = []
    for version in ("Before", "After"):
        states = {r["key"]: r for r in read(version + "Lighting.csv")}
        for key in ("Dawn", "Noon", "Sunset", "Night"):
            r = states[key]
            check(math.isfinite(float(r["ev"])), key)
        check(float(states["Night"]["sunY"]) < 0 < float(states["Dawn"]["sunY"])
              < float(states["Noon"]["sunY"]), version)
        observations.append(states)
    for key in ("Dawn", "Noon", "Sunset", "Night"):
        a, b = [v[key] for v in observations]
        check(a["seconds"] == b["seconds"], key)
        check(abs(float(a["sunY"]) - float(b["sunY"])) < 1e-5, key)
    print("Venets: same time and star elevation at four times of day.")


def check_launch():
    data = read("Launch.csv")
    check(len(data) == 651, "launch samples")
    check(data[-1]["phase"] == "Orbit" and float(data[-1]["pe_m"]) > 0, "orbit")
    check("restore OK" in Path("Rails.txt").read_text(encoding="utf-8-sig"), "restore")
    print("Flight trace: 651 active samples, coast and restore confirmed.")


def check_stationary():
    for suffix in ("Air", "LOD"):
        series = []
        for version in ("Before", "After"):
            rows = read(version + suffix + ".csv", False)
            check(len(rows) == (7 if suffix == "Air" else 19), suffix)
            check(all(int(row[2]) == 0 for row in rows), "pending in " + suffix)
            series.append({r[0]: int(r[1]) for r in rows})
        check(series[0].keys() == series[1].keys(), suffix)
        print(suffix, "still frame queue empty. Max delta visible chunks",
              max(abs(n - series[1][k]) for k, n in series[0].items()))


def check_flight():
    data = read("Flight.csv")
    check(len(data) == 14 * 288, "film trace")
    check([int(r["frame"]) for r in data] == list(range(len(data))), "sequence")
    names = {row["site"] for row in data}
    check(len(names) == 14 and all(sum(row["site"] == name for row in data) == 288
                                   for name in names), "shot duration")
    for r in data:
        check(math.isfinite(float(r["height"])) and float(r["height"]) > 0, r)
    print("Flight: 4032 frames. Peak visible", max(int(r["visible"]) for r in data),
          "peak queued", max(int(r["pending"]) for r in data),
          "generation P50 ms", median(float(r["generationMs"]) for r in data))


if __name__ == "__main__":
    if not __debug__:
        sys.exit("Run without -O so that reduce_file also checks timings.")
    check_samples()
    check_layers()
    check_flight()
    check_stationary()
    check_lighting()
    check_launch()
    for key in ("EditMode", "PlayMode"):
        result = ET.parse(key + ".xml").getroot()
        print(key, result.get("result"), result.get("passed"), "/", result.get("total"))
        check(result.get("result") == "Passed", key)
