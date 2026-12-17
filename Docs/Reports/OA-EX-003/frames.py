"""Report the 90-frame windows without dropping outliers. Python 3.9+."""

import csv
from math import ceil
from pathlib import Path
from statistics import mean

for file in sorted((Path(__file__).parent / "Data").glob("frames-*.csv")):
    with file.open(encoding="utf-8-sig", newline="") as stream:
        samples = list(csv.DictReader(stream))
    if len(samples) != 540:
        raise ValueError(f"{file} has {len(samples)} samples")
    print(file.name)
    print("phase fps median p95 p99 max frame>100ms ui_us science_us science_p95_us gc_sum_B peak_MiB")
    for mode in ("orbit", "live", "archive", "map", "projects", "navigation"):
        batch = [s for s in samples if s["phase"] == mode]
        if len(batch) != 90:
            raise ValueError(mode)

        def values(key):
            return [float(s[key]) for s in batch]

        def p(key, q=0.5):
            return round(sorted(values(key))[ceil(q * len(batch)) - 1], 3)

        t = values("frame_ms")
        print(mode, round(1000 / mean(t), 2), *(p("frame_ms", q) for q in (0.5, 0.95, 0.99, 1)),
              sum(x > 100 for x in t), p("ui_us"), p("science_us"), p("science_us", 0.95),
              int(sum(values("managed_alloc_B"))), round(max(values("allocated_B")) / 2**20, 2))
