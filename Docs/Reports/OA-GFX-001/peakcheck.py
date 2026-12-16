"""Compare live streaming under the fixed camera route. Run in this directory."""
from pathlib import Path
from statistics import median, quantiles
import csv
import argparse

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--repeat', action='store_true')
repeat = parser.parse_args().repeat


def read(version):
    with Path(version + ("PeakRepeat.csv" if repeat else "Peak.csv")).open(encoding="utf-8-sig") as src:
        rows = list(csv.DictReader(src))
    if [int(r["frame"]) for r in rows] != list(range(1152)):
        raise ValueError(f"{version}: unexpected frame sequence")
    for row in rows:
        if row["site"] != "12" or not 0 < float(row["height"]) < 1e5:
            raise ValueError(f"{version}: unexpected site or height")
    for key in ("visible", "pending", "generationMs"):
        values = [float(r[key]) for r in rows]
        print(version, key, "median / P95 / max / nonzero frames", median(values),
              round(quantiles(values, n=100, method="inclusive")[94], 4),
              max(values), sum(x > 0 for x in values))
    return rows


before, after = read("Before"), read("After")
delta = []
for a, b in zip(before, after):
    if a["height"] != b["height"]:
        raise ValueError(a["frame"])
    delta.append(abs(int(a["visible"]) - int(b["visible"])))
print("Same camera heights for all", len(delta), "pairs.")
print("Absolute delta in visible chunks, median / P95 / max / nonzero frames",
      median(delta), quantiles(delta, n=100, method="inclusive")[94], max(delta),
      sum(d > 0 for d in delta))
print("First max at", delta.index(max(delta)), "final delta", delta[-1])
print("Last pending", before[-1]["pending"], after[-1]["pending"])
