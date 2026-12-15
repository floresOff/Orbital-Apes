"""Run in the R3 report directory with numpy and Pillow. No image modifications."""
from pathlib import Path
import csv
import numpy as np
from PIL import Image

pairs = [
    "Stage0 Stage1",
    "Stage1 Stage2",
    "Stage2 Stage3",
    "Stage3 Stage4",
    "Stage4 Stage5",
    "Stage5 Stage6",
    "Stage6 Stage7",
    "NoEmit Emit",
    "Emit Contact",
    "NoEmit RedEmit",
    "GlassOff Glass",
    "MetalOff Metal",
    "RoadOff Road",
    "OceanOff Ocean",
    "Opaque Transmitted",
    "NoAir Air",
    "LampsOff Lamps"
]


def sample(name):
    with Image.open(Path("High-" + name + ".jpg")) as frame:
        assert frame.size == (1920, 1080)
        return np.asarray(frame.convert("RGB"), dtype=np.int16)[::4, ::4]


def measure(writer, start, end, rect, delta):
    mae = abs(delta).mean(axis=-1)
    values = [*delta.mean(axis=(0, 1)), mae.mean(), 100 * (mae > 4).mean()]
    writer.writerow([start, end, rect, *(f"{v:.4f}" for v in values)])


with open("Pairs.csv", "w", encoding="utf-8", newline="") as file:
    rows = csv.writer(file, lineterminator="\n")
    rows.writerow(["from", "to", "roi", "dR", "dG", "dB", "mae", "pctAbove4"])
    for pair in pairs:
        a, b = pair.split()
        diff = sample(b) - sample(a)
        assert np.any(diff), pair
        measure(rows, a, b, "full", diff)
        if a == "NoEmit":
            measure(rows, a, b, "wall", diff[75:153, 227:279])
