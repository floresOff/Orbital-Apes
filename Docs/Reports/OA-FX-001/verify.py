"""Run with Python 3.10+ next to the archived Windows Player traces."""
from pathlib import Path
import math
import csv
import gzip

root = Path(__file__).parent


def read(name, count):
    with gzip.open(root / (name + ".csv.gz"), "rt", encoding="utf-8-sig") as src:
        rows = list(csv.DictReader(src))
    assert len(rows) == count
    return rows


def distribution(sample, key, valid_only=False):
    v = sorted(float(row[key]) for row in sample)
    assert all(map(math.isfinite, v))
    if valid_only:
        v = [x for x in v if x > 0]
    return [len(v), *(v[math.ceil(q*len(v))-1] for q in (.5, .95, .99, 1))]


def check_launch():
    launches = read("Comparison", 720)
    for i, a in enumerate(launches[:240]):
        for key in ("t", "kg", "N", "spool", "speed", "agl", "rho", "q"):
            assert a[key] == launches[i+240][key], (key, i)
    print("Both launches match to CSV precision")
    for row in launches[530::60]:
        print("Stand", *(row[k] for k in ("t", "spool", "N", "motor", "cloud")))
    flight = read("Flight", 3920)
    assert flight[-1]["phase"] == "Landed"
    peak = max(flight, key=lambda x: float(x["q"]))
    print("Peak q", peak["q"], peak["t"], "air", peak["air"])
    print("Last frame", flight[-1]["t"], flight[-1]["phase"])


def check_contacts():
    data = read("Contacts", 900)
    runs = [data[i*180:(i+1)*180] for i in range(5)]
    for index, run in enumerate(runs):
        assert all(int(x["case"]) == index for x in run)
        hit, = [x for x in run if float(x["impulse"]) > 0]
        assert float(hit["keAfter"]) <= float(hit["keBefore"])
        assert abs(float(hit["impulse"])**2/(2*float(hit["keBefore"])) - 17500) < .01
        print("ABCDE"[index], hit["t"], hit["impulse"], hit["keBefore"], hit["keAfter"],
              *(distribution(run, key)[-1] for key in ("proxyDepth", "hullDepth", "stepResidual")),
              run[0]["fineBefore"], hit["fineAfter"], sum(x["shift"]=="True" for x in run),run[-1]["phase"])
    assert int(runs[3][0]["fineBefore"]) < int(runs[3][-1]["fineAfter"])
    assert any(x["shift"] == "True" for x in runs[4])
    assert any(float(x["N"]) > 0 for x in runs[2])
    for a, b in zip(runs[0], runs[4]):
        assert all(a[k] == b[k] for k in ("comX", "comY", "comZ", "phase", "impulse"))


def profile():
    trace = read("Bench", 2160)
    with (root / "Profile.csv").open("w", newline="", encoding="utf8") as dest:
        writer = csv.writer(dest, lineterminator="\n")
        writer.writerow(["profile", "metric", "n", "p50", "p95", "p99", "max"])
        for index, name in enumerate(("Performance", "High", "Ultra")):
            sample = [x for x in trace if int(x["run"]) == index]
            assert len(sample) == 720
            for key in ("ms", "cpu_ms", "gpu_ms", "gc_B", "shake_us", "follow_us", "jet_us", "wash_us", "sound_us"):
                writer.writerow([name, key, *distribution(sample, key, key in ("cpu_ms", "gpu_ms"))])
            print(name, "FPS", round(1000*len(sample)/sum(float(x["ms"]) for x in sample), 1))


if __name__ == "__main__":
    check_launch()
    check_contacts()
    profile()
