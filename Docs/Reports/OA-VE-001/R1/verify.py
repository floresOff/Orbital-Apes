"""Run with python -B Docs/Reports/OA-VE-001/R1/verify.py. No Unity install needed."""
import csv
import hashlib
import json
from pathlib import Path
from statistics import mean

ROOT = Path(__file__).resolve().parent


def read(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def digest(name):
    return hashlib.sha256((ROOT / name).read_bytes()).hexdigest()


def require(value, message):
    if not value:
        raise ValueError(message)


def check_pairs(parts):
    """Independently check the two release groups on the upright Craft12 drawing."""
    tank, engine, rail = 3, 5, 8
    by_id = {p["id"]: p for p in parts}
    mounts = [p for p in parts if p["kind"] == rail]
    require(sorted(p["command"] for p in mounts) == [2, 2, 3, 3], "pair commands")
    require(len({p["parent"] for p in mounts}) == 1, "D2 host")
    host = by_id[mounts[0]["parent"]]
    require(host["kind"] == tank, "D2 host tank")

    def child(parent, kind):
        items = [p for p in parts if p["parent"] == parent["id"] and p["kind"] == kind]
        require(len(items) == 1, "incomplete booster or duplicate engine")
        return items[0]

    def opposed(left, right):
        a, b, origin = left["position"], right["position"], host["position"]
        # Reflect across the tank axis at the mounting height, not its centre.
        delta = [a[k] + b[k] - 2 * origin[k] for k in ("x", "z")]
        delta.append(a["y"] - b["y"])
        require(sum(x*x for x in delta) < 1e-10, "release group is not opposite")

    motors = [child(host, engine)]
    for command in (2, 3):
        a, b = [m for m in mounts if m["command"] == command]
        opposed(a, b)
        a, b = child(a, tank), child(b, tank)
        opposed(a, b)
        a, b = child(a, engine), child(b, engine)
        opposed(a, b)
        motors.extend((a, b))
    require(all(p["command"] == 1 for p in motors), "five-engine start")


def verify():
    for suite, expected in [("EditMode", 279), ("PlayMode", 116)]:
        cases = read(suite + ".csv")
        require(len(cases) == len({x["test"] for x in cases}) == expected, suite)
        require(all(x["result"] == "Passed" for x in cases), suite)
        print(suite, len(cases))

    for name in ("Baseline", "Bench", "Repeat"):
        rows = read(name + ".csv")
        phases = ["orbit", "edit", "pad", "launch"]
        if name != "Baseline":
            phases += ["carry", "sequence"]
        require(len(rows) == len(phases) * 114, name)
        for phase in phases:
            frames = [r for r in rows if r["phase"] == phase]
            require([int(r["frame"]) for r in frames] == list(range(114)), phase)
            ms = sorted(float(r["frame_ms"]) for r in frames)
            require(min(ms) > 0 and max(ms) < float("inf"), name)
            print(name, phase, f"{1000/mean(ms):.2f} FPS", "P50/P95/P99/max",
                  [ms[i] for i in (56, 108, 112, 113)])

    chapters = {int(r["chapter"]): r for r in read("Chapters.csv")}
    require(set(chapters) == set(range(14)) - {8}, "missing film chapter")
    trace = read("Trace.csv")
    require(len(trace) == 4515, "raw frame count")
    for number, chapter in chapters.items():
        frames = [r for r in trace if int(r["chapter"]) == number]
        require([int(r["frame"]) for r in frames] == list(range(int(chapter["frames"]))), number)
        require(int(chapter["cap"]) == 18, "unexpected rate cap")
        if number in (7, 10):
            require([r["stage"] for i, r in enumerate(frames)
                     if not i or r["stage"] != frames[i-1]["stage"]] == ["0", "1", "2"], "cuts")
            require(max(float(r["clearance_m"]) for r in frames) > 50, "no ascent")
        if number == 10:
            paused = {(f["t_s"], f["stage"], f["msl_m"]) for f in frames[172:202]}
            require(len(paused) == 1 and frames[172]["t_s"] == "6", "clock during live edit")
            require(frames[299]["stage"] == frames[329]["stage"] == "2", "extra cut")
            require(float(frames[329]["t_s"]) > float(frames[299]["t_s"]), "resume after edit")
        if number == 9:
            last = frames[-1]
            require(last["phase"] == "Floating" and last["water"] == "True", "splashdown")
            require(float(last["bed_m"]) < -10 and float(last["msl_m"]) > -1, "shallow")
            print("Splashdown", last["bed_m"], last["msl_m"], last["up"])
        if number in (3, 4, 11, 12):
            name = f"Craft{number:02}.json"
            require(digest(name) == chapter["final_sha256"], "drawing " + name)
            parts = json.loads((ROOT / name).read_text(encoding="utf-8-sig"))["parts"]
            require(len({p["id"] for p in parts}) == {3: 8, 4: 16, 11: 16, 12: 24}[number], name)
            if number == 11:
                require({p["command"] for p in parts if p["kind"] == 5} == {1}, "joint start")
            if number == 12:
                check_pairs(parts)
    for ch, parent in [(4,3),(5,4),(11,4),(6,4),(10,6)]:
        require(chapters[parent]["final_sha256"] == chapters[ch]["incoming_sha256"], "input craft")
    manifest = (ROOT / "Media.sha256").read_text(encoding="utf-8-sig").splitlines()
    files = {f.name for f in ROOT.iterdir() if f.suffix in (".mp4", ".jpg")}
    require({line.split()[1] for line in manifest} == files and len(files) == 15, "media list")
    for line in manifest:
        expected, name = line.split()
        require(digest(name) == expected, "sha256 " + name)
    print("OK", len(chapters), "chapters", len(trace), "captured frames")


if __name__ == "__main__":
    verify()
