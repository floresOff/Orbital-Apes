"""Audit OA-GFX-001 session B evidence. No game files are modified."""
import csv
from collections import defaultdict
from statistics import median, quantiles
from pathlib import Path

HERE = Path(__file__).resolve().parent


def read(name):
    with (HERE / name).open(encoding="utf-8-sig") as src:
        return list(csv.DictReader(src))


def traces():
    groups = defaultdict(list)
    for row in read("frames.csv"):
        groups[row["sample"], row["cut"]].append(row)
    for (name, cut), rows in groups.items():
        assert [int(r["index"]) for r in rows] == list(range(180)), (name, cut)
        assert not any(int(r["pending"]) for r in rows)

        def data(field):
            return [float(r[field]) for r in rows]

        ms = data("ms")
        gpu = [v for v in data("gpu") if v > 0]
        assert min(ms) > 0 and gpu
        p = quantiles(ms, n=100, method="inclusive")
        print(name, cut, *[round(v, 3) for v in (
            len(ms) * 1000 / sum(ms), p[49], p[94], p[98], max(ms),
            median(data("cpu")), median(gpu), len(gpu),
            median(data("prepUs")), max(data("used")) / 2**20, max(data("driver")) / 2**20,
            median(data("gc")), max(data("gc")), median(data("visible"))
        )])


def validate():
    groups = defaultdict(list)
    for row in read("tests.csv"):
        groups[row["suite"]].append(row)
        assert row["outcome"] == "Passed"
    assert len(groups["EditMode"]) == 224 and len(groups["PlayMode"]) == 107
    assert len(read("frames.csv")) == 1800
    assert len(read("exit.csv")) == 34
    assert all(int(r["trees"]) == 79996 for r in read("layout.csv"))
    assert len(read("sun.csv")) == 6
    assert len(read("motion.csv")) == 4
    assert all(int(r["frames"]) == 288 for r in read("motion.csv"))
    assert len(read("colour.csv")) == 50
    assert all(int(r["samples"]) == 25680 for r in read("colour.csv"))
    assert max(int(r["under8"]) for r in read("colour.csv") if r["run"].startswith("C09")) == 9
    for site in ("Tropics", "Forest", "Taiga", "Savanna", "Coast"):
        def difference(build, field):
            medians = [float(r[field]) for r in read("colour.csv")
                       if r["shot"] in (site + "235", site + "1050")
                       and r["run"].startswith(build)]
            assert len(medians) == 2
            return round(abs(medians[0] - medians[1]), 2)
        print(site, "absolute differences 235/1050, C00 to C09:",
              [difference(build, "luma50") for build in ("C00", "C09")],
              [difference(build, "green50") for build in ("C00", "C09")])
        for h in ("25", "235"):
            rows = {r["run"][:3]: r for r in read("colour.csv") if r["shot"] == site+h}
            for channel in ("luma95", "green95"):
                assert float(rows["C09"][channel]) < float(rows["C00"][channel])
    print("Test totals, survey records and colour comparison OK")


def pictures():
    heights = ("2", "25", "235", "580", "1050")
    shots = {site+h for site in ("Tropics", "Forest", "Taiga", "Savanna", "Coast") for h in heights}
    for build in ("C00", "C09"):
        settled = [r for r in read("settled.csv") if r["run"].startswith(build)]
        assert len(settled) == len(shots) and {r["shot"] for r in settled} == shots
        assert all(int(r["pending"]) == 0 for r in settled)
        for row in settled:
            for i in range(11 if build == "C09" else 10):
                assert 0 <= int(row[str(i)]) <= (65536 if i < 3 else 32768)
    assert all(int(r["wet"]) == 0 for r in read("shore.csv") if r["frame"] != "Unmasked")
    assert any(int(r["roots"]) > 0 for r in read("shore.csv") if r["frame"] == "ShoreStable")
    print("Paired transects, instance limits, wet roots OK")


def lifecycle():
    records = read("layout.csv")
    assert len({r["sha256"] for r in records}) == 1
    for build in ("C00", "C09"):
        group = [r for r in records if r["run"].startswith(build)]
        assert len(group) >= 3
        print(build, "forest and port ms", *(median(float(r[k]) for r in group)
                                           for k in ("forest", "port")))
    releases = [r for r in read("residency.csv") if r["state"] == "1"]
    assert len(releases) >= 2 and all(r["fields"] == "0" for r in releases)
    print("Layout digests and vegetation field releases OK")


if __name__ == "__main__":
    validate()
    pictures()
    traces()
    lifecycle()
