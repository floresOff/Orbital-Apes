"""Sample fixed rectangles on unmodified 960x540 Unity Player JPEGs.
Run with Python and Pillow. No segmentation or image adjustment.
"""
import csv
import sys
from pathlib import Path
from statistics import median, quantiles
from PIL import Image

def measure(path):
    name = path.stem
    # Keep one fixed plot for a given shot on both sides, including the gaps.
    rect = (160, 130, 800, 490)
    if name.startswith("Crown"):
        rect = (12, 35, 327, 491)
    elif name == "Venets":
        rect = (475, 404, 916, 512)
    with Image.open(path) as frame:
        assert frame.size == (960, 540) and frame.mode == "RGB", path
        rgb = frame.load()
        left, top, right, bottom = rect
        colors = [rgb[x, y] for x in range(left, right, 3) for y in range(top, bottom, 3)]
    y = [.2126*r + .7152*g + .0722*b for r, g, b in colors]
    green = [g - (r+b)*.5 for r, g, b in colors]
    def high(a):
        return quantiles(a, n=100, method="inclusive")[94]
    return (path.parent.name, name, *rect, len(y),
            *(round(v, 2) for v in (median(y), high(y), median(green), high(green))),
            sum(value < 8 for value in y), sum(value > 245 for value in y))

if __name__ == "__main__":
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow("run shot left top right bottom samples luma50 luma95 green50 green95 under8 over245".split())
    for directory in sys.argv[1:]:
        for shot in sorted(Path(directory).glob("*.jpg")):
            writer.writerow(measure(shot))
