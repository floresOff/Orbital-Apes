"""Reduce independent OA player frame traces. No dependencies outside Python."""
from pathlib import Path
from statistics import median, quantiles, mean
from collections import defaultdict
import csv
import math
import sys

def reduce_file(path):
    groups = defaultdict(list)
    with path.open(encoding="utf-8-sig") as src:
        for row in csv.DictReader(src):
            if row["cut"] == "0":
                groups[(row["tier"], row["site"])].append(row)
    for (tier, site), rows in groups.items():
        def column(name):
            return [float(r[name]) for r in rows]
        dt = column("ms")
        assert len(rows) == 180 and all(math.isfinite(x) and x > 0 for x in dt), (path, site)
        q = quantiles(dt, n=100, method="inclusive")
        gpu = [x for x in column("gpu") if x > 0]
        result = [1000 / mean(dt), q[49], q[94], q[98], max(dt),
                  median(column("cpu")), median(gpu) if gpu else -1, len(gpu),
                  median(column("prepUs")), max(column("used"))/2**20, max(column("driver"))/2**20,
                  median(column("gc")), max(column("gc")), median(column("visible")), max(column("pending"))]
        yield [path.stem, tier, site, len(dt), *(round(x, 3) for x in result)]

if __name__ == "__main__":
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow("sample tier site n fps p50 p95 p99 max cpu50 gpu50 n_gpu prepare_us50 used_MiB driver_MiB gc50 gcMax visible50 pendingMax".split())
    for name in sys.argv[1:]:
        writer.writerows(reduce_file(Path(name)))
