"""Audit the recorded OA-VE-001 workflow with Python 3 (standard library)."""
import csv
import hashlib
import itertools
import json
from pathlib import Path
from statistics import mean
from math import ceil, isfinite

HERE = Path(__file__).resolve().parent


def rows(name):
    with (HERE / name).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def require(ok, message):
    if not ok:
        raise ValueError(message)


def sequence(samples, name):
    return [int(value) for value, _ in itertools.groupby(r[name] for r in samples)]


def percentile(values, p):
    return sorted(values)[ceil(len(values)*p/100)-1]


def verify():
    for suite, expected in (("EditMode", 248), ("PlayMode", 109)):
        tests = rows(suite+".csv")
        require(len(tests) == expected, suite)
        require(all(t["result"] == "Passed" for t in tests), suite)
        print(suite, len(tests), "passed")

    movie_hash = hashlib.sha256((HERE / "Flight.mp4").read_bytes()).hexdigest()
    require(movie_hash == "6684e7519f12bcc05c4bdf064779329fdf67c7eac7a3639958ec675898cf3f06",
            "Wrong Player review video")
    raw = (HERE / "Vehicle.json").read_bytes()
    signature = hashlib.sha256(raw).hexdigest()
    require(signature == "202200db3293e1557bc1b35a0d9807bffa11f3272c46c357086bb32b23f6c47e",
            "Wrong flight drawing")
    parts = json.loads(raw)["parts"]
    mass = [1142,90,235,665,250,900,85,18,46,62,54]
    fuel = sum({2:3850,3:15750}.get(p["kind"],0)*p["fill"] for p in parts)
    gross = fuel+sum(mass[p["kind"]] for p in parts)
    require(gross == 57831 and fuel == 51100 and len(parts) == 16, "Fuel or module count")
    print("Drawing", signature, "kg", gross, "fuel", fuel)

    shots = rows("Chapters.csv")
    require(len(shots) == 10, "Incomplete edit")
    for i, shot in enumerate(shots):
        require(int(shot["chapter"]) == i, "Chapter order")
        if i >= 4:
            require(shot["incoming_sha256"] == shots[i-1]["drawing_sha256"], "Wrong input")
            require(shot["drawing_sha256"].lower() == signature, "Drawing changed")
        if i >= 3:
            data = rows(f"Take{i}.csv")
            require([int(r["frame"]) for r in data] == list(range(int(shot["frames"]))),
                    "Missing frame in take "+str(i))
    require(sum(int(s["frames"]) for s in shots) == 3300, "Movie length")
    require(sequence(rows("Take3.csv"), "parts") == [8,0,1,2,3,4,5,6,7,8], "Assembly")
    require(sequence(rows("Take4.csv"), "parts") == [8,10,12,14,16], "Symmetry")
    require(sequence(rows("Take6.csv"), "parts") == [16,0,16], "Save/load")
    flight = rows("Take7.csv")
    require(sequence(flight,"stage") == [0,1,2], "Stage order")
    require(flight[-1]["phase"] == "Descent", "Cabin not released")
    require(max(float(r["main"]) for r in rows("Take8.csv")) >= .99, "Chute")

    for name in ("Take9.csv", "Shore.csv"):
        log = rows(name)
        first = next(r for r in log if r["phase"] == "Contact")
        final = log[-1]
        deep = name.startswith("Take")
        require(float(first["bed_m"]) < -10 if deep else first["water"] == "False",
                "Wrong approach")
        require(final["phase"] == "Floating" and final["water"] == "True", name)
        require(float(final["msl_m"]) > 0 and
                float(final["up" if deep else "axis_up"]) > .99, "Unstable")
        print(name, "first bed", first["bed_m"], "final bed", final["bed_m"])

    original, latest = rows("Before.csv"), rows("Frames.csv")
    require([(r["phase"], r["frame"]) for r in original] ==
            [(r["phase"], r["frame"]) for r in latest], "Different workloads")
    for run in original, latest:
        edits = [r for r in run if r["phase"] == "edit"]
        print("selection p95 UI us and GC B",
              [percentile([float(r[k]) for r in edits], 95)
               for k in ("ui_us", "managed_alloc_B")])

    for phase in ("orbit","edit","pad","launch"):
        sample = [r for r in latest if r["phase"] == phase]
        values = [float(r["frame_ms"]) for r in sample]
        require(len(values) == 114 and all(isfinite(x) and x > 0 for x in values), phase)
        print(phase, "fps", round(1000/mean(values),2), "p50/p95/p99/max ms",
              [round(percentile(values, p),2) for p in (50,95,99,100)])


if __name__ == "__main__":
    verify()
