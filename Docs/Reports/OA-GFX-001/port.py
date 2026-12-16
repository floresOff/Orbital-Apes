"""Reduce Venets Player measurements. All room loads remain in the raw files."""
import csv
from collections import defaultdict
from pathlib import Path
from statistics import median, quantiles, mean
import sys


def number(rows, key):
    return [float(r[key]) for r in rows]


def reduce(path):
    groups = defaultdict(list)
    with path.open(encoding="utf-8-sig") as src:
        for record in csv.DictReader(src):
            groups[int(record["phase"])].append(record)
    if set(groups) != set(range(12)):
        raise ValueError(f"{path}: missing phases")
    for phase in (0, 1, 7, 8):
        rows = groups[phase]
        if len(rows) != 285:
            raise ValueError((path, phase))
        # Phase 1 uses the same camera script for all frames, including its initial turn.
        # Also report the settled interval to see the cost of the transition.
        for start in (0, 45):
            data = rows[start:]
            dt = number(data, "ms")
            if min(dt) <= 0:
                raise ValueError((path, phase, min(dt)))
            p = quantiles(dt, n=100, method="inclusive")
            gpu = [v for v in number(data, "gpu_ms") if v > 0]
            values = [1000 / mean(dt), p[49], p[94], p[98], max(dt),
                      median(number(data, "cpu_ms")), median(gpu) if gpu else -1, len(gpu),
                      median(number(data, "draws")), median(number(data, "gc_bytes")),
                      max(number(data, "allocated_bytes")) / 2**20]
            yield [path.stem, phase, start, len(dt), *(round(v, 3) for v in values)]


if __name__ == "__main__":
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow("sample phase first n fps p50 p95 p99 max cpu50 gpu50 n_gpu draws50 gc50 MiB".split())
    for name in sys.argv[1:]:
        writer.writerows(reduce(Path(name)))
