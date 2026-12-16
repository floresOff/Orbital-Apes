"""Join two matched, ungraded mountain approaches recorded by the Player."""
import argparse
import csv
from pathlib import Path

from video import frames, encode


def trace(directory):
    with (directory / "travel.csv").open(encoding="utf-8-sig") as src:
        rows = list(csv.DictReader(src))
    if [int(r["frame"]) for r in rows] != list(range(1152)):
        raise ValueError(f"{directory}: incomplete approach")
    if any(r["site"] != "12" or not 0 < float(r["height"]) < 1e5 for r in rows):
        raise ValueError(f"{directory}: unexpected site or height")
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    parser.add_argument("--master", action="store_true")
    parser.add_argument("--output", type=Path, default=Path("."))
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    old, new = trace(args.before), trace(args.after)
    if any(a["height"] != b["height"] for a, b in zip(old, new)):
        raise ValueError("Mismatched camera height")
    for rows in (old, new):
        print("Peak visible and pending", max(int(r["visible"]) for r in rows),
              max(int(r["pending"]) for r in rows), "last frame", rows[-1])
    print("Different visibility counts", sum(a["visible"] != b["visible"]
                                            for a, b in zip(old, new)))
    sources = frames(args.before, len(old)) + frames(args.after, len(new))
    graph = ("[0:v]scale=960:540[a];[1:v]scale=960:540[b];"
             "[a][b]hstack=inputs=2[out]")
    encode(args, sources, graph, "Highlands.mp4", "1750k")
