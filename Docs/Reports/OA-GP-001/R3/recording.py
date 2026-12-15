"""Run after a Player recording. Read only the original frames.
Usage: python recording.py path-to-movie-folder path-to-fly-folder
"""
import csv
from pathlib import Path
import sys
import numpy as np
from PIL import Image

movie, orbit = map(Path, sys.argv[1:3])
with (movie / "tour.csv").open(encoding="utf-8-sig") as file:
    rows = list(csv.DictReader(file))
assert len(rows) == 5040
assert all(int(row["index"]) == i for i, row in enumerate(rows))
assert len({r["mode"] for r in rows}) >= 6
assert float(rows[-1]["clearance"]) > 20
assert (movie / "mix.f32").stat().st_size == 5040 * 384000 // 15

with open("Sweep.csv", "w", encoding="utf-8", newline="") as file:
    data = csv.writer(file, lineterminator="\n")
    data.writerow(["frame", "mean_luma", "absolute_mean_change", "mae"])
    previous = None
    changes = []
    errors = []
    for i in range(1152):
        with Image.open(orbit / f"{i:05d}.jpg") as frame:
            assert frame.size == (1280, 720)
            rgb = np.asarray(frame, dtype=np.uint8)[::8, ::8]
            luma = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
        assert np.std(luma) > 1, i
        change = mae = 0
        if previous is not None:
            change = abs(luma.mean() - previous.mean())
            mae = abs(luma - previous).mean()
            changes.append(change)
            errors.append(mae)
        data.writerow([i, f"{luma.mean():.5f}", f"{change:.5f}", f"{mae:.5f}"])
        previous = luma
    print("luma change and pixel MAE, p50 p95 p99 max")
    for series in (changes, errors):
        print(np.percentile(series, [50, 95, 99, 100]), np.argmax(series) + 1)
print(rows[-1]["clearance"], sorted({r["mode"] for r in rows}))
