"""Layer isolation from the existing Player traces. No new camera or lighting."""
import csv
from collections import defaultdict
from statistics import median
import sys


def layers(tag):
    with open(tag + ".csv", encoding="utf-8-sig") as src:
        measurements = defaultdict(list)
        for row in csv.DictReader(src):
            key = row["site"], int(row["cut"])
            measurements[key].append(row)
    for site in ("Meadow", "Tropics", "Alpine", "Summit"):
        for cut in ([0, 4] if site == "Summit" else range(5)):
            rows = measurements[site, cut]
            if len(rows) != 180 or any(int(r["pending"]) != 0 for r in rows):
                raise ValueError((tag, site, cut))
            gpu = [float(r["gpu"]) for r in rows if float(r["gpu"]) > 0]
            yield (tag, site, cut, len(gpu), round(median(gpu), 4) if gpu else "",
                   round(median(float(r["ms"]) for r in rows), 4))


if __name__ == "__main__":
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(["sample", "site", "cut", "n_gpu", "gpu50_ms", "frame50_ms"])
    for tier in ("Performance", "High", "Ultra"):
        for version in ("Before", "After"):
            writer.writerows(layers(version + tier))
