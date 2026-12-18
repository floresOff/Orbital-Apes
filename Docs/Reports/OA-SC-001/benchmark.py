"""Report stable phases separately from UI transitions and file operations."""
import csv
import math
from pathlib import Path
from statistics import mean, median

ROOT = Path(__file__).with_name("Data")


def rows(name):
    with (ROOT / (name + ".csv")).open(encoding="utf-8-sig", newline="") as src:
        return list(csv.DictReader(src))


def percentile(values, q):
    rank = max(0, math.ceil(len(values) * q) - 1)
    return round(sorted(values)[rank], 3)


def aggregate(name, columns):
    samples = rows(name)
    for key in dict.fromkeys(tuple(r[c] for c in columns) for r in samples):
        group = [r for r in samples if tuple(r[c] for c in columns) == key]
        yield key, group


print("run,phase,n,fps,p50_ms,p95_ms,p99_ms,max_ms,gpu_p50_ms,ui_p50_us,science_p95_us,gc_p50_B,gc_p95_B,alloc_max_MiB")
for run in ["Before", "After"]:
    for (phase,), sample in aggregate(run, ["phase"]):
        def series(k):
            return [float(r[k]) for r in sample]

        durations = series("frame_ms")
        print(run, phase, len(sample), round(1000/mean(durations), 3),
              *[percentile(durations, q) for q in [.50, .95, .99, 1]],
              percentile(series("gpu_ms"), .50), percentile(series("ui_us"), .50),
              percentile(series("science_us"), .95), percentile(series("managed_alloc_B"), .50),
              percentile(series("managed_alloc_B"), .95), round(max(series("allocated_B")) / 2**20, 2), sep=",")

print("run,size,page,n,p95_ms,max_ms,retained_p95_us,retained_max_us,gc_p95_B,gc_max_B")
for run in ["Stress"]:
    for (size, page), sample in aggregate(run, ["size", "page"]):
        print(run, size, page, len(sample),
              *[percentile([float(r[k]) for r in sample], q)
                for k in ("frame_ms", "retained_us", "gc_B") for q in (.95, 1)], sep=",")


def summarize(phase, values, n):
    print(phase, len(values), n, round(median(values), 2), percentile(values, .95),
          round(max(values), 3), round(sum(values) / n, 3), sep=",")


print("phase,groups,items,group_median_us,group_p95_us,group_max_us,mean_per_item_us")
for (phase,), sample in aggregate("Operations", ["phase"]):
    summarize(phase, [float(r["wall_us"]) for r in sample], sum(int(r["count"]) for r in sample))
for phase, cadence in [("save", 5), ("analysis", 10)]:
    sample = [float(r["action_us"]) for r in rows("After")
              if r["phase"] == phase and int(r["frame"]) % cadence == 0]
    summarize(phase, sample, len(sample))
